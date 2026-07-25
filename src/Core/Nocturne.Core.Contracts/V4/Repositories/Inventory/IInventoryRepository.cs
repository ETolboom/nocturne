using Nocturne.Core.Models.V4.Inventory;

namespace Nocturne.Core.Contracts.V4.Repositories.Inventory;

/// <summary>
/// Repository port for the tenant's supply inventory: item definitions, their batches, and the
/// append-only stock-change ledger. All stock mutations go through this port's concurrency-safe
/// consume/restock methods rather than read-modify-write on <see cref="InventoryBatch.Quantity"/>.
/// </summary>
public interface IInventoryRepository
{
    // --- Item definitions ---

    /// <summary>Returns all item definitions for the tenant (Overview source), newest first.</summary>
    Task<IEnumerable<InventoryItemDefinition>> GetAllItemsAsync(CancellationToken ct = default);

    /// <summary>Returns one item definition by id, or null.</summary>
    Task<InventoryItemDefinition?> GetItemAsync(Guid id, CancellationToken ct = default);

    /// <summary>Creates a new item definition.</summary>
    Task<InventoryItemDefinition> CreateItemAsync(InventoryItemDefinition model, WriteOrigin origin, CancellationToken ct = default);

    /// <summary>Updates an existing item definition's metadata (not stock).</summary>
    Task<InventoryItemDefinition> UpdateItemAsync(Guid id, InventoryItemDefinition model, WriteOrigin origin, CancellationToken ct = default);

    /// <summary>Soft-deletes an item definition and its batches.</summary>
    Task DeleteItemAsync(Guid id, WriteOrigin origin, CancellationToken ct = default);

    // --- Batches ---

    /// <summary>Returns the open (quantity &gt; 0, not soft-deleted) batches for an item, FEFO-ordered (earliest expiry first, nulls last).</summary>
    Task<IEnumerable<InventoryBatch>> GetOpenBatchesAsync(Guid itemDefinitionId, CancellationToken ct = default);

    /// <summary>Returns all batches (any quantity) for an item.</summary>
    Task<IEnumerable<InventoryBatch>> GetBatchesForItemAsync(Guid itemDefinitionId, CancellationToken ct = default);

    /// <summary>
    /// Returns the distinct storage locations currently in use across the tenant's open batches,
    /// alphabetically. <see cref="InventoryBatch.Location"/> is free text with no taxonomy, so this is
    /// what the UI offers as suggestions instead of letting the user retype (and misspell) one.
    /// </summary>
    Task<IEnumerable<string>> GetLocationsAsync(CancellationToken ct = default);

    /// <summary>
    /// Returns one summary row per stash holding open stock, alphabetically, plus a trailing bucket
    /// for stock with no location set. Locations are grouped case-insensitively, so "car" and "Car"
    /// are one stash displayed in its most recently used casing.
    ///
    /// The bucket is only appended when at least one <em>named</em> stash exists: with no stashes
    /// there is nothing to contrast it against — every item is implicitly loose — so the concept
    /// stays out of the UI entirely rather than the frontend deciding when to hide it.
    /// </summary>
    Task<IReadOnlyList<InventoryLocationSummary>> GetLocationSummariesAsync(CancellationToken ct = default);

    /// <summary>
    /// Returns the items holding open stock at one location, each with what's held here, that item's
    /// global total for context, and the batches here in FEFO order. Matching is case-insensitive;
    /// pass null to select the stock with no location set.
    /// </summary>
    Task<IReadOnlyList<InventoryLocationItem>> GetLocationContentsAsync(string? location, CancellationToken ct = default);

    /// <summary>
    /// Adds stock. If <paramref name="batchId"/> is supplied, tops up that batch atomically; otherwise
    /// creates a new batch from <paramref name="batch"/>. Writes a Restock ledger row in the same
    /// transaction and returns the resulting batch plus the ledger entry.
    /// </summary>
    Task<InventoryStockChange> RestockAsync(InventoryRestockRequest request, WriteOrigin origin, CancellationToken ct = default);

    /// <summary>
    /// Removes stock from a specific batch atomically and writes a ledger row in the same transaction.
    /// Rejects (returns an <see cref="InventoryStockResult.InsufficientStock"/> result) if the batch
    /// lacks the requested quantity — stock never goes negative. <see cref="InventoryTransaction.QuantityAfter"/>
    /// is read back from the same statement that applied the change.
    /// </summary>
    Task<InventoryStockResult> ConsumeAsync(InventoryConsumeRequest request, WriteOrigin origin, CancellationToken ct = default);

    // --- Ledger ---

    /// <summary>Returns the tenant-wide transaction ledger, newest first, optionally filtered by type.</summary>
    Task<IEnumerable<InventoryTransaction>> GetTransactionsAsync(InventoryTransactionType? type, int limit, int offset, CancellationToken ct = default);

    /// <summary>Returns the transaction ledger for a single item, newest first.</summary>
    Task<IEnumerable<InventoryTransaction>> GetTransactionsForItemAsync(Guid itemDefinitionId, int limit, int offset, CancellationToken ct = default);
}
