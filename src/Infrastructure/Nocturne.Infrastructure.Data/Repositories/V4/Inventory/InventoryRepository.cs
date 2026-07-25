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

    /// <summary>
    /// The grouping key for a location: trimmed, with null/blank collapsing to null (the "no stash"
    /// bucket). Every location read goes through this, so the picker, the Locations list and the
    /// detail route can never disagree about whether two spellings are the same stash.
    /// </summary>
    private static string? CanonicalKey(string? location) =>
        string.IsNullOrWhiteSpace(location) ? null : location.Trim();

    /// <summary>
    /// Groups rows carrying a location by their canonical key, newest-first within each group so the
    /// first row is the most recently used casing.
    /// </summary>
    private static IEnumerable<IGrouping<string, T>> GroupNamed<T>(
        IEnumerable<T> rows, Func<T, string?> location, Func<T, DateTime> created) =>
        rows.Where(r => CanonicalKey(location(r)) is not null)
            .OrderByDescending(created)
            .GroupBy(r => CanonicalKey(location(r))!, StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public async Task<IEnumerable<string>> GetLocationsAsync(CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var rows = await ctx.InventoryBatches
            .AsNoTracking()
            .Where(b => b.Quantity > 0 && b.Location != null && b.Location != "")
            .Select(b => new { b.Location, b.SysCreatedAt })
            .ToListAsync(ct);

        // Fold casing here rather than with a SQL DISTINCT, which is case-sensitive under Postgres'
        // default collation and so would offer "car" and "Car" as two suggestions — teaching the
        // user to fork a stash that every other query treats as one. The displayed spelling is the
        // most recently used one, so the list converges on the user's current habit without needing
        // a rename feature. Ordering is in memory for the same reason: the database's locale should
        // not decide how the picker reads.
        return GroupNamed(rows, r => r.Location, r => r.SysCreatedAt)
            .Select(g => g.First().Location!.Trim())
            .OrderBy(l => l, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Every open batch for the tenant, projected with the owning item's metadata. One round trip:
    /// the location queries all need the same set, and grouping it in memory is what lets casing be
    /// folded with .NET's comparer instead of the database's collation.
    /// </summary>
    private async Task<List<OpenBatchRow>> GetOpenBatchRowsAsync(NocturneDbContext ctx, CancellationToken ct)
    {
        return await ctx.InventoryBatches
            .AsNoTracking()
            .Where(b => b.Quantity > 0)
            .Select(b => new OpenBatchRow
            {
                Batch = b,
                ItemName = b.ItemDefinition!.Name,
                ItemLabel = b.ItemDefinition.Label,
                ItemCategory = b.ItemDefinition.Category,
                LowStockThreshold = b.ItemDefinition.LowStockThreshold,
            })
            .ToListAsync(ct);
    }

    /// <summary>An open batch joined to the bits of its item definition the location screens need.</summary>
    private sealed class OpenBatchRow
    {
        public required InventoryBatchEntity Batch { get; init; }
        public required string ItemName { get; init; }
        public string? ItemLabel { get; init; }
        public required string ItemCategory { get; init; }
        public int? LowStockThreshold { get; init; }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<InventoryLocationSummary>> GetLocationSummariesAsync(CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var rows = await GetOpenBatchRowsAsync(ctx, ct);

        // Low stock is judged on each item's global total, so it has to be computed before the rows
        // are split by location.
        var totalsByItem = rows
            .GroupBy(r => r.Batch.ItemDefinitionId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Batch.Quantity));

        var summaries = GroupNamed(rows, r => r.Batch.Location, r => r.Batch.SysCreatedAt)
            .Select(g => ToSummary(g.First().Batch.Location!.Trim(), [.. g], totalsByItem))
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // The bucket only means something next to a named stash. With none, every item is implicitly
        // loose and showing a "not in a stash" row would invent a distinction the user hasn't made.
        var loose = rows.Where(r => CanonicalKey(r.Batch.Location) is null).ToList();
        if (summaries.Count > 0 && loose.Count > 0)
            summaries.Add(ToSummary(null, loose, totalsByItem));

        return summaries;
    }

    private static InventoryLocationSummary ToSummary(
        string? name, List<OpenBatchRow> rows, Dictionary<Guid, int> totalsByItem) => new()
    {
        Name = name,
        IsUnassigned = name is null,
        Slug = name ?? InventoryLocationName.UnassignedSlug,
        ItemCount = rows.Select(r => r.Batch.ItemDefinitionId).Distinct().Count(),
        TotalUnits = rows.Sum(r => r.Batch.Quantity),
        NextExpiry = rows
            .Where(r => r.Batch.ExpirationDate is not null)
            .Select(r => r.Batch.ExpirationDate!.Value)
            .DefaultIfEmpty()
            .Min() is var min && min == default ? null : min,
        HasLowStock = rows.Any(r =>
            r.LowStockThreshold is { } threshold
            && totalsByItem.GetValueOrDefault(r.Batch.ItemDefinitionId) <= threshold),
    };

    /// <inheritdoc />
    public async Task<IReadOnlyList<InventoryLocationItem>> GetLocationContentsAsync(
        string? location, CancellationToken ct = default)
    {
        await using var ctx = await _contextFactory.CreateAsync(ct);
        var rows = await GetOpenBatchRowsAsync(ctx, ct);

        var wanted = CanonicalKey(location);
        var totalsByItem = rows
            .GroupBy(r => r.Batch.ItemDefinitionId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Batch.Quantity));

        var here = rows.Where(r =>
            string.Equals(CanonicalKey(r.Batch.Location), wanted, StringComparison.OrdinalIgnoreCase));

        return here
            .GroupBy(r => r.Batch.ItemDefinitionId)
            .Select(g =>
            {
                var first = g.First();
                var batches = g
                    .Select(r => InventoryBatchMapper.ToDomainModel(r.Batch))
                    // FEFO, matching GetOpenBatchesAsync: earliest expiry first, no-expiry last.
                    .OrderBy(b => b.ExpirationDate ?? DateOnly.MaxValue)
                    .ThenBy(b => b.CreatedAt)
                    .ToList();

                return new InventoryLocationItem
                {
                    Id = g.Key,
                    Category = Enum.TryParse<InventoryCategory>(first.ItemCategory, out var c)
                        ? c
                        : InventoryCategory.Misc,
                    Name = first.ItemName,
                    Label = first.ItemLabel,
                    InStockHere = g.Sum(r => r.Batch.Quantity),
                    InStockTotal = totalsByItem.GetValueOrDefault(g.Key),
                    LowStockThreshold = first.LowStockThreshold,
                    IsLow = first.LowStockThreshold is { } threshold
                        && totalsByItem.GetValueOrDefault(g.Key) <= threshold,
                    NextExpiry = batches.FirstOrDefault(b => b.ExpirationDate is not null)?.ExpirationDate,
                    BatchesHere = batches,
                };
            })
            .OrderBy(i => i.Category)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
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
