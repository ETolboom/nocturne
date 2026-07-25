<script lang="ts">
  import { page } from "$app/state";
  import { Button } from "$lib/components/ui/button";
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Input } from "$lib/components/ui/input";
  import { Label } from "$lib/components/ui/label";
  import * as Dialog from "$lib/components/ui/dialog";
  import * as Select from "$lib/components/ui/select";
  import * as ToggleGroup from "$lib/components/ui/toggle-group";
  import { Separator } from "$lib/components/ui/separator";
  import ItemCard from "$lib/components/inventory/item-card.svelte";
  import ItemTable from "$lib/components/inventory/item-table.svelte";
  import type { ItemRow } from "$lib/components/inventory/item-row";
  import ExpiryInput from "$lib/components/inventory/expiry-input.svelte";
  import { PersistedState } from "runed";
  import {
    ArrowLeft,
    LayoutGrid,
    MapPin,
    Package,
    Rows3,
    TriangleAlert,
    Undo2,
  } from "lucide-svelte";
  import {
    getLocationDetail,
    restock,
    consume,
  } from "$api/generated/inventories.generated.remote";
  import {
    InventoryTransactionReason,
    InventoryTransactionType,
    type InventoryBatch,
    type InventoryLocationItem,
  } from "$lib/api/generated/nocturne-api-client";

  const slug = $derived(page.params.slug ?? "");
  const detailQuery = $derived(getLocationDetail(slug));
  const detail = $derived(detailQuery.current);
  const items = $derived(detail?.items ?? []);

  // Commands invalidate the locations *summary*, not this parameterised query — the codegen has no
  // stash name in scope inside a consume — so the page refreshes itself after every mutation.
  async function refresh() {
    await detailQuery.refresh();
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

  // Shared with the Overview, so switching view on one page carries to the other.
  const viewMode = new PersistedState<"grid" | "table">(
    "inventory:view-mode",
    "grid"
  );

  const tableRows = $derived<ItemRow[]>(
    items.map((item) => ({
      id: item.id ?? "",
      name: item.name ?? "",
      label: item.label,
      inStock: item.inStockHere ?? 0,
      inStockTotal: item.inStockTotal,
      lowStockThreshold: item.lowStockThreshold,
      isLow: item.isLow ?? false,
      nextExpiry: item.nextExpiry,
      batches: item.batchesHere ?? [],
    }))
  );

  function itemById(id: string): InventoryLocationItem | undefined {
    return items.find((i) => i.id === id);
  }

  function batchLabel(b: InventoryBatch): string {
    const parts: string[] = [`${b.quantity} left`];
    if (b.batchLotNumber) parts.push(`lot ${b.batchLotNumber}`);
    if (b.expirationDate) parts.push(`exp ${fmtDate(b.expirationDate)}`);
    else parts.push("no expiry");
    return parts.join(" · ");
  }

  // --- Restock into this stash ---
  let restockOpen = $state(false);
  let restockItem = $state<InventoryLocationItem | null>(null);
  let restockAmount = $state<number>(1);
  let restockLot = $state("");
  let restockSerial = $state("");
  let restockExpiry = $state("");
  let restockExpiryKey = $state(0);
  let restockBusy = $state(false);

  function openRestock(item: InventoryLocationItem) {
    restockItem = item;
    restockAmount = 1;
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
          // Restocking from a stash page adds to that stash — the whole point of being here.
          location: detail?.isUnassigned
            ? undefined
            : (detail?.name ?? undefined),
          batchLotNumber: restockLot.trim() || undefined,
          serialNumber:
            restockAmount === 1 ? restockSerial.trim() || undefined : undefined,
          expirationDate: restockExpiry || undefined,
        },
      });
      await refresh();
      restockOpen = false;
    } finally {
      restockBusy = false;
    }
  }

  // --- Use / Log waste from this stash ---
  let useOpen = $state(false);
  let useItem = $state<InventoryLocationItem | null>(null);
  let useBatchId = $state<string>("");
  let useAmount = $state<number>(1);
  let useIsWaste = $state(false);
  let useReason = $state<number>(InventoryTransactionReason.None);
  let useNote = $state("");
  let useError = $state<string | null>(null);
  let useBusy = $state(false);

  function openUse(item: InventoryLocationItem) {
    useItem = item;
    // Defaults to a plain use; waste is a deliberate reclassification inside the dialog.
    useIsWaste = false;
    // Safe to preselect here: every batch on this page is in the stash you're looking at, so the
    // first-to-expire one is unambiguous in a way it never is on the global Overview.
    useBatchId = item.batchesHere?.[0]?.id ?? "";
    useAmount = 1;
    useReason = InventoryTransactionReason.Expired;
    useNote = "";
    useError = null;
    useOpen = true;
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
      await refresh();
      useOpen = false;
    } catch (err) {
      useError = (err as Error)?.message ?? "Could not update stock.";
    } finally {
      useBusy = false;
    }
  }
