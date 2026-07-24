using Nocturne.Core.Models.V4.Inventory;
using Nocturne.Infrastructure.Data.Entities.V4.Inventory;

namespace Nocturne.Infrastructure.Data.Mappers.V4.Inventory;

/// <summary>
/// Maps between <see cref="InventoryItemDefinition"/> domain models and
/// <see cref="InventoryItemDefinitionEntity"/> database entities.
/// </summary>
public static class InventoryItemDefinitionMapper
{
    /// <summary>Convert a domain model to a new database entity.</summary>
    public static InventoryItemDefinitionEntity ToEntity(InventoryItemDefinition model)
    {
        return new InventoryItemDefinitionEntity
        {
            Id = model.Id == Guid.Empty ? Guid.CreateVersion7() : model.Id,
            Category = model.Category.ToString(),
            Name = model.Name,
            Label = model.Label,
            LowStockThreshold = model.LowStockThreshold,
            UnitsPerContainer = model.UnitsPerContainer,
            LinkedTrackerDefinitionId = model.LinkedTrackerDefinitionId,
            LinkedPatientInsulinId = model.LinkedPatientInsulinId,
            IsFavorite = model.IsFavorite,
            SysCreatedAt = DateTime.UtcNow,
            SysUpdatedAt = DateTime.UtcNow,
        };
    }

    /// <summary>Convert a database entity to a domain model.</summary>
    public static InventoryItemDefinition ToDomainModel(InventoryItemDefinitionEntity entity)
    {
        return new InventoryItemDefinition
        {
            Id = entity.Id,
            Category = Enum.TryParse<InventoryCategory>(entity.Category, ignoreCase: true, out var category)
                ? category
                : InventoryCategory.Misc,
            Name = entity.Name,
            Label = entity.Label,
            LowStockThreshold = entity.LowStockThreshold,
            UnitsPerContainer = entity.UnitsPerContainer,
            LinkedTrackerDefinitionId = entity.LinkedTrackerDefinitionId,
            LinkedPatientInsulinId = entity.LinkedPatientInsulinId,
            IsFavorite = entity.IsFavorite,
            CreatedAt = entity.SysCreatedAt,
            ModifiedAt = entity.SysUpdatedAt,
        };
    }

    /// <summary>Update an existing entity from a domain model (link FKs and Name are managed by the repository, not overwritten here blindly).</summary>
    public static void UpdateEntity(InventoryItemDefinitionEntity entity, InventoryItemDefinition model)
    {
        entity.Category = model.Category.ToString();
        entity.Name = model.Name;
        entity.Label = model.Label;
        entity.LowStockThreshold = model.LowStockThreshold;
        entity.UnitsPerContainer = model.UnitsPerContainer;
        entity.LinkedTrackerDefinitionId = model.LinkedTrackerDefinitionId;
        entity.LinkedPatientInsulinId = model.LinkedPatientInsulinId;
        entity.IsFavorite = model.IsFavorite;
    }
}
