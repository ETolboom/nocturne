<script lang="ts">
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Button } from "$lib/components/ui/button";
  import { Badge } from "$lib/components/ui/badge";
  import { Input } from "$lib/components/ui/input";
  import { Label } from "$lib/components/ui/label";
  import * as Dialog from "$lib/components/ui/dialog";
  import * as Select from "$lib/components/ui/select";
  import * as Command from "$lib/components/ui/command";
  import * as Collapsible from "$lib/components/ui/collapsible";
  import * as Popover from "$lib/components/ui/popover";
  import LocationCombobox from "$lib/components/inventory/location-combobox.svelte";
  import ExpiryInput from "$lib/components/inventory/expiry-input.svelte";
  import { cn } from "$lib/utils";
  import {
    Check,
    MapPin,
    Package,
    Plus,
    RefreshCw,
    Undo2,
    Trash2,
    ChevronDown,
    ChevronRight,
    PencilLine,
  } from "lucide-svelte";
  import {
    getOverview,
    getCatalog,
    getLocations,
    createItem,
    restock,
    consume,
    deleteItem,
  } from "$api/generated/inventories.generated.remote";
  import {
    InventoryCategory,
    InventoryTransactionType,
    InventoryTransactionReason,
    type InventoryOverviewItem,
    type InventoryBatch,
    type InventoryCatalogEntry,
  } from "$lib/api/generated/nocturne-api-client";

  // Location filter: the server narrows each card to the batches held there and recounts its stock,
  // so "what's in the travel bag?" is one query rather than a client-side tally. "" is no filter.
  let locationFilter = $state("");
  let locationFilterOpen = $state(false);
  const overview = $derived(
    getOverview(locationFilter ? { location: locationFilter } : undefined)
  );
  const items = $derived(overview.current?.items ?? []);

  const catalog = getCatalog();

  const locationsQuery = getLocations();
  const locations = $derived(locationsQuery.current ?? []);

  // Commands invalidate the unfiltered overview only, so a filtered view has to refetch itself.
  async function refreshFilteredOverview() {
    if (locationFilter) await overview.refresh();
  }

  // --- Category labels & ordering (source of truth is the backend enum; labels live on the frontend). ---
  const categoryLabels: Record<number, string> = {
    [InventoryCategory.Insulin]: "Insulin",
    [InventoryCategory.PumpSupplies]: "Pump Supplies",
    [InventoryCategory.StripsAndSensors]: "Strips & Sensors",
    [InventoryCategory.Sharps]: "Sharps",
    [InventoryCategory.EmergencySupplies]: "Emergency Supplies",
    [InventoryCategory.Misc]: "Misc.",
  };
  const categoryOrder = [
    InventoryCategory.Insulin,
    InventoryCategory.PumpSupplies,
    InventoryCategory.StripsAndSensors,
    InventoryCategory.Sharps,
    InventoryCategory.EmergencySupplies,
    InventoryCategory.Misc,
  ];

  // The category enum is exhaustive, so every category gets a section whether or not it holds
  // stock — an empty one still offers its "Add <Category>" tile.
  const grouped = $derived.by(() => {
    const map = new Map<number, InventoryOverviewItem[]>();
    for (const item of items) {
      const c = item.category ?? InventoryCategory.Misc;
      if (!map.has(c)) map.set(c, []);
      map.get(c)!.push(item);
    }
    return categoryOrder.map((c) => {
      const categoryItems = map.get(c) ?? [];
      return {
        category: c,
        label: categoryLabels[c],
        items: categoryItems,
        lowCount: categoryItems.filter((i) => i.isLow).length,
      };
    });
  });

  // Sections are collapsed by default; expansion is per-category and client-only.
  let openCategories = $state<Record<number, boolean>>({});

  function fmtDate(d: Date | string | undefined | null): string {
    if (!d) return "None";
    const date = typeof d === "string" ? new Date(d) : d;
    return date.toLocaleDateString(undefined, {
      year: "numeric",
      month: "short",
      day: "numeric",
    });
  }

  // --- Per-card expand state for the batch breakdown ---
  let expanded = $state<Record<string, boolean>>({});
  function toggleExpand(id: string) {
    expanded[id] = !expanded[id];
  }

  // --- Add item picker (catalog vs. New) ---
  // The picker is the first step of adding: pick a suggested catalog item (which
  // prefills the manual dialog) or "New" (blank dialog). Opening from a category
  // "+" tile scopes the picker to that category and preselects it in the dialog.
  let pickerOpen = $state(false);
  let pickerCategory = $state<number | null>(null);

  const catalogByCategory = $derived.by(() => {
    const map = new Map<number, InventoryCatalogEntry[]>();
    for (const entry of catalog.current ?? []) {
      const c = entry.category ?? InventoryCategory.Misc;
      if (!map.has(c)) map.set(c, []);
      map.get(c)!.push(entry);
    }
    return categoryOrder
      .filter(
        (c) => map.has(c) && (pickerCategory === null || c === pickerCategory)
      )
      .map((c) => ({
        category: c,
        label: categoryLabels[c],
        entries: map.get(c)!,
      }));
  });

  function openPicker(category: number | null = null) {
    pickerCategory = category;
    pickerOpen = true;
  }

  function pickNew() {
    pickerOpen = false;
    resetAdd();
    if (pickerCategory !== null) addCategory = pickerCategory;
    addOpen = true;
  }

  function pickFromCatalog(entry: InventoryCatalogEntry) {
    pickerOpen = false;
    resetAdd();
    addCategory = entry.category ?? InventoryCategory.Insulin;
    addName = entry.name ?? "";
    addLabel = entry.defaultLabel ?? "";
    addThreshold = entry.suggestedThreshold ?? null;
    addOpen = true;
  }

  // --- Add item dialog ---
  let addOpen = $state(false);
  let addName = $state("");
  let addLabel = $state("");
  let addCategory = $state<number>(InventoryCategory.Insulin);
  let addThreshold = $state<number | null>(null);
  // Adding an item is adding stock you have — a starting count of zero would create a card for
  // nothing, so the field starts at one and the server rejects anything lower.
  let addQuantity = $state<number>(1);
  let addLocation = $state("");
  let addExpiry = $state("");
  // Remounts the expiry field between openings so it doesn't keep the previous item's text.
  let addExpiryKey = $state(0);
  let addBusy = $state(false);

  const addValid = $derived(addName.trim().length > 0 && addQuantity >= 1);

  function resetAdd() {
    addName = "";
    addLabel = "";
    addCategory = InventoryCategory.Insulin;
    addThreshold = null;
    addQuantity = 1;
    // Adding while filtered is adding to the place you're looking at, same as restocking.
    addLocation = locationFilter;
    addExpiry = "";
    addExpiryKey++;
  }

  async function submitAdd() {
    if (!addValid || addBusy) return;
    addBusy = true;
    try {
      await createItem({
        item: {
          category: addCategory,
          name: addName.trim(),
          label: addLabel.trim() || undefined,
          lowStockThreshold: addThreshold ?? undefined,
          isFavorite: false,
        },
        initialBatch: {
          quantity: addQuantity,
          location: addLocation.trim() || undefined,
          expirationDate: addExpiry || undefined,
        },
      });
      await refreshFilteredOverview();
      // Reveal the section the new item landed in, since sections start collapsed.
      openCategories[addCategory] = true;
      addOpen = false;
      resetAdd();
    } finally {
      addBusy = false;
    }
  }

  // --- Restock dialog ---
  let restockOpen = $state(false);
  let restockItem = $state<InventoryOverviewItem | null>(null);
  let restockAmount = $state<number>(1);
  let restockLocation = $state("");
  let restockExpiry = $state("");
  let restockExpiryKey = $state(0);
  let restockBusy = $state(false);

  function openRestock(item: InventoryOverviewItem) {
    restockItem = item;
    restockAmount = 1;
    // Restocking while filtered is almost always restocking that location.
    restockLocation = locationFilter;
    restockExpiry = "";
    restockExpiryKey++;
    restockOpen = true;
  }

  async function submitRestock() {
    if (!restockItem?.id || restockAmount <= 0 || restockBusy) return;
    restockBusy = true;
    try {
      await restock({
        itemDefinitionId: restockItem.id,
        amount: restockAmount,
        newBatch: {
          quantity: restockAmount,
          location: restockLocation.trim() || undefined,
          expirationDate: restockExpiry || undefined,
        },
      });
      await refreshFilteredOverview();
      restockOpen = false;
    } finally {
      restockBusy = false;
    }
  }

  // --- Use / Log waste dialog (explicit batch pick, per v1 decision) ---
  let useOpen = $state(false);
  let useItem = $state<InventoryOverviewItem | null>(null);
  let useBatchId = $state<string>("");
  let useAmount = $state<number>(1);
  let useIsWaste = $state(false);
  let useReason = $state<number>(InventoryTransactionReason.None);
  let useNote = $state("");
  let useError = $state<string | null>(null);
  let useBusy = $state(false);

  function openUse(item: InventoryOverviewItem, isWaste: boolean) {
    useItem = item;
    useIsWaste = isWaste;
    useBatchId = item.openBatches?.[0]?.id ?? "";
    useAmount = 1;
    useReason = isWaste
      ? InventoryTransactionReason.Expired
      : InventoryTransactionReason.None;
    useNote = "";
    useError = null;
    useOpen = true;
  }

  function batchLabel(b: InventoryBatch): string {
    const parts: string[] = [`${b.quantity} left`];
    if (b.location) parts.push(b.location);
    if (b.expirationDate) parts.push(`exp ${fmtDate(b.expirationDate)}`);
    return parts.join(" · ");
  }

  async function submitUse() {
    if (!useBatchId || useAmount <= 0 || useBusy) return;
    useBusy = true;
    useError = null;
    try {
      await consume({
        batchId: useBatchId,
        amount: useAmount,
        type: useIsWaste
          ? InventoryTransactionType.Adjustment
          : InventoryTransactionType.ManualUse,
        reason: useIsWaste ? useReason : InventoryTransactionReason.None,
        note: useNote.trim() || undefined,
      });
      await refreshFilteredOverview();
      useOpen = false;
    } catch (err) {
      // Insufficient stock returns 409 with a message; surface it inline.
      useError = (err as Error)?.message ?? "Could not update stock.";
    } finally {
      useBusy = false;
    }
  }

  async function handleDelete(item: InventoryOverviewItem) {
    if (!item.id) return;
    if (!confirm(`Delete "${item.name}" and its stock? This cannot be undone.`))
      return;
    await deleteItem(item.id);
    await refreshFilteredOverview();
  }
