namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// The History screen payload: upcoming expirations plus the filterable transaction ledger.
/// </summary>
public sealed record InventoryHistory
{
    /// <summary>Open batches with an expiration date, soonest first — the "Upcoming expirations" table.</summary>
    public required IReadOnlyList<InventoryExpiringBatch> UpcomingExpirations { get; init; }

    /// <summary>The transaction ledger rows, newest first (already filtered by type if requested).</summary>
    public required IReadOnlyList<InventoryLedgerEntry> Ledger { get; init; }
}

/// <summary>One row of the "Upcoming expirations" table: a batch with stock and an expiry date.</summary>
public sealed record InventoryExpiringBatch
{
    /// <summary>The batch id.</summary>
    public required Guid BatchId { get; init; }

    /// <summary>The owning item definition id.</summary>
    public required Guid ItemDefinitionId { get; init; }

    /// <summary>The item's display name.</summary>
    public required string ItemName { get; init; }

    /// <summary>Remaining count in this batch.</summary>
    public required int Remaining { get; init; }

    /// <summary>The expiration date.</summary>
    public required DateOnly ExpirationDate { get; init; }

    /// <summary>Lot number, if known.</summary>
    public string? BatchLotNumber { get; init; }

    /// <summary>Storage location, if set.</summary>
    public string? Location { get; init; }
}

/// <summary>One ledger row joined with its item's display name for the History table.</summary>
public sealed record InventoryLedgerEntry
{
    /// <summary>The transaction.</summary>
    public required InventoryTransaction Transaction { get; init; }

    /// <summary>The owning item's display name (denormalized for the ledger table's Item column).</summary>
    public required string ItemName { get; init; }
}
