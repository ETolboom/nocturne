<script lang="ts">
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Badge } from "$lib/components/ui/badge";
  import { ChevronRight, MapPin, Package } from "lucide-svelte";
  import { getLocationSummaries } from "$api/generated/inventories.generated.remote";

  const summariesQuery = getLocationSummaries();
  const summaries = $derived(summariesQuery.current ?? []);

  function fmtDate(d: Date | string | undefined | null): string {
    if (!d) return "—";
    const date = typeof d === "string" ? new Date(d) : d;
    return date.toLocaleDateString(undefined, {
      year: "numeric",
      month: "short",
      day: "numeric",
    });
  }
</script>

<div class="container mx-auto space-y-6 p-6">
  <div>
    <h1 class="text-2xl font-bold tracking-tight">Stashes</h1>
    <p class="text-muted-foreground">
      Where your supplies are kept. Everything here is also counted on the
      Overview — a stash is a subset of your total stock, not a separate one.
    </p>
  </div>

  {#if summaries.length === 0}
    <!-- The server sends nothing until a stash is actually named, so this covers
         both "no stock at all" and "stock, but none of it filed anywhere". -->
    <Card>
      <CardContent class="flex flex-col items-center gap-2 p-10 text-center">
        <MapPin class="h-8 w-8 text-muted-foreground" />
        <p class="font-medium">No stashes yet</p>
        <p class="max-w-md text-sm text-muted-foreground">
          All your stock lives on the Overview. Give a location when you add or
          restock an item — "Travel bag", "Home closet" — and it shows up here.
        </p>
      </CardContent>
    </Card>
  {:else}
    <div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
      {#each summaries as summary (summary.slug)}
        <a
          href={`/inventory/locations/${encodeURIComponent(summary.slug ?? "")}`}
          class="block rounded-xl transition-colors hover:bg-muted/40"
        >
          <Card class="h-full">
            <CardContent class="space-y-3 p-5">
              <div class="flex items-start justify-between gap-2">
                <div class="flex min-w-0 items-center gap-2">
                  {#if summary.isUnassigned}
                    <Package class="h-4 w-4 shrink-0 text-muted-foreground" />
                  {:else}
                    <MapPin class="h-4 w-4 shrink-0 text-muted-foreground" />
                  {/if}
                  <p class="truncate font-semibold">
                    {summary.name ?? "Not in a stash"}
                  </p>
                </div>
                <div class="flex shrink-0 items-center gap-2">
                  {#if summary.hasLowStock}
                    <Badge variant="destructive">Low</Badge>
                  {/if}
                  <ChevronRight class="h-4 w-4 text-muted-foreground" />
                </div>
              </div>

              <div class="grid grid-cols-3 gap-2 text-sm">
                <div>
                  <p class="text-xs text-muted-foreground">Items</p>
                  <p class="font-semibold">{summary.itemCount}</p>
                </div>
                <div>
                  <p class="text-xs text-muted-foreground">Units</p>
                  <p class="font-semibold">{summary.totalUnits}</p>
                </div>
                <div>
                  <p class="text-xs text-muted-foreground">Next expiry</p>
                  <p class="font-semibold">{fmtDate(summary.nextExpiry)}</p>
                </div>
              </div>
            </CardContent>
          </Card>
        </a>
      {/each}
    </div>
  {/if}
</div>
