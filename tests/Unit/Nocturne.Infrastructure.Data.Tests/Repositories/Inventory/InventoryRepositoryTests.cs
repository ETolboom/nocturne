using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nocturne.Core.Contracts.V4;
using Nocturne.Core.Models.V4.Inventory;
using Nocturne.Infrastructure.Data.Repositories.V4.Inventory;
using Nocturne.Tests.Shared.Infrastructure;
using Xunit;

namespace Nocturne.Infrastructure.Data.Tests.Repositories.Inventory;

/// <summary>
/// Unit tests for the parts of <see cref="InventoryRepository"/> the EF InMemory provider supports:
/// item CRUD, soft-delete cascade, and FEFO batch ordering.
/// </summary>
/// <remarks>
/// The stock-mutation methods (<c>RestockAsync</c>/<c>ConsumeAsync</c>) use <c>ExecuteUpdateAsync</c>
/// for a genuinely-atomic, lost-update-safe quantity change. The InMemory provider does not support
/// <c>ExecuteUpdateAsync</c> at all, and — more importantly — has no real atomicity to assert against,
/// so those paths (guarded decrement, reject-below-zero, ledger write, concurrency) are covered by the
/// Postgres-backed <c>InventoryRepositoryIntegrationTests</c> instead.
/// </remarks>
[Trait("Category", "Unit")]
[Trait("Category", "Repository")]
public class InventoryRepositoryTests : IDisposable
{
    private readonly NocturneDbContext _context;
    private readonly InventoryRepository _repository;

    public InventoryRepositoryTests()
    {
        _context = TestDbContextFactory.CreateInMemoryContext();
        _context.TenantId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var factory = new TestTenantDbContextFactory(_context);
        _repository = new InventoryRepository(factory, NullLogger<InventoryRepository>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<InventoryItemDefinition> CreateItemAsync(
        string name = "FreeStyle Libre 2 sensors",
        InventoryCategory category = InventoryCategory.StripsAndSensors,
        int? threshold = 2)
    {
        return await _repository.CreateItemAsync(new InventoryItemDefinition
        {
            Category = category,
            Name = name,
            LowStockThreshold = threshold,
        }, WriteOrigin.Live);
    }

    // Seeds a batch directly on the context so FEFO/soft-delete tests don't depend on the
    // ExecuteUpdate-based restock path (unsupported by InMemory).
    private async Task SeedBatchAsync(Guid itemId, int quantity, DateOnly? expiry = null, string? location = null)
    {
        _context.InventoryBatches.Add(new Infrastructure.Data.Entities.V4.Inventory.InventoryBatchEntity
        {
            Id = Guid.CreateVersion7(),
            TenantId = _context.TenantId,
            ItemDefinitionId = itemId,
            Quantity = quantity,
            ExpirationDate = expiry,
            Location = location,
        });
        await _context.SaveChangesAsync();
    }

    [Fact]
    public async Task CreateItem_ThenGet_RoundTrips()
    {
        var created = await CreateItemAsync();

        var fetched = await _repository.GetItemAsync(created.Id);

        fetched.Should().NotBeNull();
        fetched!.Name.Should().Be("FreeStyle Libre 2 sensors");
        fetched.Category.Should().Be(InventoryCategory.StripsAndSensors);
        fetched.LowStockThreshold.Should().Be(2);
    }

    [Fact]
    public async Task GetAllItems_ReturnsCreatedItems()
    {
        await CreateItemAsync("Sensors", InventoryCategory.StripsAndSensors);
        await CreateItemAsync("Fiasp", InventoryCategory.Insulin);

        var all = (await _repository.GetAllItemsAsync()).ToList();

        all.Should().HaveCount(2);
        all.Select(i => i.Name).Should().Contain(new[] { "Sensors", "Fiasp" });
    }

    [Fact]
    public async Task GetOpenBatches_OrdersFefo_EarliestExpiryFirst_NullsLast()
    {
        var item = await CreateItemAsync();
        await SeedBatchAsync(item.Id, 1, new DateOnly(2027, 1, 1), "late");
        await SeedBatchAsync(item.Id, 1, null, "no-expiry");
        await SeedBatchAsync(item.Id, 1, new DateOnly(2026, 6, 1), "early");

        var batches = (await _repository.GetOpenBatchesAsync(item.Id)).ToList();

        batches.Select(b => b.Location).Should().ContainInOrder("early", "late", "no-expiry");
    }

    [Fact]
    public async Task GetOpenBatches_ExcludesZeroQuantityBatches()
    {
        var item = await CreateItemAsync();
        await SeedBatchAsync(item.Id, 0, location: "empty");
        await SeedBatchAsync(item.Id, 3, location: "full");

        var batches = (await _repository.GetOpenBatchesAsync(item.Id)).ToList();

        batches.Should().ContainSingle().Which.Location.Should().Be("full");
    }

    [Fact]
    public async Task DeleteItem_SoftDeletesItemAndBatches()
    {
        var item = await CreateItemAsync();
        await SeedBatchAsync(item.Id, 4);

        await _repository.DeleteItemAsync(item.Id, WriteOrigin.Live);

        (await _repository.GetItemAsync(item.Id)).Should().BeNull();
        (await _repository.GetOpenBatchesAsync(item.Id)).Should().BeEmpty(
            "batches must be hidden once the item is deleted");
    }
}
