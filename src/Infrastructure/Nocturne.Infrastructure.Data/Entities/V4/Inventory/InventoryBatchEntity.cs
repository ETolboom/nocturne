using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Nocturne.Infrastructure.Data.Entities;

namespace Nocturne.Infrastructure.Data.Entities.V4.Inventory;

/// <summary>
/// PostgreSQL entity for one lot/expiry/location of a supply.
/// Maps to <see cref="Nocturne.Core.Models.V4.Inventory.InventoryBatch"/>.
/// </summary>
[Table("inventory_batches")]
public class InventoryBatchEntity : ITenantScoped, ISoftDeletable, ISystemTimestamped
{
    /// <summary>The tenant this record belongs to.</summary>
    [Column("tenant_id")]
    public Guid TenantId { get; set; }

    /// <summary>Primary key — UUID v7.</summary>
    [Key]
    public Guid Id { get; set; }

    /// <summary>The item definition this batch stocks.</summary>
    [Column("item_definition_id")]
    public Guid ItemDefinitionId { get; set; }

    /// <summary>
    /// Current on-hand count. A CHECK constraint enforces non-negativity at the database level;
    /// the repository only ever mutates this through an atomic guarded UPDATE.
    /// </summary>
    [Column("quantity")]
    public int Quantity { get; set; }

    /// <summary>Manufacturer lot/batch number, if known.</summary>
    [Column("batch_lot_number")]
    [MaxLength(128)]
    public string? BatchLotNumber { get; set; }

    /// <summary>Expiration date, if known.</summary>
    [Column("expiration_date")]
    public DateOnly? ExpirationDate { get; set; }

    /// <summary>Production/manufacture date, if known.</summary>
    [Column("production_date")]
    public DateOnly? ProductionDate { get; set; }

    /// <summary>GTIN parsed from a scan, if any.</summary>
    [Column("gtin")]
    [MaxLength(64)]
    public string? Gtin { get; set; }

    /// <summary>Serial number, if the item carries one.</summary>
    [Column("serial_number")]
    [MaxLength(128)]
    public string? SerialNumber { get; set; }

    /// <summary>Free-text storage location.</summary>
    [Column("location")]
    [MaxLength(256)]
    public string? Location { get; set; }

    /// <summary>System tracking: when the record was inserted.</summary>
    [AuditIgnored]
    [Column("sys_created_at")]
    public DateTime SysCreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>System tracking: when the record was last updated.</summary>
    [AuditIgnored]
    [Column("sys_updated_at")]
    public DateTime SysUpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Soft-delete timestamp; non-null hides the row via the global query filter.</summary>
    [AuditIgnored]
    [Column("deleted_at")]
    public DateTime? DeletedAt { get; set; }

    /// <summary>Navigation property for the parent item definition.</summary>
    public virtual InventoryItemDefinitionEntity? ItemDefinition { get; set; }
}
