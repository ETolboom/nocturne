namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// The outcome of a successful stock mutation: the affected batch after the change and the ledger
/// row that recorded it.
/// </summary>
/// <param name="Batch">The batch as it stands after the change (with the new quantity).</param>
/// <param name="Transaction">The ledger entry written for the change.</param>
public sealed record InventoryStockChange(InventoryBatch Batch, InventoryTransaction Transaction);

/// <summary>
/// The outcome of a consume attempt. Consume can fail without an exception when a batch lacks stock,
/// so callers get a discriminated result rather than a thrown error for the expected "not enough"
/// case. <see cref="Change"/> is non-null iff <see cref="Status"/> is
/// <see cref="InventoryStockResultStatus.Success"/>.
/// </summary>
/// <param name="Status">Whether the consume succeeded and, if not, why.</param>
/// <param name="Change">The applied change, present only on success.</param>
public sealed record InventoryStockResult(InventoryStockResultStatus Status, InventoryStockChange? Change)
{
    /// <summary>Convenience: a successful result wrapping <paramref name="change"/>.</summary>
    public static InventoryStockResult Success(InventoryStockChange change) =>
        new(InventoryStockResultStatus.Success, change);

    /// <summary>Convenience: the requested batch didn't have enough stock.</summary>
    public static InventoryStockResult InsufficientStock() =>
        new(InventoryStockResultStatus.InsufficientStock, null);

    /// <summary>Convenience: the requested batch (or its item) doesn't exist for this tenant.</summary>
    public static InventoryStockResult NotFound() =>
        new(InventoryStockResultStatus.NotFound, null);
}

/// <summary>Discriminates the outcome of a consume attempt.</summary>
public enum InventoryStockResultStatus
{
    /// <summary>The change was applied and a ledger row written.</summary>
    Success,

    /// <summary>The batch existed but lacked the requested quantity; nothing changed.</summary>
    InsufficientStock,

    /// <summary>The batch or item was not found for this tenant; nothing changed.</summary>
    NotFound,
}