</script>

<div class="container mx-auto p-6 space-y-6">
  <div
    class="flex flex-col gap-2 sm:flex-row sm:items-start sm:justify-between"
  >
    <div>
      <h1 class="text-2xl font-bold tracking-tight">Inventory</h1>
      <p class="text-muted-foreground">
        Track supply stock, batches, expirations, and automatic consumption.
      </p>
    </div>
    <div class="flex items-center gap-2">
      {#if locations.length > 0}
        <Popover.Root bind:open={locationFilterOpen}>
          <Popover.Trigger>
            {#snippet child({ props }: { props: Record<string, unknown> })}
              <Button {...props} variant="outline" class="gap-1.5">
                <MapPin class="h-4 w-4" />
                {locationFilter || "All locations"}
              </Button>
            {/snippet}
          </Popover.Trigger>
          <Popover.Content class="w-56 p-1" align="end">
            {#each ["", ...locations] as location (location)}
              <button
                type="button"
                class="flex w-full items-center gap-2 rounded-sm px-2 py-1.5 text-left text-sm hover:bg-accent hover:text-accent-foreground"
                onclick={() => {
                  locationFilter = location;
                  locationFilterOpen = false;
                }}
              >
                <Check
                  class={cn(
                    "h-4 w-4 shrink-0",
                    locationFilter !== location && "text-transparent"
                  )}
                />
                <span class="truncate">{location || "All locations"}</span>
              </button>
            {/each}
          </Popover.Content>
        </Popover.Root>
      {/if}
      <Button onclick={() => openPicker()}>
        <Plus class="h-4 w-4" />
        Add item
      </Button>
    </div>
  </div>

  {#if items.length === 0}
    <p class="text-sm text-muted-foreground">
      {#if locationFilter}
        Nothing stored in {locationFilter}.
      {:else}
        Nothing tracked yet — expand a category below to add your first supply.
      {/if}
    </p>
  {/if}

  <div class="space-y-2">
    {#each grouped as group (group.category)}
      <Collapsible.Root
        open={openCategories[group.category] ?? false}
        onOpenChange={(open: boolean) =>
          (openCategories[group.category] = open)}
      >
        <h2>
          <Collapsible.Trigger
            class="flex w-full items-center gap-2 rounded-md px-1 py-2 text-left transition-colors hover:bg-muted/40"
          >
            {#if openCategories[group.category]}
              <ChevronDown class="h-4 w-4 text-muted-foreground" />
            {:else}
              <ChevronRight class="h-4 w-4 text-muted-foreground" />
            {/if}
            <span class="text-lg font-semibold">{group.label}</span>
            <Badge variant="secondary">{group.items.length}</Badge>
            {#if group.lowCount > 0}
              <Badge variant="destructive">{group.lowCount} low</Badge>
            {/if}
          </Collapsible.Trigger>
        </h2>
        <Collapsible.Content>
          <div class="grid gap-4 pt-3 pb-2 sm:grid-cols-2 xl:grid-cols-3">
            {#each group.items as item (item.id)}
              <Card>
                <CardContent class="space-y-4 p-5">
                  <div class="flex items-start justify-between gap-2">
                    <div class="min-w-0">
                      <p class="truncate font-semibold">{item.name}</p>
                      {#if item.label}
                        <p class="truncate text-sm text-muted-foreground">
                          {item.label}
                        </p>
                      {/if}
                    </div>
                    <div class="flex items-center gap-2">
                      {#if item.isLow}
                        <Badge variant="destructive">Low</Badge>
                      {/if}
                      <Button
                        variant="ghost"
                        size="icon"
                        class="h-7 w-7 text-muted-foreground"
                        onclick={() => handleDelete(item)}
                        aria-label="Delete item"
                      >
                        <Trash2 class="h-4 w-4" />
                      </Button>
                    </div>
                  </div>

                  <div class="grid grid-cols-4 gap-2 text-sm">
                    <div>
                      <p class="text-xs text-muted-foreground">
                        {locationFilter ? "Here" : "In stock"}
                      </p>
                      <p class="font-semibold">
                        {item.inStock}
                        {#if locationFilter}
                          <span
                            class="text-xs font-normal text-muted-foreground"
                          >
                            / {item.inStockTotal}
                          </span>
                        {/if}
                      </p>
                    </div>
                    <div>
                      <p class="text-xs text-muted-foreground">Threshold</p>
                      <p class="font-semibold">
                        {item.lowStockThreshold ?? "—"}
                      </p>
                    </div>
                    <div>
                      <p class="text-xs text-muted-foreground">Runs out</p>
                      <p class="font-semibold">
                        {item.projectedRunOut
                          ? fmtDate(item.projectedRunOut)
                          : "—"}
                      </p>
                    </div>
                    <div>
                      <p class="text-xs text-muted-foreground">Next expiry</p>
                      <p class="font-semibold">{fmtDate(item.nextExpiry)}</p>
                    </div>
                  </div>

                  {#if (item.openBatches?.length ?? 0) > 0}
                    <button
                      type="button"
                      class="flex items-center gap-1 text-xs text-muted-foreground hover:text-foreground"
                      onclick={() => toggleExpand(item.id ?? "")}
                    >
                      {#if expanded[item.id ?? ""]}
                        <ChevronDown class="h-3.5 w-3.5" />
                      {:else}
                        <ChevronRight class="h-3.5 w-3.5" />
                      {/if}
                      {item.openBatches?.length} batch{(item.openBatches
                        ?.length ?? 0) === 1
                        ? ""
                        : "es"}
                    </button>
                    {#if expanded[item.id ?? ""]}
                      <ul class="space-y-1 rounded-md bg-muted/40 p-2 text-xs">
                        {#each item.openBatches ?? [] as batch (batch.id)}
                          <li class="flex items-center justify-between gap-2">
                            <span>{batch.location || "Unlabeled"}</span>
                            <span class="text-muted-foreground">
                              {batch.quantity}{batch.expirationDate
                                ? ` · exp ${fmtDate(batch.expirationDate)}`
                                : ""}
                            </span>
                          </li>
                        {/each}
                      </ul>
                    {/if}
                  {/if}

                  <div class="flex flex-wrap gap-2">
                    <Button
                      variant="secondary"
                      size="sm"
                      onclick={() => openRestock(item)}
                    >
                      <RefreshCw class="h-3.5 w-3.5" />
                      Restock
                    </Button>
                    <Button
                      variant="outline"
                      size="sm"
                      disabled={(item.openBatches?.length ?? 0) === 0}
                      onclick={() => openUse(item, false)}
                    >
                      <Undo2 class="h-3.5 w-3.5" />
                      Use
                    </Button>
                    <Button
                      variant="ghost"
                      size="sm"
                      disabled={(item.openBatches?.length ?? 0) === 0}
                      onclick={() => openUse(item, true)}
                    >
                      <Trash2 class="h-3.5 w-3.5" />
                      Log waste
                    </Button>
                  </div>
                </CardContent>
              </Card>
            {/each}

            <!-- Add-to-category tile: always present, scopes the picker to this category. -->
            <button
              type="button"
              class="flex min-h-[150px] items-center justify-center rounded-xl border border-dashed text-muted-foreground transition-colors hover:border-primary hover:bg-muted/40 hover:text-foreground"
              onclick={() => openPicker(group.category)}
              aria-label={`Add ${group.label} item`}
            >
              <span class="flex flex-col items-center gap-1 text-sm">
                <Plus class="h-6 w-6" />
                Add {group.label}
              </span>
            </button>
          </div>
        </Collapsible.Content>
      </Collapsible.Root>
    {/each}
  </div>
</div>

<!-- Add item picker: choose a suggested catalog item or "New" -->
<Dialog.Root bind:open={pickerOpen}>
  <Dialog.Content class="sm:max-w-[520px] p-0">
    <Dialog.Header class="px-4 pt-4">
      <Dialog.Title>
        Add {pickerCategory !== null ? categoryLabels[pickerCategory] : "item"}
      </Dialog.Title>
      <Dialog.Description>
        Pick a suggested supply, or start from scratch.
      </Dialog.Description>
    </Dialog.Header>
    <Command.Root class="rounded-none border-t">
      <Command.Input placeholder="Search supplies..." />
      <Command.List class="max-h-[360px]">
        <Command.Empty>No matching supplies.</Command.Empty>
        <Command.Group heading="Custom">
          <Command.Item value="new custom item" onSelect={pickNew}>
            <PencilLine class="mr-2 h-4 w-4" />
            New item (enter manually)
          </Command.Item>
        </Command.Group>
        {#each catalogByCategory as group (group.category)}
          <Command.Group heading={group.label}>
            {#each group.entries as entry (entry.id)}
              <Command.Item
                value={`${entry.name} ${entry.defaultLabel ?? ""}`}
                onSelect={() => pickFromCatalog(entry)}
              >
                <Package class="mr-2 h-4 w-4 text-muted-foreground" />
                <span class="flex flex-col">
                  <span>{entry.name}</span>
                  {#if entry.defaultLabel}
                    <span class="text-xs text-muted-foreground">
                      {entry.defaultLabel}
                    </span>
                  {/if}
                </span>
              </Command.Item>
            {/each}
          </Command.Group>
        {/each}
      </Command.List>
    </Command.Root>
  </Dialog.Content>
</Dialog.Root>

<!-- Add item dialog -->
<Dialog.Root bind:open={addOpen}>
  <Dialog.Content class="sm:max-w-[480px]">
    <Dialog.Header>
      <Dialog.Title>Add item</Dialog.Title>
      <Dialog.Description>
        Set your starting stock. Adjust any prefilled details; specifics go in
        the name/label.
      </Dialog.Description>
    </Dialog.Header>
    <div class="space-y-4 py-2">
      <div class="space-y-1.5">
        <Label for="add-name">Name</Label>
        <Input
          id="add-name"
          bind:value={addName}
          placeholder="e.g. FreeStyle Libre 2 sensors"
        />
      </div>
      <div class="space-y-1.5">
        <Label for="add-category">Category</Label>
        <Select.Root
          type="single"
          value={String(addCategory)}
          onValueChange={(v) => (addCategory = Number(v))}
        >
          <Select.Trigger id="add-category">
            {categoryLabels[addCategory]}
          </Select.Trigger>
          <Select.Content>
            {#each categoryOrder as c (c)}
              <Select.Item value={String(c)} label={categoryLabels[c]} />
            {/each}
          </Select.Content>
        </Select.Root>
      </div>
      <div class="space-y-1.5">
        <Label for="add-label">Label / notes (optional)</Label>
        <Input
          id="add-label"
          bind:value={addLabel}
          placeholder="e.g. 4mm x 32g"
        />
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="add-threshold">Low-stock threshold</Label>
          <Input
            id="add-threshold"
            type="number"
            min="0"
            bind:value={addThreshold}
            placeholder="Optional"
          />
        </div>
        <div class="space-y-1.5">
          <Label for="add-qty">Starting quantity</Label>
          <Input id="add-qty" type="number" min="1" bind:value={addQuantity} />
        </div>
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="add-loc">Location (optional)</Label>
          <LocationCombobox id="add-loc" bind:value={addLocation} {locations} />
        </div>
        <div class="space-y-1.5">
          <Label for="add-exp">Expiry (optional)</Label>
          {#key addExpiryKey}
            <ExpiryInput id="add-exp" bind:value={addExpiry} format={fmtDate} />
          {/key}
        </div>
      </div>
    </div>
    <Dialog.Footer>
      <Button variant="outline" onclick={() => (addOpen = false)}>
        Cancel
      </Button>
      <Button onclick={submitAdd} disabled={!addValid || addBusy}>Add</Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>

<!-- Restock dialog -->
<Dialog.Root bind:open={restockOpen}>
  <Dialog.Content class="sm:max-w-[420px]">
    <Dialog.Header>
      <Dialog.Title>Restock {restockItem?.name}</Dialog.Title>
      <Dialog.Description>Adds a new batch of stock.</Dialog.Description>
    </Dialog.Header>
    <div class="space-y-4 py-2">
      <div class="space-y-1.5">
        <Label for="restock-amount">Quantity</Label>
        <Input
          id="restock-amount"
          type="number"
          min="1"
          bind:value={restockAmount}
        />
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="restock-loc">Location (optional)</Label>
          <LocationCombobox
            id="restock-loc"
            bind:value={restockLocation}
            {locations}
          />
        </div>
        <div class="space-y-1.5">
          <Label for="restock-exp">Expiry (optional)</Label>
          {#key restockExpiryKey}
            <ExpiryInput
              id="restock-exp"
              bind:value={restockExpiry}
              format={fmtDate}
            />
          {/key}
        </div>
      </div>
    </div>
    <Dialog.Footer>
      <Button variant="outline" onclick={() => (restockOpen = false)}>
        Cancel
      </Button>
      <Button
        onclick={submitRestock}
        disabled={restockAmount <= 0 || restockBusy}
      >
        Restock
      </Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>

<!-- Use / Log waste dialog -->
<Dialog.Root bind:open={useOpen}>
  <Dialog.Content class="sm:max-w-[440px]">
    <Dialog.Header>
      <Dialog.Title>
        {useIsWaste ? "Log waste" : "Use"} — {useItem?.name}
      </Dialog.Title>
      <Dialog.Description>
        {useIsWaste ? "Record discarded stock." : "Remove stock from a batch."}
      </Dialog.Description>
    </Dialog.Header>
    <div class="space-y-4 py-2">
      <div class="space-y-1.5">
        <Label for="use-batch">Batch</Label>
        <Select.Root type="single" bind:value={useBatchId}>
          <Select.Trigger id="use-batch">
            {(useItem?.openBatches ?? []).find((b) => b.id === useBatchId)
              ? batchLabel(
                  (useItem?.openBatches ?? []).find((b) => b.id === useBatchId)!
                )
              : "Select a batch"}
          </Select.Trigger>
          <Select.Content>
            {#each useItem?.openBatches ?? [] as batch (batch.id)}
              <Select.Item value={batch.id ?? ""} label={batchLabel(batch)} />
            {/each}
          </Select.Content>
        </Select.Root>
      </div>
      <div class="space-y-1.5">
        <Label for="use-amount">Quantity</Label>
        <Input id="use-amount" type="number" min="1" bind:value={useAmount} />
      </div>
      {#if useIsWaste}
        <div class="space-y-1.5">
          <Label for="use-reason">Reason</Label>
          <Select.Root
            type="single"
            value={String(useReason)}
            onValueChange={(v) => (useReason = Number(v))}
          >
            <Select.Trigger id="use-reason">
              {["None", "Expired", "Damaged", "Lost", "Correction"][useReason]}
            </Select.Trigger>
            <Select.Content>
              <Select.Item
                value={String(InventoryTransactionReason.Expired)}
                label="Expired"
              />
              <Select.Item
                value={String(InventoryTransactionReason.Damaged)}
                label="Damaged"
              />
              <Select.Item
                value={String(InventoryTransactionReason.Lost)}
                label="Lost"
              />
              <Select.Item
                value={String(InventoryTransactionReason.Correction)}
                label="Correction"
              />
            </Select.Content>
          </Select.Root>
        </div>
      {/if}
      <div class="space-y-1.5">
        <Label for="use-note">Note (optional)</Label>
        <Input id="use-note" bind:value={useNote} />
      </div>
      {#if useError}
        <p class="text-sm text-destructive">{useError}</p>
      {/if}
    </div>
    <Dialog.Footer>
      <Button variant="outline" onclick={() => (useOpen = false)}>
        Cancel
      </Button>
      <Button
        onclick={submitUse}
        disabled={!useBatchId || useAmount <= 0 || useBusy}
      >
        {useIsWaste ? "Log waste" : "Use"}
      </Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>
