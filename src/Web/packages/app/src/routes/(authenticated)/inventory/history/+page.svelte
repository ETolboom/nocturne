<script lang="ts">
  import { Card, CardContent } from "$lib/components/ui/card";
  import { Button } from "$lib/components/ui/button";
  import { Badge } from "$lib/components/ui/badge";
  import * as Table from "$lib/components/ui/table";
  import { CalendarClock, History as HistoryIcon } from "lucide-svelte";
  import { getHistory } from "$api/generated/inventories.generated.remote";
  import { InventoryTransactionType } from "$lib/api/generated/nocturne-api-client";

  // Filter pills: All + one per transaction type, matching the mockup.
  const filters: { label: string; value: number | null }[] = [
    { label: "All", value: null },
    { label: "Expired", value: InventoryTransactionType.Expired },
    { label: "Manual use", value: InventoryTransactionType.ManualUse },
    { label: "Auto use", value: InventoryTransactionType.AutoUse },
    { label: "Restock", value: InventoryTransactionType.Restock },
    { label: "Adjustment", value: InventoryTransactionType.Adjustment },
    { label: "Reversal", value: InventoryTransactionType.Reversal },
  ];

  let activeFilter = $state<number | null>(null);

  const history = $derived(
    getHistory(
      activeFilter === null
        ? {}
        : { type: activeFilter as InventoryTransactionType }
    )
  );
  const data = $derived(history.current);

  const typeLabels: Record<number, string> = {
    [InventoryTransactionType.Restock]: "Restock",
    [InventoryTransactionType.ManualUse]: "Manual use",
    [InventoryTransactionType.AutoUse]: "Automatic use",
    [InventoryTransactionType.Expired]: "Expired",
    [InventoryTransactionType.Adjustment]: "Adjustment",
    [InventoryTransactionType.Reversal]: "Reversal",
  };

  function fmtDate(d: Date | string | undefined | null): string {
    if (!d) return "—";
    const date = typeof d === "string" ? new Date(d) : d;
    return date.toLocaleDateString(undefined, {
      year: "numeric",
      month: "short",
      day: "numeric",
    });
  }

  function isSoon(d: Date | string): boolean {
    const date = typeof d === "string" ? new Date(d) : d;
    const days = (date.getTime() - Date.now()) / (1000 * 60 * 60 * 24);
    return days <= 30;
  }
</script>

<div class="container mx-auto p-6 space-y-8">
  <div>
    <h1 class="text-2xl font-bold tracking-tight">Inventory History</h1>
    <p class="text-muted-foreground">
      Upcoming expirations and a global transaction ledger across all items.
    </p>
  </div>

  <!-- Upcoming expirations -->
  <section class="space-y-3">
    <div class="flex items-center gap-2">
      <CalendarClock class="h-5 w-5" />
      <h2 class="text-lg font-semibold">Upcoming expirations</h2>
      <Badge variant="secondary">
        {data?.upcomingExpirations?.length ?? 0}
      </Badge>
    </div>
    <Card>
      <CardContent class="p-0">
        <Table.Root>
          <Table.Header>
            <Table.Row>
              <Table.Head>Item</Table.Head>
              <Table.Head>Remaining</Table.Head>
              <Table.Head>Expires</Table.Head>
              <Table.Head>Lot</Table.Head>
              <Table.Head>Storage</Table.Head>
            </Table.Row>
          </Table.Header>
          <Table.Body>
            {#each data?.upcomingExpirations ?? [] as row (row.batchId)}
              <Table.Row>
                <Table.Cell class="font-medium">{row.itemName}</Table.Cell>
                <Table.Cell>{row.remaining}</Table.Cell>
                <Table.Cell>
                  <span class="inline-flex items-center gap-2">
                    {fmtDate(row.expirationDate)}
                    {#if row.expirationDate && isSoon(row.expirationDate)}
                      <Badge
                        variant="outline"
                        class="border-amber-500 text-amber-600"
                      >
                        Soon
                      </Badge>
                    {/if}
                  </span>
                </Table.Cell>
                <Table.Cell class="text-muted-foreground">
                  {row.batchLotNumber || "—"}
                </Table.Cell>
                <Table.Cell class="text-muted-foreground">
                  {row.location || "Main supply"}
                </Table.Cell>
              </Table.Row>
            {:else}
              <Table.Row>
                <Table.Cell
                  colspan={5}
                  class="py-6 text-center text-muted-foreground"
                >
                  No upcoming expirations.
                </Table.Cell>
              </Table.Row>
            {/each}
          </Table.Body>
        </Table.Root>
      </CardContent>
    </Card>
  </section>

  <!-- Transaction ledger -->
  <section class="space-y-3">
    <div class="flex items-center gap-2">
      <HistoryIcon class="h-5 w-5" />
      <h2 class="text-lg font-semibold">Transaction ledger</h2>
    </div>

    <div class="flex flex-wrap gap-2">
      {#each filters as f (f.label)}
        <Button
          variant={activeFilter === f.value ? "default" : "outline"}
          size="sm"
          onclick={() => (activeFilter = f.value)}
        >
          {f.label}
        </Button>
      {/each}
    </div>

    <Card>
      <CardContent class="p-0">
        <Table.Root>
          <Table.Header>
            <Table.Row>
              <Table.Head>Date</Table.Head>
              <Table.Head>Item</Table.Head>
              <Table.Head>Type</Table.Head>
              <Table.Head>Change</Table.Head>
              <Table.Head>After</Table.Head>
              <Table.Head>Reason</Table.Head>
            </Table.Row>
          </Table.Header>
          <Table.Body>
            {#each data?.ledger ?? [] as entry (entry.transaction?.id)}
              <Table.Row>
                <Table.Cell class="text-muted-foreground">
                  {fmtDate(entry.transaction?.createdAt)}
                </Table.Cell>
                <Table.Cell class="font-medium">{entry.itemName}</Table.Cell>
                <Table.Cell>
                  {typeLabels[entry.transaction?.type ?? 0]}
                </Table.Cell>
                <Table.Cell>
                  {(entry.transaction?.changeAmount ?? 0) > 0 ? "+" : ""}{entry
                    .transaction?.changeAmount}
                </Table.Cell>
                <Table.Cell>{entry.transaction?.quantityAfter}</Table.Cell>
                <Table.Cell class="text-muted-foreground">
                  {entry.transaction?.note || "—"}
                </Table.Cell>
              </Table.Row>
            {:else}
              <Table.Row>
                <Table.Cell
                  colspan={6}
                  class="py-6 text-center text-muted-foreground"
                >
                  No transactions yet.
                </Table.Cell>
              </Table.Row>
            {/each}
          </Table.Body>
        </Table.Root>
      </CardContent>
    </Card>
  </section>
</div>
