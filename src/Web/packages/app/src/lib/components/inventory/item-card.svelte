<script lang="ts">
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Button } from "$lib/components/ui/button";
  import * as Tooltip from "$lib/components/ui/tooltip";
  import {
    ChevronDown,
    ChevronRight,
    RefreshCw,
    Trash2,
    TriangleAlert,
    Undo2,
  } from "lucide-svelte";
  import { cn } from "$lib/utils";
  import type { InventoryBatch } from "$lib/api/generated/nocturne-api-client";

  interface Props {
    name: string;
    label?: string | null;
    /** Units on hand in whatever scope this card is showing. */
    inStock: number;
    /**
     * Units on hand everywhere. Pass it only on a location page, where it's the
     * "of 12 total" context; the Overview is already global, so there it would
     * just repeat `inStock`.
     */
    inStockTotal?: number | null;
    lowStockThreshold?: number | null;
    isLow: boolean;
    // DateOnly fields arrive from the generated client as Date, not string.
    nextExpiry?: Date | string | null;
    projectedRunOut?: Date | string | null;
    /** The batches this card can draw from, already FEFO-ordered by the server. */
    batches: InventoryBatch[];
    /** Locale-formatted date, passed in so the card holds no formatting rules. */
    format: (d: Date | string | null | undefined) => string;
    onRestock: () => void;
    /**
     * Opens the consume dialog. Using stock and writing it off are the same act
     * to the API — one `consume` call differing by reason — so they're one
     * button here and the outcome is chosen inside.
     */
    onUse: () => void;
    onDelete?: () => void;
  }

  let {
    name,
    label,
    inStock,
    inStockTotal = null,
    lowStockThreshold,
    isLow,
    nextExpiry,
    projectedRunOut,
    batches,
    format,
    onRestock,
    onUse,
    onDelete,
  }: Props = $props();

  let expanded = $state(false);

  const hasStock = $derived(batches.length > 0);
  // Only worth showing the denominator when it says something `inStock` doesn't.
  const showTotal = $derived(inStockTotal !== null && inStockTotal !== inStock);

  // The count is the thing you came to the card for, so it reads as the number with only the
  // scope under it. The threshold it's measured against moves to the warning tooltip: it matters
  // when you're short and is noise the rest of the time.
  const countCaption = $derived(
    showTotal ? `here of ${inStockTotal}` : "in stock"
  );

  const lowExplanation = $derived(
    lowStockThreshold != null
      ? `Low stock: ${inStock} left, at or below the ${lowStockThreshold} you want to keep.`
      : `Low stock: ${inStock} left.`
  );
</script>

<Card>
  <CardContent class="space-y-4 p-5">
    <div class="flex items-start justify-between gap-3">
      <div class="min-w-0 flex-1">
        <div class="flex items-center gap-1.5">
          {#if isLow}
            <!-- Warning, not destructive: low stock is something to act on, not something broken.
                 --status-warning is defined by every theme, so this tracks whichever is active.
                 The tooltip carries the threshold, which the caption used to spend a line on. -->
            <Tooltip.Provider>
              <Tooltip.Root>
                <Tooltip.Trigger
                  class="shrink-0"
                  aria-label={lowExplanation}
                  type="button"
                >
                  <TriangleAlert class="h-4 w-4 text-status-warning" />
                </Tooltip.Trigger>
                <Tooltip.Content>{lowExplanation}</Tooltip.Content>
              </Tooltip.Root>
            </Tooltip.Provider>
          {/if}
          <p class="truncate font-semibold">{name}</p>
        </div>
        {#if label}
          <p class="truncate text-sm text-muted-foreground">{label}</p>
        {/if}
      </div>

      <!-- The count is what the card is for, so it gets the size. Everything qualifying it — where
           it is, or what it's measured against — collapses into the caption underneath. -->
      <div class="shrink-0 text-right">
        <p
          class={cn(
            "text-3xl font-semibold leading-none tabular-nums",
            isLow && "text-status-warning"
          )}
        >
          {inStock}
        </p>
        <p class="mt-1 text-xs text-muted-foreground">{countCaption}</p>
      </div>
    </div>

    <div class="flex items-center gap-4 text-sm">
      <div class="min-w-0">
        <p class="text-xs text-muted-foreground">Next expiry</p>
        <p class="truncate font-medium">{format(nextExpiry)}</p>
      </div>
      {#if projectedRunOut}
        <div class="min-w-0">
          <p class="text-xs text-muted-foreground">Runs out</p>
          <p class="truncate font-medium">{format(projectedRunOut)}</p>
        </div>
      {/if}
    </div>

    {#if hasStock}
      <button
        type="button"
        class="flex items-center gap-1 text-xs text-muted-foreground hover:text-foreground"
        onclick={() => (expanded = !expanded)}
      >
        {#if expanded}
          <ChevronDown class="h-3.5 w-3.5" />
        {:else}
          <ChevronRight class="h-3.5 w-3.5" />
        {/if}
        {batches.length} batch{batches.length === 1 ? "" : "es"}
      </button>
      {#if expanded}
        <!-- Lot and serial sit under the stash rather than beside the count: they're what you check
             a recall notice or a carton against, so they need to be readable, but they aren't what
             you scan the list for. Serial only ever appears on a batch of one — the dialogs won't
             record one otherwise, since it names a single unit and a batch is a quantity of them. -->
        <ul class="space-y-1.5 rounded-md bg-muted/40 p-2 text-xs">
          {#each batches as batch (batch.id)}
            <li class="flex items-start justify-between gap-2">
              <div class="min-w-0">
                <span>{batch.location || "Main supply"}</span>
                {#if batch.batchLotNumber}
                  <span class="ml-1.5 font-mono text-muted-foreground">
                    lot {batch.batchLotNumber}
                  </span>
                {/if}
                {#if batch.serialNumber}
                  <span class="ml-1.5 font-mono text-muted-foreground">
                    sn {batch.serialNumber}
                  </span>
                {/if}
              </div>
              <span class="shrink-0 text-muted-foreground">
                {batch.quantity}{batch.expirationDate
                  ? ` · exp ${format(batch.expirationDate)}`
                  : ""}
              </span>
            </li>
          {/each}
        </ul>
      {/if}
    {/if}

    <div class="flex flex-wrap items-center gap-2">
      <Button variant="secondary" size="sm" onclick={onRestock}>
        <RefreshCw class="h-3.5 w-3.5" />
        Restock
      </Button>
      <!-- One button: using stock and writing it off are the same movement out of the batch, and
           the dialog asks which it was. Two buttons made the user classify before they'd been
           asked anything. -->
      <Button variant="outline" size="sm" disabled={!hasStock} onclick={onUse}>
        <Undo2 class="h-3.5 w-3.5" />
        Take out
      </Button>
      {#if onDelete}
        <!-- Pushed to the far end: deleting the item is a different order of action from spending
             or discarding its stock, and shouldn't sit in the same run of buttons. -->
        <Button
          variant="ghost"
          size="icon"
          class="ml-auto h-8 w-8 text-muted-foreground"
          onclick={onDelete}
          aria-label={`Delete ${name}`}
          title="Delete item"
        >
          <Trash2 class="h-4 w-4" />
        </Button>
      {/if}
    </div>
  </CardContent>
</Card>
