<script lang="ts">
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Button } from "$lib/components/ui/button";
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
    onUse: () => void;
    onLogWaste: () => void;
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
    onLogWaste,
    onDelete,
  }: Props = $props();

  let expanded = $state(false);

  const hasStock = $derived(batches.length > 0);
  // Only worth showing the denominator when it says something `inStock` doesn't.
  const showTotal = $derived(inStockTotal !== null && inStockTotal !== inStock);

  // The count is the thing you came to the card for, so it reads as the number and everything
  // qualifying it — where, and what it's measured against — sits under it in small type.
  const countCaption = $derived.by(() => {
    if (showTotal) return `here of ${inStockTotal}`;
    if (lowStockThreshold != null) return `of ${lowStockThreshold} wanted`;
    return "in stock";
  });
</script>

<Card>
  <CardContent class="space-y-4 p-5">
    <div class="flex items-start justify-between gap-3">
      <div class="min-w-0 flex-1">
        <div class="flex items-center gap-1.5">
          {#if isLow}
            <!-- Warning, not destructive: low stock is something to act on, not something broken.
                 --status-warning is defined by every theme, so this tracks whichever is active. -->
            <TriangleAlert class="h-4 w-4 shrink-0 text-status-warning" />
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
        <ul class="space-y-1 rounded-md bg-muted/40 p-2 text-xs">
          {#each batches as batch (batch.id)}
            <li class="flex items-center justify-between gap-2">
              <span>{batch.location || "Main supply"}</span>
              <span class="text-muted-foreground">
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
      <Button variant="outline" size="sm" disabled={!hasStock} onclick={onUse}>
        <Undo2 class="h-3.5 w-3.5" />
        Use
      </Button>
      <Button
        variant="ghost"
        size="sm"
        disabled={!hasStock}
        onclick={onLogWaste}
      >
        <TriangleAlert class="h-3.5 w-3.5" />
        Log waste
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
