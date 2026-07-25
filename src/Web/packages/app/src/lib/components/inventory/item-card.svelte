<script lang="ts">
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Button } from "$lib/components/ui/button";
  import { Badge } from "$lib/components/ui/badge";
  import {
    ChevronDown,
    ChevronRight,
    RefreshCw,
    Trash2,
    Undo2,
  } from "lucide-svelte";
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
</script>

<Card>
  <CardContent class="space-y-4 p-5">
    <div class="flex items-start justify-between gap-2">
      <div class="min-w-0">
        <p class="truncate font-semibold">{name}</p>
        {#if label}
          <p class="truncate text-sm text-muted-foreground">{label}</p>
        {/if}
      </div>
      <div class="flex items-center gap-2">
        {#if isLow}
          <Badge variant="destructive">Low</Badge>
        {/if}
        {#if onDelete}
          <Button
            variant="ghost"
            size="icon"
            class="h-7 w-7 text-muted-foreground"
            onclick={onDelete}
            aria-label="Delete item"
          >
            <Trash2 class="h-4 w-4" />
          </Button>
        {/if}
      </div>
    </div>

    <div class="grid grid-cols-4 gap-2 text-sm">
      <div>
        <p class="text-xs text-muted-foreground">
          {showTotal ? "Here" : "In stock"}
        </p>
        <p class="font-semibold">
          {inStock}
          {#if showTotal}
            <span class="text-xs font-normal text-muted-foreground">
              / {inStockTotal}
            </span>
          {/if}
        </p>
      </div>
      <div>
        <p class="text-xs text-muted-foreground">Threshold</p>
        <p class="font-semibold">{lowStockThreshold ?? "—"}</p>
      </div>
      <div>
        <p class="text-xs text-muted-foreground">Runs out</p>
        <p class="font-semibold">
          {projectedRunOut ? format(projectedRunOut) : "—"}
        </p>
      </div>
      <div>
        <p class="text-xs text-muted-foreground">Next expiry</p>
        <p class="font-semibold">{format(nextExpiry)}</p>
      </div>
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
              <span>{batch.location || "Not in a stash"}</span>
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

    <div class="flex flex-wrap gap-2">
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
        <Trash2 class="h-3.5 w-3.5" />
        Log waste
      </Button>
    </div>
  </CardContent>
</Card>
