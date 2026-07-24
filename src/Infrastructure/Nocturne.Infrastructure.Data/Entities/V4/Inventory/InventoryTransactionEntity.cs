using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Nocturne.Infrastructure.Data.Entities;

namespace Nocturne.Infrastructure.Data.Entities.V4.Inventory;

/// <summary>
/// PostgreSQL entity for one append-only ledger entry.
/// Maps to <see cref="Nocturne.Core.Models.V4.Inventory.InventoryTransaction"/>.
/// </summary>
/// <remarks>
/// Append-only: never soft-deleted or updated (no <see cref="ISoftDeletable"/>). A correction is a
/// new Adjustment/Reversal row. Timestamped via <see cref="ISystemTimestamped"/> for consistency
/// with the rest of the schema; <c>sys_created_at</c> is the ledger date.
/// </remarks>
[Table("inventory_transactions")]
public class InventoryTransactionEntity : ITenantScoped, ISystemTimestamped
{
    /// <summary>The tenant this record belongs to.</summary>
    [Column("tenant_id")]
    public Guid TenantId { get; set; }

    /// <summary>Primary key — UUID v7.</summary>
    [Key]
    public Guid Id { get; set; }

    /// <summary>The item definition this transaction belongs to (denormalized for cheap ledger queries).</summary>
    [Column("item_definition_id")]
    public Guid ItemDefinitionId { get; set; }

    /// <summary>The batch whose quantity changed.</summary>
    [Column("batch_id")]
    public Guid BatchId { get; set; }

    /// <summary>Transaction type, stored as string (e.g. "Restock", "ManualUse").</summary>
    [Column("type")]
    [MaxLength(32)]
    public string Type { get; set; } = string.Empty;

    /// <summary>Reason, stored as string (e.g. "Expired", "None").</summary>
    [Column("reason")]
    [MaxLength(32)]
    public string Reason { get; set; } = string.Empty;

    /// <summary>Signed delta applied to the batch quantity.</summary>
    [Column("change_amount")]
    public int ChangeAmount { get; set; }

    /// <summary>Batch quantity after the change (read back from the atomic UPDATE).</summary>
    [Column("quantity_after")]
    public int QuantityAfter { get; set; }

    /// <summary>Optional free-text note / reference explaining the row.</summary>
    [Column("note")]
    [MaxLength(1024)]
    public string? Note { get; set; }

    /// <summary>Who/what performed the change.</summary>
    [Column("actor")]
    [MaxLength(256)]
    public string? Actor { get; set; }

    /// <summary>System tracking: when the record was inserted (the ledger date).</summary>
    [AuditIgnored]
    [Column("sys_created_at")]
    public DateTime SysCreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>System tracking: when the record was last updated (unused; append-only).</summary>
    [AuditIgnored]
    [Column("sys_updated_at")]
    public DateTime SysUpdatedAt { get; set; } = DateTime.UtcNow;
}
