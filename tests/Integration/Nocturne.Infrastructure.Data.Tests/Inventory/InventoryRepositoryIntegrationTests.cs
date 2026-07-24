using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Nocturne.Core.Contracts.V4;
using Nocturne.Core.Contracts.V4.Repositories.Inventory;
using Nocturne.Core.Models.V4.Inventory;
using Xunit;

namespace Nocturne.Infrastructure.Data.Tests.Inventory;

/// <summary>
/// Postgres-backed tests for the inventory repository's stock-mutation logic: the atomic guarded
/// decrement (including a real concurrent race), reject-below-zero, ledger writes, and per-tenant
/// RLS isolation. These exercise behavior the EF InMemory provider cannot (<c>ExecuteUpdateAsync</c>,
/// the non-negative CHECK constraint, true row locking, RLS).
/// </summary>
[Trait("Category", "Integration")]
[Collection("Inventory integration")]
public class InventoryRepositoryIntegrationTests
{
    private readonly InventoryIntegrationFixture _fx;

    public InventoryRepositoryIntegrationTests(InventoryIntegrationFixture fx)
    {
        _fx = fx;
    }

    private static async Task<(InventoryItemDefinition item, InventoryBatch batch)> SeedItemWithBatchAsync(
        IInventoryRepository repo, int quantity)
    {
        var item = await repo.CreateItemAsync(new InventoryItemDefinition
        {
            Category = InventoryCategory.StripsAndSensors,
            Name = "FreeStyle Libre 2 sensors",
            LowStockThreshold = 2,
        }, WriteOrigin.Live);

        var change = await repo.RestockAsync(new InventoryRestockRequest
        {
            ItemDefinitionId = item.Id,
            Amount = quantity,
            NewBatch = new InventoryBatch { Location = "drawer" },
        }, WriteOrigin.Live);

        return (item, change.Batch);
    }

    [Fact]
    public async Task Restock_ThenConsume_UpdatesQuantityAndWritesLedger()
    {
        var tenant = Guid.NewGuid();
        using var scope = await _fx.BeginTenantScopeAsync(tenant);
        var repo = InventoryIntegrationFixture.RepoFrom(scope);

        var (item, batch) = await SeedItemWithBatchAsync(repo, 5);

        var result = await repo.ConsumeAsync(new InventoryConsumeRequest
        {
            BatchId = batch.Id,
            Amount = 2,
            Type = InventoryTransactionType.ManualUse,
        }, WriteOrigin.Live);

        result.Status.Should().Be(InventoryStockResultStatus.Success);
        result.Change!.Batch.Quantity.Should().Be(3);
        result.Change.Transaction.QuantityAfter.Should().Be(3);
        result.Change.Transaction.ChangeAmount.Should().Be(-2);

        var ledger = (await repo.GetTransactionsForItemAsync(item.Id, 100, 0)).ToList();
        ledger.Should().HaveCount(2, "one restock + one use");
        ledger.Select(t => t.Type).Should().Contain(new[]
        {
            InventoryTransactionType.Restock, InventoryTransactionType.ManualUse,
        });
    }

    [Fact]
    public async Task Consume_MoreThanAvailable_RejectsWithoutChangingStock()
    {
        var tenant = Guid.NewGuid();
        using var scope = await _fx.BeginTenantScopeAsync(tenant);
        var repo = InventoryIntegrationFixture.RepoFrom(scope);

        var (item, batch) = await SeedItemWithBatchAsync(repo, 1);

        var result = await repo.ConsumeAsync(new InventoryConsumeRequest
        {
            BatchId = batch.Id,
            Amount = 5,
        }, WriteOrigin.Live);

        result.Status.Should().Be(InventoryStockResultStatus.InsufficientStock);

        var open = (await repo.GetOpenBatchesAsync(item.Id)).ToList();
        open.Should().ContainSingle().Which.Quantity.Should().Be(1, "a rejected consume must not touch stock");

        var ledger = (await repo.GetTransactionsForItemAsync(item.Id, 100, 0)).ToList();
        ledger.Should().ContainSingle("only the restock is recorded — no ledger row for a rejected consume");
    }

    [Fact]
    public async Task ConcurrentConsumes_NeverOversell_ExactlyStockManySucceed()
    {
        var tenant = Guid.NewGuid();
        using var scope = await _fx.BeginTenantScopeAsync(tenant);
        var repo = InventoryIntegrationFixture.RepoFrom(scope);

        // 10 units, 20 racing consumers each taking 1 — at most 10 can win, and stock must land at 0.
        var (item, batch) = await SeedItemWithBatchAsync(repo, 10);

        var tasks = Enumerable.Range(0, 20).Select(_ => Task.Run(async () =>
        {
            // Each task uses its own scope/repository (its own pooled DbContext), like concurrent requests.
            using var taskScope = _fx.CreateScope();
            var taskRepo = InventoryIntegrationFixture.RepoFrom(taskScope);
            var res = await taskRepo.ConsumeAsync(new InventoryConsumeRequest
            {
                BatchId = batch.Id,
                Amount = 1,
                Type = InventoryTransactionType.ManualUse,
            }, WriteOrigin.Live);
            return res.Status == InventoryStockResultStatus.Success;
        })).ToList();

        var results = await Task.WhenAll(tasks);

        results.Count(ok => ok).Should().Be(10, "exactly the available stock may be consumed, no more");

        _fx.PinTenant(tenant);
        using var verifyScope = _fx.CreateScope();
        var verifyRepo = InventoryIntegrationFixture.RepoFrom(verifyScope);
        var batches = (await verifyRepo.GetBatchesForItemAsync(item.Id)).ToList();
        batches.Should().ContainSingle().Which.Quantity.Should().Be(0, "concurrent decrements must not oversell below zero");

        var useLedger = (await verifyRepo.GetTransactionsForItemAsync(item.Id, 100, 0))
            .Count(t => t.Type == InventoryTransactionType.ManualUse);
        useLedger.Should().Be(10, "exactly one ledger row per successful consume");
    }

    [Fact]
    public async Task Inventory_IsIsolatedPerTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        using (var scopeA = await _fx.BeginTenantScopeAsync(tenantA))
        {
            var repoA = InventoryIntegrationFixture.RepoFrom(scopeA);
            await SeedItemWithBatchAsync(repoA, 4);
        }

        using (var scopeB = await _fx.BeginTenantScopeAsync(tenantB))
        {
            var repoB = InventoryIntegrationFixture.RepoFrom(scopeB);
            var itemsVisibleToB = (await repoB.GetAllItemsAsync()).ToList();
            itemsVisibleToB.Should().BeEmpty("tenant B must not see tenant A's inventory (RLS)");
        }

        // And tenant A still sees its own.
        _fx.PinTenant(tenantA);
        using var verifyA = _fx.CreateScope();
        var repoAVerify = InventoryIntegrationFixture.RepoFrom(verifyA);
        (await repoAVerify.GetAllItemsAsync()).Should().ContainSingle();
    }
}
