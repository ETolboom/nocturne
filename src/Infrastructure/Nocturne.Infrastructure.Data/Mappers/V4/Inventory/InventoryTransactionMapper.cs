using Nocturne.Core.Models.V4.Inventory;
using Nocturne.Infrastructure.Data.Entities.V4.Inventory;

namespace Nocturne.Infrastructure.Data.Mappers.V4.Inventory;

/// <summary>
/// Maps between <see cref="InventoryTransaction"/> domain models and
/// <see cref="InventoryTransactionEntity"/> database entities. Append-only — no UpdateEntity.
/// </summary>
public static class InventoryTransactionMapper
{
    /// <summary>Convert a domain model to a new database entity.</summary>
    public static InventoryTransactionEntity ToEntity(InventoryTransaction model)
    {
        return new InventoryTransactionEntity
        {
            Id = model.Id == Guid.Empty ? Guid.CreateVersion7() : model.Id,
            ItemDefinitionId = model.ItemDefinitionId,
            BatchId = model.BatchId,
            Type = model.Type.ToString(),
            Reason = model.Reason.ToString(),
            ChangeAmount = model.ChangeAmount,
            QuantityAfter = model.QuantityAfter,
            Note = model.Note,
            Actor = model.Actor,
            SysCreatedAt = model.CreatedAt == default ? DateTime.UtcNow : model.CreatedAt,
            SysUpdatedAt = DateTime.UtcNow,
        };
    }

    /// <summary>Convert a database entity to a domain model.</summary>
    public static InventoryTransaction ToDomainModel(InventoryTransactionEntity entity)
    {
        return new InventoryTransaction
        {
            Id = entity.Id,
            ItemDefinitionId = entity.ItemDefinitionId,
            BatchId = entity.BatchId,
            Type = Enum.TryParse<InventoryTransactionType>(entity.Type, ignoreCase: true, out var type)
                ? type
                : InventoryTransactionType.Adjustment,
            Reason = Enum.TryParse<InventoryTransactionReason>(entity.Reason, ignoreCase: true, out var reason)
                ? reason
                : InventoryTransactionReason.None,
            ChangeAmount = entity.ChangeAmount,
            QuantityAfter = entity.QuantityAfter,
            Note = entity.Note,
            Actor = entity.Actor,
            CreatedAt = entity.SysCreatedAt,
        };
    }
}
