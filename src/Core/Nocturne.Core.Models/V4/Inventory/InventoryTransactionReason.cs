namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// Why a non-use inventory change happened, so the History ledger explains its numbers rather than
/// showing bare quantities. A closed enum for v1 (widening to new reasons later is a
/// non-breaking migration). Normal restocks/uses carry <see cref="None"/> — their meaning is
/// already conveyed by the <see cref="InventoryTransactionType"/>.
/// </summary>
public enum InventoryTransactionReason
{
    /// <summary>No specific reason — a plain restock or use whose type already explains it.</summary>
    None,

    /// <summary>Stock discarded because it passed its expiration date.</summary>
    Expired,

    /// <summary>Stock damaged and discarded (dropped vial, kinked cannula, torn packaging).</summary>
    Damaged,

    /// <summary>Stock lost or misplaced.</summary>
    Lost,

    /// <summary>A recount correction to reconcile tracked stock with physical stock.</summary>
    Correction,
}
