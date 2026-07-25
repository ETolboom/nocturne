<script lang="ts">
  import * as Table from "$lib/components/ui/table";
  import * as Tooltip from "$lib/components/ui/tooltip";
  import { Button } from "$lib/components/ui/button";
  import { RefreshCw, Trash2, TriangleAlert, Undo2 } from "lucide-svelte";
  import { cn } from "$lib/utils";
  import type { InventoryBatch } from "$lib/api/generated/nocturne-api-client";
  import type { ItemRow } from "./item-row";

  interface Props {
    rows: ItemRow[];
    /** Locale-formatted date, passed in so the table holds no formatting rules. */
    format: (d: Date | string | null | undefined) => string;
    /**
     * Shows the Stash column. Off on a location page, where it's the whole
     * page.
     */
    showLocations?: boolean;
    onRestock: (row: ItemRow) => void;
    /**
     * Opens the take-out dialog, which asks whether the stock was used or
     * wasted.
     */
    onUse: (row: ItemRow) => void;
    onDelete?: (row: ItemRow) => void;
  }

  let {
    rows,
    format,
    showLocations = true,
    onRestock,
    onUse,
    onDelete,
  }: Props = $props();

  // Spells out what "low" means for this row, since the triangle alone doesn't say by how much.
  function lowExplanation(row: ItemRow): string {
    return row.lowStockThreshold != null
      ? `Low stock: ${row.inStock} left, at or below the ${row.lowStockThreshold} you want to keep.`
      : `Low stock: ${row.inStock} left.`;
  }

  // The stashes a row's stock sits in, deduped case-insensitively the way the server groups them.
  // Reading "Home closet, Travel bag" in a cell is the table's answer to the card's expandable
  // batch list — the same fact, without needing a disclosure per row.
  function stashes(batches: InventoryBatch[]): string {
    const seen = new Map<string, string>();
    for (const b of batches) {
      const name = b.location?.trim() || "Main supply";
      const key = name.toLowerCase();
      if (!seen.has(key)) seen.set(key, name);
    }
    return [...seen.values()].join(", ") || "—";
  }
</script>

<div class="overflow-x-auto rounded-md border">
  <Table.Root>
    <Table.Header>
      <!-- The shared cell style is a flat p-2, which leaves the outer columns flush against the
           table border. Pad the first and last so the content sits inside the frame. -->
      <Table.Row>
        <Table.Head class="pl-4">Item</Table.Head>
        <Table.Head class="text-right">In stock</Table.Head>
        <Table.Head class="text-right">Threshold</Table.Head>
        <Table.Head>Next expiry</Table.Head>
        {#if showLocations}
          <Table.Head>Stash</Table.Head>
        {/if}
        <Table.Head class="text-right">Batches</Table.Head>
        <!-- w-px keeps the actions column to its content; the header text would otherwise stretch
             it and leave a gap between Batches and the buttons. -->
        <Table.Head class="w-px pr-4">
          <span class="sr-only">Actions</span>
        </Table.Head>
      </Table.Row>
    </Table.Header>
    <Table.Body>
      {#each rows as row (row.id)}
        <Table.Row>
          <Table.Cell class="pl-4">
            <div class="flex items-center gap-1.5">
              {#if row.isLow}
                <Tooltip.Provider>
                  <Tooltip.Root>
                    <Tooltip.Trigger
                      class="shrink-0"
                      aria-label={lowExplanation(row)}
                      type="button"
                    >
                      <TriangleAlert class="h-4 w-4 text-status-warning" />
                    </Tooltip.Trigger>
                    <Tooltip.Content>{lowExplanation(row)}</Tooltip.Content>
                  </Tooltip.Root>
                </Tooltip.Provider>
              {/if}
              <div class="min-w-0">
                <p class="truncate font-medium">{row.name}</p>
                {#if row.label}
                  <p class="truncate text-xs text-muted-foreground">
                    {row.label}
                  </p>
                {/if}
              </div>
            </div>
            {#if row.category}
              <p class="text-xs text-muted-foreground">{row.category}</p>
            {/if}
          </Table.Cell>
          <Table.Cell
            class={cn(
              "text-right font-medium tabular-nums",
              row.isLow && "text-status-warning"
            )}
          >
            {row.inStock}
            {#if row.inStockTotal != null && row.inStockTotal !== row.inStock}
              <span class="text-xs font-normal text-muted-foreground">
                / {row.inStockTotal}
              </span>
            {/if}
          </Table.Cell>
          <Table.Cell class="text-right tabular-nums text-muted-foreground">
            {row.lowStockThreshold ?? "—"}
          </Table.Cell>
          <Table.Cell class="text-muted-foreground">
            {format(row.nextExpiry)}
          </Table.Cell>
          {#if showLocations}
            <Table.Cell class="text-muted-foreground">
              {stashes(row.batches)}
            </Table.Cell>
          {/if}
          <Table.Cell class="text-right tabular-nums text-muted-foreground">
            {row.batches.length}
          </Table.Cell>
          <Table.Cell class="pr-4">
            <div class="flex justify-end gap-1">
              <Button
                variant="ghost"
                size="icon"
                class="h-8 w-8"
                onclick={() => onRestock(row)}
                aria-label={`Restock ${row.name}`}
                title="Restock"
              >
                <RefreshCw class="h-3.5 w-3.5" />
              </Button>
              <Button
                variant="ghost"
                size="icon"
                class="h-8 w-8"
                disabled={row.batches.length === 0}
                onclick={() => onUse(row)}
                aria-label={`Take out ${row.name}`}
                title="Take out"
              >
                <Undo2 class="h-3.5 w-3.5" />
              </Button>
              {#if onDelete}
                <Button
                  variant="ghost"
                  size="icon"
                  class="h-8 w-8 text-muted-foreground"
                  onclick={() => onDelete(row)}
                  aria-label={`Delete ${row.name}`}
                  title="Delete item"
                >
                  <Trash2 class="h-3.5 w-3.5" />
                </Button>
              {/if}
            </div>
          </Table.Cell>
        </Table.Row>
      {/each}
    </Table.Body>
  </Table.Root>
</div>
