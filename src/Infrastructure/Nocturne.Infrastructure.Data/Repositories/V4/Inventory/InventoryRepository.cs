using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nocturne.Core.Contracts.V4;
using Nocturne.Core.Contracts.V4.Repositories.Inventory;
using Nocturne.Core.Models.V4.Inventory;
using Nocturne.Infrastructure.Data.Entities.V4.Inventory;
using Nocturne.Infrastructure.Data.Mappers.V4.Inventory;
using Nocturne.Infrastructure.Data.Services;

namespace Nocturne.Infrastructure.Data.Repositories.V4.Inventory;

/// <summary>
/// Repository for the tenant's supply inventory. Stock mutations (restock/consume) are performed as
/// concurrency-safe atomic quantity updates guarded against lost updates and negative stock, with the
/// matching ledger row written in the same database transaction.
/// </summary>
public class InventoryRepository : IInventoryRepository
{
    private readonly ITenantDbContextFactory _contextFactory;
    private readonly ILogger<InventoryRepository> _logger;

    /// <summary>Initializes a new instance of the <see cref="InventoryRepository"/> class.</summary>
    public InventoryRepository(ITenantDbContextFactory contextFactory, ILogger<InventoryRepository> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    // --- Item definitions ---

    /// <inheritdoc />
    public async Task<IEnumerable<InventoryItemDefinition>> GetAllItemsAsync(CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entities = await ctx.InventoryItemDefinitions
            .AsNoTracking()
            .OrderBy(e => e.Category)
            .ThenBy(e => e.Name)
            .ToListAsync(ct);
        return entities.Select(InventoryItemDefinitionMapper.ToDomainModel);
    }

    /// <inheritdoc />
    public async Task<InventoryItemDefinition?> GetItemAsync(Guid id, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entity = await ctx.InventoryItemDefinitions.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct);
        return entity is null ? null : InventoryItemDefinitionMapper.ToDomainModel(entity);
    }

    /// <inheritdoc />
    public async Task<InventoryItemDefinition> CreateItemAsync(InventoryItemDefinition model, WriteOrigin origin, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entity = InventoryItemDefinitionMapper.ToEntity(model);
        ctx.InventoryItemDefinitions.Add(entity);
        await ctx.SaveChangesAsync(ct);
        return InventoryItemDefinitionMapper.ToDomainModel(entity);
    }

