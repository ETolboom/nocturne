using Nocturne.Core.Models.V4.Inventory;
using Nocturne.Infrastructure.Data.Entities.V4.Inventory;

namespace Nocturne.Infrastructure.Data.Mappers.V4.Inventory;

/// <summary>
/// Maps between <see cref="InventoryBatch"/> domain models and <see cref="InventoryBatchEntity"/>
/// database entities.
/// </summary>
public static class InventoryBatchMapper
{
    /// <summary>Convert a domain model to a new database entity.</summary>
    public static InventoryBatchEntity ToEntity(InventoryBatch model)
    {
        return new InventoryBatchEntity
        {
            Id = model.Id == Guid.Empty ? Guid.CreateVersion7() : model.Id,
            ItemDefinitionId = model.ItemDefinitionId,
            Quantity = model.Quantity,
            BatchLotNumber = model.BatchLotNumber,
            ExpirationDate = model.ExpirationDate,
            ProductionDate = model.ProductionDate,
            Gtin = model.Gtin,
            SerialNumber = model.SerialNumber,
            Location = model.Location,
            SysCreatedAt = DateTime.UtcNow,
            SysUpdatedAt = DateTime.UtcNow,
        };
    }

    /// <summary>Convert a database entity to a domain model.</summary>
    public static InventoryBatch ToDomainModel(InventoryBatchEntity entity)
    {
        return new InventoryBatch
        {
            Id = entity.Id,
            ItemDefinitionId = entity.ItemDefinitionId,
            Quantity = entity.Quantity,
            BatchLotNumber = entity.BatchLotNumber,
            ExpirationDate = entity.ExpirationDate,
            ProductionDate = entity.ProductionDate,
            Gtin = entity.Gtin,
            SerialNumber = entity.SerialNumber,
            Location = entity.Location,
            CreatedAt = entity.SysCreatedAt,
            ModifiedAt = entity.SysUpdatedAt,
        };
    }

    /// <summary>
    /// Update an existing entity's metadata fields from a domain model. Deliberately does NOT touch
    /// <see cref="InventoryBatchEntity.Quantity"/> — quantity is only ever changed through the
    /// concurrency-safe atomic restock/consume path, never a read-modify-write mapper.
    /// </summary>
    public static void UpdateEntity(InventoryBatchEntity entity, InventoryBatch model)
    {
        entity.BatchLotNumber = model.BatchLotNumber;
        entity.ExpirationDate = model.ExpirationDate;
        entity.ProductionDate = model.ProductionDate;
        entity.Gtin = model.Gtin;
        entity.SerialNumber = model.SerialNumber;
        entity.Location = model.Location;
    }
}