</script>

<div class="container mx-auto space-y-6 p-6">
  <div class="flex items-start gap-3">
    <Button
      variant="ghost"
      size="icon"
      href="/inventory/locations"
      aria-label="Back to stashes"
    >
      <ArrowLeft class="h-4 w-4" />
    </Button>
    <div class="flex flex-1 items-center gap-2">
      {#if detail?.isUnassigned}
        <Package class="h-5 w-5 text-muted-foreground" />
      {:else}
        <MapPin class="h-5 w-5 text-muted-foreground" />
      {/if}
      <div>
        <h1 class="text-2xl font-bold tracking-tight">
          {detail?.name ?? "Main supply"}
        </h1>
        <p class="text-muted-foreground">
          {#if detail?.isUnassigned}
            {detail?.totalUnits ?? 0} unit{(detail?.totalUnits ?? 0) === 1
              ? ""
              : "s"} that aren't split out into a named stash.
          {:else}
            {detail?.totalUnits ?? 0} unit{(detail?.totalUnits ?? 0) === 1
              ? ""
              : "s"} kept here.
          {/if}
        </p>
      </div>
    </div>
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
        <ToggleGroup.Item value="grid" aria-label="Grid view" title="Grid view">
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
  </div>

  {#if items.length === 0}
    <Card>
      <CardContent class="p-10 text-center text-sm text-muted-foreground">
        Nothing is kept here right now.
      </CardContent>
    </Card>
  {:else if viewMode.current === "table"}
    <!-- No Stash column: this page is one stash, so it would repeat the heading on every row. -->
    <ItemTable
      rows={tableRows}
      format={fmtDate}
      showLocations={false}
      onRestock={(row) => {
        const item = itemById(row.id);
        if (item) openRestock(item);
      }}
      onUse={(row) => {
        const item = itemById(row.id);
        if (item) openUse(item);
      }}
    />
  {:else}
    <div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
      {#each items as item (item.id)}
        <ItemCard
          name={item.name ?? ""}
          label={item.label}
          inStock={item.inStockHere ?? 0}
          inStockTotal={item.inStockTotal}
          lowStockThreshold={item.lowStockThreshold}
          isLow={item.isLow ?? false}
          nextExpiry={item.nextExpiry}
          batches={item.batchesHere ?? []}
          format={fmtDate}
          onRestock={() => openRestock(item)}
          onUse={() => openUse(item)}
        />
      {/each}
    </div>
  {/if}
</div>

<!-- Restock dialog: the stash is fixed to this page, so there's no location field. -->
<Dialog.Root bind:open={restockOpen}>
  <Dialog.Content class="sm:max-w-[420px]">
    <Dialog.Header>
      <Dialog.Title>Restock {restockItem?.name}</Dialog.Title>
      <Dialog.Description>
        Adds a new batch to {detail?.isUnassigned
          ? "your main supply"
          : detail?.name}.
      </Dialog.Description>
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
          <Label for="restock-lot">Lot number</Label>
          <Input
            id="restock-lot"
            bind:value={restockLot}
            placeholder="e.g. A23F4B"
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
      <!-- Only for a batch of one: a serial names a single unit, so there's nowhere to put five. -->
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
        Removes stock from {detail?.isUnassigned
          ? "your main supply"
          : detail?.name} and records what happened to it.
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
      <!-- One batch is no choice at all — the field would only ever restate what's already on the
           card, so it appears once there's actually something to pick between. -->
      {#if (useItem?.batchesHere?.length ?? 0) > 1}
        <div class="space-y-1.5">
          <Label for="use-batch">Batch</Label>
          <Select.Root type="single" bind:value={useBatchId}>
            <Select.Trigger id="use-batch">
              {(useItem?.batchesHere ?? []).find((b) => b.id === useBatchId)
                ? batchLabel(
                    (useItem?.batchesHere ?? []).find(
                      (b) => b.id === useBatchId
                    )!
                  )
                : "Select a batch"}
            </Select.Trigger>
            <Select.Content>
              {#each useItem?.batchesHere ?? [] as batch (batch.id)}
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