    /// <inheritdoc />
    public async Task<InventoryItemDefinition> UpdateItemAsync(Guid id, InventoryItemDefinition model, WriteOrigin origin, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entity = await ctx.InventoryItemDefinitions.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"InventoryItemDefinition {id} not found");
        InventoryItemDefinitionMapper.UpdateEntity(entity, model);
        await ctx.SaveChangesAsync(ct);
        return InventoryItemDefinitionMapper.ToDomainModel(entity);
    }

    /// <inheritdoc />
    public async Task DeleteItemAsync(Guid id, WriteOrigin origin, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entity = await ctx.InventoryItemDefinitions.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"InventoryItemDefinition {id} not found");

        var now = DateTime.UtcNow;
        entity.DeletedAt = now;

        // Soft-delete the item's batches too — the DB cascade only fires on a hard delete, and an
        // orphaned batch would otherwise still count toward stock on any per-batch query.
        var batches = await ctx.InventoryBatches.Where(b => b.ItemDefinitionId == id).ToListAsync(ct);
        foreach (var batch in batches)
            batch.DeletedAt = now;

        await ctx.SaveChangesAsync(ct);
    }

    // --- Batches ---

    /// <inheritdoc />
    public async Task<IEnumerable<InventoryBatch>> GetOpenBatchesAsync(Guid itemDefinitionId, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entities = await ctx.InventoryBatches
            .AsNoTracking()
            .Where(b => b.ItemDefinitionId == itemDefinitionId && b.Quantity > 0)
            .ToListAsync(ct);

        // FEFO: earliest expiry first, batches with no expiry date last.
        return entities
            .Select(InventoryBatchMapper.ToDomainModel)
            .OrderBy(b => b.ExpirationDate ?? DateOnly.MaxValue)
            .ThenBy(b => b.CreatedAt)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IEnumerable<InventoryBatch>> GetBatchesForItemAsync(Guid itemDefinitionId, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entities = await ctx.InventoryBatches
            .AsNoTracking()
            .Where(b => b.ItemDefinitionId == itemDefinitionId)
            .ToListAsync(ct);

        return entities
            .Select(InventoryBatchMapper.ToDomainModel)
            .OrderBy(b => b.ExpirationDate ?? DateOnly.MaxValue)
            .ThenBy(b => b.CreatedAt)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IEnumerable<string>> GetLocationsAsync(CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var locations = await ctx.InventoryBatches
            .AsNoTracking()
            .Where(b => b.Quantity > 0 && b.Location != null && b.Location != "")
            .Select(b => b.Location!)
            .Distinct()
            .ToListAsync(ct);

        // Case-insensitive ordering in memory: Postgres collation would otherwise decide it, and the
        // picker should read the same regardless of the database's locale.
        return locations.OrderBy(l => l, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <inheritdoc />
    public async Task<InventoryStockChange> RestockAsync(InventoryRestockRequest request, WriteOrigin origin, CancellationToken ct = default)
    {
        if (request.Amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(request), "Restock amount must be positive.");

        await using var ctx = await _contextFactory.CreateAsync(ct);
        var strategy = ctx.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await ctx.Database.BeginTransactionAsync(ct);

            int quantityAfter;
            Guid batchId;
            InventoryBatchEntity batchEntity;

            if (request.BatchId is { } existingBatchId)
            {
                // Atomic top-up of an existing batch — no read-modify-write.
                var affected = await ctx.InventoryBatches
                    .Where(b => b.Id == existingBatchId && b.ItemDefinitionId == request.ItemDefinitionId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(b => b.Quantity, b => b.Quantity + request.Amount)
                        .SetProperty(b => b.SysUpdatedAt, DateTime.UtcNow), ct);

                if (affected == 0)
                    throw new KeyNotFoundException($"InventoryBatch {existingBatchId} not found for item {request.ItemDefinitionId}");

                batchId = existingBatchId;
                batchEntity = await ctx.InventoryBatches.AsNoTracking().FirstAsync(b => b.Id == existingBatchId, ct);
                quantityAfter = batchEntity.Quantity;
            }
            else
            {
                // New batch: its quantity is the restock amount.
                var newBatch = request.NewBatch ?? new InventoryBatch();
                newBatch.ItemDefinitionId = request.ItemDefinitionId;
                newBatch.Quantity = request.Amount;
                batchEntity = InventoryBatchMapper.ToEntity(newBatch);
                ctx.InventoryBatches.Add(batchEntity);
                await ctx.SaveChangesAsync(ct);
                ctx.ChangeTracker.Clear();

                batchId = batchEntity.Id;
                quantityAfter = request.Amount;
            }

            var txEntity = new InventoryTransactionEntity
            {
                Id = Guid.CreateVersion7(),
                ItemDefinitionId = request.ItemDefinitionId,
                BatchId = batchId,
                Type = InventoryTransactionType.Restock.ToString(),
                Reason = InventoryTransactionReason.None.ToString(),
                ChangeAmount = request.Amount,
                QuantityAfter = quantityAfter,
                Note = request.Note,
                Actor = request.Actor,
                SysCreatedAt = DateTime.UtcNow,
                SysUpdatedAt = DateTime.UtcNow,
            };
            ctx.InventoryTransactions.Add(txEntity);
            await ctx.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);

            return new InventoryStockChange(
                InventoryBatchMapper.ToDomainModel(batchEntity),
                InventoryTransactionMapper.ToDomainModel(txEntity));
        });
    }

    /// <inheritdoc />
    public async Task<InventoryStockResult> ConsumeAsync(InventoryConsumeRequest request, WriteOrigin origin, CancellationToken ct = default)
    {
        if (request.Amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(request), "Consume amount must be positive.");

        await using var ctx = await _contextFactory.CreateAsync(ct);
        var strategy = ctx.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await ctx.Database.BeginTransactionAsync(ct);

            // Confirm the batch exists (and get its item id for the ledger) before attempting the
            // guarded decrement. A missing batch is NotFound; a present-but-insufficient batch is
            // InsufficientStock — the guarded UPDATE below distinguishes them.
            var target = await ctx.InventoryBatches
                .AsNoTracking()
                .Where(b => b.Id == request.BatchId)
                .Select(b => new { b.ItemDefinitionId })
                .FirstOrDefaultAsync(ct);

            if (target is null)
            {
                await tx.RollbackAsync(ct);
                return InventoryStockResult.NotFound();
            }

            // Atomic, guarded decrement: only affects a row if it still has enough stock. Two racing
            // consumes can't both succeed past zero — the WHERE clause is evaluated by the database
            // under the row lock, so the loser sees 0 affected rows.
            var affected = await ctx.InventoryBatches
                .Where(b => b.Id == request.BatchId && b.Quantity >= request.Amount)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Quantity, b => b.Quantity - request.Amount)
                    .SetProperty(b => b.SysUpdatedAt, DateTime.UtcNow), ct);

            if (affected == 0)
            {
                await tx.RollbackAsync(ct);
                return InventoryStockResult.InsufficientStock();
            }

            // Read the post-change quantity back within the same transaction (the guarded UPDATE
            // already prevented the lost-update race; this read is consistent under the tx).
            var batchEntity = await ctx.InventoryBatches.AsNoTracking().FirstAsync(b => b.Id == request.BatchId, ct);

            var txEntity = new InventoryTransactionEntity
            {
                Id = Guid.CreateVersion7(),
                ItemDefinitionId = target.ItemDefinitionId,
                BatchId = request.BatchId,
                Type = request.Type.ToString(),
                Reason = request.Reason.ToString(),
                ChangeAmount = -request.Amount,
                QuantityAfter = batchEntity.Quantity,
                Note = request.Note,
                Actor = request.Actor,
                SysCreatedAt = DateTime.UtcNow,
                SysUpdatedAt = DateTime.UtcNow,
            };
            ctx.InventoryTransactions.Add(txEntity);
            await ctx.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);

            return InventoryStockResult.Success(new InventoryStockChange(
                InventoryBatchMapper.ToDomainModel(batchEntity),
                InventoryTransactionMapper.ToDomainModel(txEntity)));
        });
    }

    // --- Ledger ---

    /// <inheritdoc />
    public async Task<IEnumerable<InventoryTransaction>> GetTransactionsAsync(InventoryTransactionType? type, int limit, int offset, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var query = ctx.InventoryTransactions.AsNoTracking();

        if (type is { } t)
        {
            var typeName = t.ToString();
            query = query.Where(e => e.Type == typeName);
        }

        var entities = await query
            .OrderByDescending(e => e.SysCreatedAt)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(ct);

        return entities.Select(InventoryTransactionMapper.ToDomainModel);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<InventoryTransaction>> GetTransactionsForItemAsync(Guid itemDefinitionId, int limit, int offset, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var entities = await ctx.InventoryTransactions
            .AsNoTracking()
            .Where(e => e.ItemDefinitionId == itemDefinitionId)
            .OrderByDescending(e => e.SysCreatedAt)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(ct);

        return entities.Select(InventoryTransactionMapper.ToDomainModel);
    }
}
