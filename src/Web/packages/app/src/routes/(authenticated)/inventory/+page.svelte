<script lang="ts">
  import { Button } from "$lib/components/ui/button";
  import { Badge } from "$lib/components/ui/badge";
  import { Input } from "$lib/components/ui/input";
  import { Label } from "$lib/components/ui/label";
  import * as Dialog from "$lib/components/ui/dialog";
  import * as Select from "$lib/components/ui/select";
  import * as Command from "$lib/components/ui/command";
  import * as Collapsible from "$lib/components/ui/collapsible";
  import * as ToggleGroup from "$lib/components/ui/toggle-group";
  import { Separator } from "$lib/components/ui/separator";
  import LocationCombobox from "$lib/components/inventory/location-combobox.svelte";
  import ExpiryInput from "$lib/components/inventory/expiry-input.svelte";
  import ItemCard from "$lib/components/inventory/item-card.svelte";
  import ItemTable from "$lib/components/inventory/item-table.svelte";
  import type { ItemRow } from "$lib/components/inventory/item-row";
  import { PersistedState } from "runed";
  import {
    MapPin,
    Package,
    Plus,
    ChevronDown,
    ChevronRight,
    PencilLine,
    LayoutGrid,
    Rows3,
    TriangleAlert,
    Undo2,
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

  // Always every item the tenant stocks. "What's in the travel bag?" is a different question, and
  // it has its own page — narrowing this one made items held elsewhere vanish from the only screen
  // that was supposed to show everything.
  const overview = getOverview();
  const items = $derived(overview.current?.items ?? []);

  const catalog = getCatalog();

  const locationsQuery = getLocations();
  const locations = $derived(locationsQuery.current ?? []);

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

  const allGroups = $derived.by(() => {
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

  // Whether to keep empty categories on screen once there's stock. Persisted so the choice survives
  // a reload, like the appearance preferences.
  const showEmptyCategories = new PersistedState(
    "inventory:show-empty-categories",
    false
  );

  // An empty inventory shows all six as a visual aid — they're the map of what you *could* track,
  // and there's nothing else on the page yet. Once anything is stocked that stops being guidance and
  // starts being clutter: someone who only uses a pump doesn't need four headings they'll never
  // open, so the empty ones fold behind a toggle.
  const emptyCount = $derived(
    allGroups.filter((g) => g.items.length === 0).length
  );
  const hideEmpty = $derived(items.length > 0 && !showEmptyCategories.current);
  const grouped = $derived(
    hideEmpty ? allGroups.filter((g) => g.items.length > 0) : allGroups
  );

  // Per-category expansion, client-only. Unset means "follow the default", so a category the user
  // hasn't touched opens as soon as it holds stock — landing on six collapsed headings hid every
  // supply behind a click each. An explicit toggle is remembered and wins over that.
  let openCategories = $state<Record<number, boolean | undefined>>({});

  function isOpen(category: number, itemCount: number): boolean {
    return openCategories[category] ?? itemCount > 0;
  }

  // Grid stays the default — it's what the page has always been, and the cards carry more per item.
  // The table is for scanning a stocked-up inventory in one pass. Persisted like the other view
  // preferences so the choice sticks.
  const viewMode = new PersistedState<"grid" | "table">(
    "inventory:view-mode",
    "grid"
  );

  // Flat and category-ordered: a table sorts by column, so collapsing it by category would just be
  // the grid with worse density. The category still rides along as a per-row label.
  const tableRows = $derived<ItemRow[]>(
    allGroups.flatMap((group) =>
      group.items.map((item) => ({
        id: item.id ?? "",
        name: item.name ?? "",
        label: item.label,
        category: group.label,
        inStock: item.inStock ?? 0,
        lowStockThreshold: item.lowStockThreshold,
        isLow: item.isLow ?? false,
        nextExpiry: item.nextExpiry,
        batches: item.openBatches ?? [],
      }))
    )
  );

  // The table's callbacks hand back a row; the dialogs want the item it came from.
  function itemById(id: string): InventoryOverviewItem | undefined {
    return items.find((i) => i.id === id);
  }

  function fmtDate(d: Date | string | undefined | null): string {
    if (!d) return "None";
    const date = typeof d === "string" ? new Date(d) : d;
    return date.toLocaleDateString(undefined, {
      year: "numeric",
      month: "short",
      day: "numeric",
    });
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
  let addLot = $state("");
  let addSerial = $state("");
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
    addLocation = "";
    addLot = "";
    addSerial = "";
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
          batchLotNumber: addLot.trim() || undefined,
          // Guarded on quantity as well as the field's visibility: typing a serial and then raising
          // the count shouldn't silently attach it to a batch it no longer describes.
          serialNumber:
            addQuantity === 1 ? addSerial.trim() || undefined : undefined,
          expirationDate: addExpiry || undefined,
        },
      });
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
  let restockLot = $state("");
  let restockSerial = $state("");
  let restockExpiry = $state("");
  let restockExpiryKey = $state(0);
  let restockBusy = $state(false);

  function openRestock(item: InventoryOverviewItem) {
    restockItem = item;
    restockAmount = 1;
    restockLocation = "";
    restockLot = "";
    restockSerial = "";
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
          batchLotNumber: restockLot.trim() || undefined,
          serialNumber:
            restockAmount === 1 ? restockSerial.trim() || undefined : undefined,
          expirationDate: restockExpiry || undefined,
        },
      });
      restockOpen = false;
    } finally {
      restockBusy = false;
    }
  }

  // --- Take-out dialog (explicit batch pick, per v1 decision) ---
  // Using stock and writing it off are one movement out of a batch — the API takes a single
  // consume call and distinguishes them by reason — so this is one dialog that asks what happened
  // rather than two buttons that made the user classify before being asked.
  let useOpen = $state(false);
  let useItem = $state<InventoryOverviewItem | null>(null);
  let useBatchId = $state<string>("");
  let useAmount = $state<number>(1);
  let useIsWaste = $state(false);
  let useReason = $state<number>(InventoryTransactionReason.Expired);
  let useNote = $state("");
  let useError = $state<string | null>(null);
  let useBusy = $state(false);

  function openUse(item: InventoryOverviewItem) {
    useItem = item;
    // Defaults to a plain use: that's the overwhelmingly common case, and waste is a deliberate
    // reclassification rather than something to land on by accident.
    useIsWaste = false;
    // Only preselect when every unit sits in one place. With stock split across stashes the
    // first-to-expire batch could be in a bag you aren't holding, and defaulting to it lets a use be
    // logged against the wrong one without the user ever seeing which. The server counts the stashes
    // (folding casing the same way the Stashes page does) so this stays a comparison, not a tally.
    useBatchId =
      (item.locationCount ?? 0) === 1 ? (item.openBatches?.[0]?.id ?? "") : "";
    useAmount = 1;
    useReason = InventoryTransactionReason.Expired;
    useNote = "";
    useError = null;
    useOpen = true;
  }

  // Leads with the stash: when stock is split, where a batch is kept is the thing being chosen
  // between, so it shouldn't be buried after the count.
  function batchLabel(b: InventoryBatch): string {
    const parts: string[] = [b.location || "Main supply", `${b.quantity} left`];
    if (b.batchLotNumber) parts.push(`lot ${b.batchLotNumber}`);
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
      {#if items.length > 0}
        <ToggleGroup.Root
          type="single"
          variant="outline"
          size="sm"
          value={viewMode.current}
          onValueChange={(v: string) => {
            if (v === "grid" || v === "table") viewMode.current = v;
          }}
        >
          <ToggleGroup.Item
            value="grid"
            aria-label="Grid view"
            title="Grid view"
          >
            <LayoutGrid class="h-4 w-4" />
          </ToggleGroup.Item>
          <ToggleGroup.Item
            value="table"
            aria-label="Table view"
            title="Table view"
          >
            <Rows3 class="h-4 w-4" />
          </ToggleGroup.Item>
        </ToggleGroup.Root>
      {/if}
      {#if locations.length > 0}
        <!-- Locations are a place to go, not a lens on this page: narrowing here hid whatever was
             kept elsewhere from the one screen meant to show everything. -->
        <Button variant="outline" class="gap-1.5" href="/inventory/locations">
          <MapPin class="h-4 w-4" />
          Stashes
        </Button>
      {/if}
      <Button onclick={() => openPicker()}>
        <Plus class="h-4 w-4" />
        Add item
      </Button>
    </div>
  </div>

  {#if items.length === 0}
    <p class="text-sm text-muted-foreground">
      Nothing tracked yet — expand a category below to add your first supply.
    </p>
  {/if}

  {#if viewMode.current === "table" && items.length > 0}
    <ItemTable
      rows={tableRows}
      format={fmtDate}
      onRestock={(row) => {
        const item = itemById(row.id);
        if (item) openRestock(item);
      }}
      onUse={(row) => {
        const item = itemById(row.id);
        if (item) openUse(item);
      }}
      onDelete={(row) => {
        const item = itemById(row.id);
        if (item) handleDelete(item);
      }}
    />
  {:else}
    <div class="space-y-2">
      {#each grouped as group (group.category)}
        <Collapsible.Root
          open={isOpen(group.category, group.items.length)}
          onOpenChange={(open: boolean) =>
            (openCategories[group.category] = open)}
        >
          <h2>
            <Collapsible.Trigger
              class="flex w-full items-center gap-2 rounded-md px-1 py-2 text-left transition-colors hover:bg-muted/40"
            >
              {#if isOpen(group.category, group.items.length)}
                <ChevronDown class="h-4 w-4 text-muted-foreground" />
              {:else}
                <ChevronRight class="h-4 w-4 text-muted-foreground" />
              {/if}
              <span class="text-lg font-semibold">{group.label}</span>
              <Badge variant="secondary">{group.items.length}</Badge>
              {#if group.lowCount > 0}
                <!-- Warning, matching the cards it summarises: destructive red reads as an error,
                     and being low on supplies is a prompt to reorder, not a fault. -->
                <span
                  class="inline-flex items-center gap-1 rounded-full border border-status-warning/40 bg-status-warning/10 px-2 py-0.5 text-xs font-medium text-status-warning"
                >
                  <TriangleAlert class="h-3 w-3" />
                  {group.lowCount} low
                </span>
              {/if}
            </Collapsible.Trigger>
          </h2>
          <Collapsible.Content>
            <div class="grid gap-4 pt-3 pb-2 sm:grid-cols-2 xl:grid-cols-3">
              {#each group.items as item (item.id)}
                <ItemCard
                  name={item.name ?? ""}
                  label={item.label}
                  inStock={item.inStock ?? 0}
                  inStockTotal={null}
                  lowStockThreshold={item.lowStockThreshold}
                  isLow={item.isLow ?? false}
                  nextExpiry={item.nextExpiry}
                  projectedRunOut={item.projectedRunOut}
                  batches={item.openBatches ?? []}
                  format={fmtDate}
                  onRestock={() => openRestock(item)}
                  onUse={() => openUse(item)}
                  onDelete={() => handleDelete(item)}
                />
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

      {#if items.length > 0 && emptyCount > 0}
        <button
          type="button"
          class="px-1 py-2 text-sm text-muted-foreground hover:text-foreground"
          onclick={() =>
            (showEmptyCategories.current = !showEmptyCategories.current)}
        >
          {#if hideEmpty}
            Show {emptyCount} empty categor{emptyCount === 1 ? "y" : "ies"}
          {:else}
            Hide empty categories
          {/if}
        </button>
      {/if}
    </div>
  {/if}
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
    <!-- Split so the heading carries the "optional" instead of every label repeating it: above the
         rule is what an item needs to exist, below is what you happen to know about this batch. -->
    <div class="space-y-4 py-2">
      <div class="space-y-1.5">
        <Label for="add-name">Name</Label>
        <Input
          id="add-name"
          bind:value={addName}
          placeholder="e.g. FreeStyle Libre 2 sensors"
        />
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="add-category">Category</Label>
          <Select.Root
            type="single"
            value={String(addCategory)}
            onValueChange={(v) => (addCategory = Number(v))}
          >
            <Select.Trigger id="add-category" class="w-full">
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
          <Label for="add-qty">Starting quantity</Label>
          <Input id="add-qty" type="number" min="1" bind:value={addQuantity} />
        </div>
      </div>

      <div class="flex items-center gap-3 pt-1">
        <span class="text-xs font-medium text-muted-foreground">
          Additional
        </span>
        <Separator class="flex-1" />
      </div>

      <div class="space-y-1.5">
        <Label for="add-label">Label / notes</Label>
        <Input
          id="add-label"
          bind:value={addLabel}
          placeholder="e.g. 4mm x 32g"
        />
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="add-loc">Location</Label>
          <LocationCombobox id="add-loc" bind:value={addLocation} {locations} />
        </div>
        <div class="space-y-1.5">
          <Label for="add-threshold">Low-stock threshold</Label>
          <Input
            id="add-threshold"
            type="number"
            min="0"
            bind:value={addThreshold}
            placeholder="Warn below…"
          />
        </div>
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="add-exp">Expiry</Label>
          {#key addExpiryKey}
            <ExpiryInput id="add-exp" bind:value={addExpiry} format={fmtDate} />
          {/key}
        </div>
        <div class="space-y-1.5">
          <Label for="add-lot">Lot number</Label>
          <Input id="add-lot" bind:value={addLot} placeholder="e.g. A23F4B" />
        </div>
      </div>
      <!-- Serial identifies one physical unit, so it can only be recorded when the batch is one
           unit. Adding five sensors would give five serials and nowhere to put them; the field
           disappears rather than quietly attaching one of them to the whole batch. -->
      {#if addQuantity === 1}
        <div class="space-y-1.5">
          <Label for="add-serial">Serial number</Label>
          <Input
            id="add-serial"
            bind:value={addSerial}
            placeholder="e.g. SN-99182"
          />
        </div>
      {/if}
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
      <div class="flex items-center gap-3 pt-1">
        <span class="text-xs font-medium text-muted-foreground">
          Additional
        </span>
        <Separator class="flex-1" />
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="restock-loc">Location</Label>
          <LocationCombobox
            id="restock-loc"
            bind:value={restockLocation}
            {locations}
          />
        </div>
        <div class="space-y-1.5">
          <Label for="restock-exp">Expiry</Label>
          {#key restockExpiryKey}
            <ExpiryInput
              id="restock-exp"
              bind:value={restockExpiry}
              format={fmtDate}
            />
          {/key}
        </div>
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div class="space-y-1.5">
          <Label for="restock-lot">Lot number</Label>
          <Input
            id="restock-lot"
            bind:value={restockLot}
            placeholder="e.g. A23F4B"
          />
        </div>
        {#if restockAmount === 1}
          <div class="space-y-1.5">
            <Label for="restock-serial">Serial number</Label>
            <Input
              id="restock-serial"
              bind:value={restockSerial}
              placeholder="e.g. SN-99182"
            />
          </div>
        {/if}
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
      <Dialog.Title>Take out {useItem?.name}</Dialog.Title>
      <Dialog.Description>
        Removes stock and records what happened to it.
      </Dialog.Description>
    </Dialog.Header>
    <div class="space-y-4 py-2">
      <!-- Both outcomes are the same movement out of the batch; only the ledger entry differs. -->
      <div class="space-y-1.5">
        <Label>What happened</Label>
        <ToggleGroup.Root
          type="single"
          variant="outline"
          value={useIsWaste ? "waste" : "used"}
          onValueChange={(v: string) => {
            if (v) useIsWaste = v === "waste";
          }}
          class="w-full"
        >
          <ToggleGroup.Item value="used" class="flex-1 gap-1.5">
            <Undo2 class="h-3.5 w-3.5" />
            Used it
          </ToggleGroup.Item>
          <ToggleGroup.Item value="waste" class="flex-1 gap-1.5">
            <TriangleAlert class="h-3.5 w-3.5" />
            Wasted it
          </ToggleGroup.Item>
        </ToggleGroup.Root>
      </div>
      <!-- One batch is no choice at all, so the field only appears when there's something to pick
           between. That is also exactly when the pick matters: more than one batch means stock may
           be split across stashes, and openUse leaves it unselected so it has to be chosen. -->
      {#if (useItem?.openBatches?.length ?? 0) > 1}
        <div class="space-y-1.5">
          <Label for="use-batch">Batch</Label>
          <Select.Root type="single" bind:value={useBatchId}>
            <Select.Trigger id="use-batch">
              {(useItem?.openBatches ?? []).find((b) => b.id === useBatchId)
                ? batchLabel(
                    (useItem?.openBatches ?? []).find(
                      (b) => b.id === useBatchId
                    )!
                  )
                : "Select where you're using from..."}
            </Select.Trigger>
            <Select.Content>
              {#each useItem?.openBatches ?? [] as batch (batch.id)}
                <Select.Item value={batch.id ?? ""} label={batchLabel(batch)} />
              {/each}
            </Select.Content>
          </Select.Root>
        </div>
      {/if}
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
        Take out
      </Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>
