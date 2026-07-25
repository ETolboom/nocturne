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
    private async Task SeedBatchAsync(
        Guid itemId,
        int quantity,
        DateOnly? expiry = null,
        string? location = null,
        DateTime? createdAt = null)
    {
        _context.InventoryBatches.Add(new Infrastructure.Data.Entities.V4.Inventory.InventoryBatchEntity
        {
            Id = Guid.CreateVersion7(),
            TenantId = _context.TenantId,
            ItemDefinitionId = itemId,
            Quantity = quantity,
            ExpirationDate = expiry,
            Location = location,
            // Location casing resolves to the most recently created batch's spelling, so tests that
            // care about which spelling wins need to control this.
            SysCreatedAt = createdAt ?? DateTime.UtcNow,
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

    // --- Locations ---

    [Fact]
    public async Task GetLocations_FoldsCasing_ReturnsOneEntryPerStash()
    {
        var item = await CreateItemAsync();
        await SeedBatchAsync(item.Id, 2, location: "car");
        await SeedBatchAsync(item.Id, 3, location: "Car");

        var locations = (await _repository.GetLocationsAsync()).ToList();

        locations.Should().ContainSingle(
            "offering both spellings would teach the user to fork a stash every other query treats as one");
    }

    [Fact]
    public async Task GetLocations_UsesMostRecentCasing()
    {
        var item = await CreateItemAsync();
        var t0 = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        await SeedBatchAsync(item.Id, 2, location: "car", createdAt: t0);
        await SeedBatchAsync(item.Id, 3, location: "Car", createdAt: t0.AddDays(1));

        var locations = (await _repository.GetLocationsAsync()).ToList();

        locations.Should().ContainSingle().Which.Should().Be("Car");
    }

    [Fact]
    public async Task GetLocationSummaries_GroupsCaseInsensitively_WithCountsAndUnits()
    {
        var sensors = await CreateItemAsync("Sensors", threshold: null);
        var sets = await CreateItemAsync("Infusion sets", InventoryCategory.PumpSupplies, threshold: null);
        await SeedBatchAsync(sensors.Id, 2, new DateOnly(2027, 9, 30), "car");
        await SeedBatchAsync(sensors.Id, 3, new DateOnly(2027, 3, 1), "Car");
        await SeedBatchAsync(sets.Id, 4, location: "drawer");

        var summaries = await _repository.GetLocationSummariesAsync();

        summaries.Should().HaveCount(2);
        var car = summaries.Single(s => s.Name == "Car");
        car.ItemCount.Should().Be(1);
        car.TotalUnits.Should().Be(5);
        car.NextExpiry.Should().Be(new DateOnly(2027, 3, 1));
        car.IsUnassigned.Should().BeFalse();
        car.Slug.Should().Be("Car");
    }

    [Fact]
    public async Task GetLocationSummaries_OmitsTheBucket_WhenNoNamedStashExists()
    {
        var item = await CreateItemAsync();
        await SeedBatchAsync(item.Id, 5);
        await SeedBatchAsync(item.Id, 2, location: "   ");

        var summaries = await _repository.GetLocationSummariesAsync();

        summaries.Should().BeEmpty(
            "with no named stash there is nothing to contrast loose stock against, so the concept "
            + "should stay out of the UI entirely");
    }

    [Fact]
    public async Task GetLocationSummaries_IncludesTheBucketLast_WhenANamedStashExists()
    {
        var item = await CreateItemAsync(threshold: null);
        await SeedBatchAsync(item.Id, 6, location: "drawer");
        await SeedBatchAsync(item.Id, 5);
        await SeedBatchAsync(item.Id, 2, location: "   ");

        var summaries = await _repository.GetLocationSummariesAsync();

        summaries.Should().HaveCount(2);
        var bucket = summaries.Last();
        bucket.IsUnassigned.Should().BeTrue();
        bucket.Name.Should().BeNull();
        bucket.Slug.Should().Be(InventoryLocationName.UnassignedSlug);
        bucket.TotalUnits.Should().Be(7, "a whitespace-only location is loose stock, not a stash");
    }

    [Fact]
    public async Task GetLocationSummaries_ExcludesEmptiedLocations()
    {
        var item = await CreateItemAsync();
        await SeedBatchAsync(item.Id, 0, location: "old bag");
        await SeedBatchAsync(item.Id, 3, location: "drawer");

        var summaries = await _repository.GetLocationSummariesAsync();

        summaries.Select(s => s.Name).Should().ContainSingle().Which.Should().Be("drawer");
    }

    [Fact]
    public async Task GetLocationSummaries_LowStock_ReflectsTheGlobalTotal()
    {
        var item = await CreateItemAsync(threshold: 5);
        await SeedBatchAsync(item.Id, 2, location: "car");
        await SeedBatchAsync(item.Id, 10, location: "drawer");

        var summaries = await _repository.GetLocationSummariesAsync();

        summaries.Single(s => s.Name == "car").HasLowStock.Should().BeFalse(
            "12 units in total is well over the threshold — a near-empty travel bag doesn't mean "
            + "you're short of stock");
    }

    [Fact]
    public async Task GetLocationContents_ReturnsHereAndGlobalTotals()
    {
        var item = await CreateItemAsync(threshold: null);
        await SeedBatchAsync(item.Id, 3, location: "car");
        await SeedBatchAsync(item.Id, 9, location: "drawer");

        var contents = await _repository.GetLocationContentsAsync("car");

        var only = contents.Should().ContainSingle().Subject;
        only.InStockHere.Should().Be(3);
        only.InStockTotal.Should().Be(12);
    }

    [Fact]
    public async Task GetLocationContents_IsCaseInsensitive_AndEchoesStoredCasing()
    {
        var item = await CreateItemAsync(threshold: null);
        await SeedBatchAsync(item.Id, 3, location: "Car");

        var contents = await _repository.GetLocationContentsAsync("car");

        contents.Should().ContainSingle()
            .Which.BatchesHere.Should().ContainSingle()
            .Which.Location.Should().Be("Car");
    }

    [Fact]
    public async Task GetLocationContents_Null_ReturnsLooseStockOnly()
    {
        var item = await CreateItemAsync(threshold: null);
        await SeedBatchAsync(item.Id, 4);
        await SeedBatchAsync(item.Id, 7, location: "drawer");

        var contents = await _repository.GetLocationContentsAsync(null);

        contents.Should().ContainSingle().Which.InStockHere.Should().Be(4);
    }

    [Fact]
    public async Task GetLocationContents_BatchesHere_AreFefoOrdered_AndScopedToTheLocation()
    {
        var item = await CreateItemAsync(threshold: null);
        // The globally-soonest expiry sits in a different stash: if it ever leaks into this list the
        // Use dialog would preselect stock from a bag the user isn't holding.
        await SeedBatchAsync(item.Id, 1, new DateOnly(2026, 1, 1), "drawer");
        await SeedBatchAsync(item.Id, 2, new DateOnly(2028, 5, 1), "car");
        await SeedBatchAsync(item.Id, 3, new DateOnly(2027, 2, 1), "car");
        await SeedBatchAsync(item.Id, 4, location: "car");

        var contents = await _repository.GetLocationContentsAsync("car");

        var batches = contents.Should().ContainSingle().Subject.BatchesHere;
        batches.Should().HaveCount(3);
        batches.Select(b => b.ExpirationDate).Should().ContainInOrder(
            new DateOnly(2027, 2, 1), new DateOnly(2028, 5, 1), null);
    }
}
