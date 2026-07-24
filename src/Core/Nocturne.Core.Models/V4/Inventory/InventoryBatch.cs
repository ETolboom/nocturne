namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// One lot/expiry (or storage location) of a supply received into stock. A single
/// <see cref="InventoryItemDefinition"/> can have several open batches at once — different expiry
/// dates, or just the same stock split across places (diabetes bag, car, drawer). Almost every
/// field beyond <see cref="Quantity"/> is nullable because a barcode/data-matrix scan doesn't always
/// carry them.
/// </summary>
public class InventoryBatch
{
    /// <summary>UUID v7 primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>The item definition this batch stocks.</summary>
    public Guid ItemDefinitionId { get; set; }

    /// <summary>
    /// Current on-hand count for this batch (containers/units of the item). Never negative — the
    /// repository rejects a use that would take it below zero. Mutated only through the
    /// concurrency-safe atomic restock/consume path, never a read-then-write.
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>Manufacturer lot/batch number, if known.</summary>
    public string? BatchLotNumber { get; set; }

    /// <summary>Expiration date, if known. Drives the History expirations table and FEFO ordering.</summary>
    public DateOnly? ExpirationDate { get; set; }

    /// <summary>Production/manufacture date, if known.</summary>
    public DateOnly? ProductionDate { get; set; }

    /// <summary>GTIN parsed from the barcode/data-matrix, if scanned.</summary>
    public string? Gtin { get; set; }

    /// <summary>Serial number, if the item carries one (used later by serial-matched auto-consume).</summary>
    public string? SerialNumber { get; set; }

    /// <summary>
    /// Free-text storage location (e.g. "diabetes bag", "car"). No taxonomy — just another reason
    /// two batches of the same item exist side by side.
    /// </summary>
    public string? Location { get; set; }

    /// <summary>When this batch was received/created (UTC).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When this batch was last modified (UTC).</summary>
    public DateTime ModifiedAt { get; set; }
}
