namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// The kind of change an <see cref="InventoryTransaction"/> records against a batch's quantity.
/// Matches the filter pills on the Inventory History screen.
/// </summary>
public enum InventoryTransactionType
{
    /// <summary>Stock added — a new batch received or an existing batch topped up.</summary>
    Restock,

    /// <summary>A user-confirmed "use 1" against a batch (manual-decrement categories).</summary>
    ManualUse,

    /// <summary>An automatic decrement triggered by a device event / tracker start (serial-matched).</summary>
    AutoUse,

    /// <summary>Stock removed because it expired.</summary>
    Expired,

    /// <summary>A manual correction (recount, loss, damage) that isn't a normal use.</summary>
    Adjustment,

    /// <summary>Undoes a prior transaction (e.g. an erroneous use).</summary>
    Reversal,
}
