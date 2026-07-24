using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Nocturne.Infrastructure.Data.Entities;

namespace Nocturne.Infrastructure.Data.Entities.V4.Inventory;

/// <summary>
/// PostgreSQL entity for one distinct supply the tenant stocks.
/// Maps to <see cref="Nocturne.Core.Models.V4.Inventory.InventoryItemDefinition"/>.
/// </summary>
[Table("inventory_item_definitions")]
public class InventoryItemDefinitionEntity : ITenantScoped, ISoftDeletable, ISystemTimestamped
{
    /// <summary>The tenant this record belongs to.</summary>
    [Column("tenant_id")]
    public Guid TenantId { get; set; }

    /// <summary>Primary key — UUID v7.</summary>
    [Key]
    public Guid Id { get; set; }

    /// <summary>Grouping category, stored as string (e.g. "Insulin", "PumpSupplies").</summary>
    [Column("category")]
    [MaxLength(32)]
    public string Category { get; set; } = string.Empty;

    /// <summary>Display name (snapshotted from a linked catalog row when a link FK is set).</summary>
    [Column("name")]
    [MaxLength(256)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Free-text label/notes for specifics that don't warrant structured columns.</summary>
    [Column("label")]
    [MaxLength(1024)]
    public string? Label { get; set; }

    /// <summary>Low-stock threshold; null = no low-stock signal.</summary>
    [Column("low_stock_threshold")]
    public int? LowStockThreshold { get; set; }

    /// <summary>Insulin-category items only: units per container (e.g. 300 for a 3 mL U-100 cartridge).</summary>
    [Column("units_per_container")]
    public int? UnitsPerContainer { get; set; }

    /// <summary>Soft link to the supplied TrackerDefinition; nulled (not cascaded) if that is deleted.</summary>
    [Column("linked_tracker_definition_id")]
    public Guid? LinkedTrackerDefinitionId { get; set; }

    /// <summary>Soft link to the tenant's PatientInsulin row (Insulin only); nulled (not cascaded) on delete.</summary>
    [Column("linked_patient_insulin_id")]
    public Guid? LinkedPatientInsulinId { get; set; }

    /// <summary>Whether this item shows in the suggested/quick-add list.</summary>
    [Column("is_favorite")]
    public bool IsFavorite { get; set; }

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

    /// <summary>Navigation property for this item's batches.</summary>
    public virtual ICollection<InventoryBatchEntity> Batches { get; set; } = new List<InventoryBatchEntity>();
}
