namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// A request to add stock. Either tops up an existing batch (<see cref="BatchId"/> set) or creates a
/// new batch (<see cref="NewBatch"/> set with the lot/expiry/location details).
/// </summary>
public sealed class InventoryRestockRequest
{
    /// <summary>The item being restocked.</summary>
    public Guid ItemDefinitionId { get; set; }

    /// <summary>Existing batch to top up. Null to create a new batch from <see cref="NewBatch"/>.</summary>
    public Guid? BatchId { get; set; }

    /// <summary>How many units/containers to add. Must be positive.</summary>
    public int Amount { get; set; }

    /// <summary>
    /// Details for a brand-new batch (lot, expiry, location, etc.). Ignored when <see cref="BatchId"/>
    /// is set. Its <see cref="InventoryBatch.Quantity"/> is taken from <see cref="Amount"/>.
    /// </summary>
    public InventoryBatch? NewBatch { get; set; }

    /// <summary>Optional ledger note.</summary>
    public string? Note { get; set; }

    /// <summary>Who/what performed the restock.</summary>
    public string? Actor { get; set; }
}

/// <summary>
/// A request to remove stock from one specific batch. v1 requires an explicit batch — the caller (UI)
/// picks which open batch a use draws from.
/// </summary>
public sealed class InventoryConsumeRequest
{
    /// <summary>The batch to draw down.</summary>
    public Guid BatchId { get; set; }

    /// <summary>How many units/containers to remove. Must be positive.</summary>
    public int Amount { get; set; }

    /// <summary>The kind of consumption (ManualUse, AutoUse, Expired, Adjustment, ...).</summary>
    public InventoryTransactionType Type { get; set; } = InventoryTransactionType.ManualUse;

    /// <summary>Why (for waste/adjustment); <see cref="InventoryTransactionReason.None"/> for a plain use.</summary>
    public InventoryTransactionReason Reason { get; set; } = InventoryTransactionReason.None;

    /// <summary>Optional ledger note / reference (e.g. a linked tracker instance id).</summary>
    public string? Note { get; set; }

    /// <summary>Who/what performed the consumption.</summary>
    public string? Actor { get; set; }
}
