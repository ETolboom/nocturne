namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// One append-only ledger entry recording a change to a batch's quantity. Powers the History screen.
/// Never mutated after write — a correction is a new <see cref="InventoryTransactionType.Adjustment"/>
/// or <see cref="InventoryTransactionType.Reversal"/> row, not an edit.
/// </summary>
public class InventoryTransaction
{
    /// <summary>UUID v7 primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>The item definition this transaction belongs to (denormalized for cheap ledger queries).</summary>
    public Guid ItemDefinitionId { get; set; }

    /// <summary>The batch whose quantity changed.</summary>
    public Guid BatchId { get; set; }

    /// <summary>What kind of change this is.</summary>
    public InventoryTransactionType Type { get; set; }

    /// <summary>Why the change happened (for waste/adjustment/reversal); <see cref="InventoryTransactionReason.None"/> for plain restock/use.</summary>
    public InventoryTransactionReason Reason { get; set; }

    /// <summary>Signed delta applied to the batch quantity (+restock, -use).</summary>
    public int ChangeAmount { get; set; }

    /// <summary>
    /// The batch quantity after this change, read back from the same atomic statement that applied
    /// it (never computed client-side).
    /// </summary>
    public int QuantityAfter { get; set; }

    /// <summary>
    /// Optional free-text note or reference (e.g. a linked tracker instance / device event id) that
    /// explains this row on the ledger.
    /// </summary>
    public string? Note { get; set; }

    /// <summary>Who/what performed the change (user id, connector, "system"), if known.</summary>
    public string? Actor { get; set; }

    /// <summary>When the change happened (UTC).</summary>
    public DateTime CreatedAt { get; set; }
}
