import type { InventoryBatch } from "$lib/api/generated/nocturne-api-client";

/**
 * One row of the inventory table, flattened from whichever payload the page
 * holds — the Overview's items or a single stash's contents. Those two have
 * different shapes, so the table takes this instead of either DTO.
 */
export interface ItemRow {
  id: string;
  name: string;
  label?: string | null;
  /** Category heading, shown when the view spans more than one. */
  category?: string;
  inStock: number;
  /** Total across every stash — only meaningful on a location page. */
  inStockTotal?: number | null;
  lowStockThreshold?: number | null;
  isLow: boolean;
  nextExpiry?: Date | string | null;
  batches: InventoryBatch[];
}
