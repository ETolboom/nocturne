using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenApi.Remote.Attributes;
using Nocturne.Core.Contracts.V4;
using Nocturne.Core.Contracts.V4.Repositories.Inventory;
using Nocturne.Core.Models.V4.Inventory;

namespace Nocturne.API.Controllers.V4.Inventory;

/// <summary>
/// Manages the tenant's supply inventory: item definitions, batches (lots/locations), stock changes,
/// and the transaction ledger. All stock mutations go through the repository's concurrency-safe
/// consume/restock methods. Aggregated Overview and History payloads are computed server-side.
/// </summary>
[ApiController]
[Tags("Inventory")]
[Route("api/v4/inventory")]
[Authorize]
[Produces("application/json")]
public class InventoryController : ControllerBase
{
    private readonly IInventoryRepository _repo;

    /// <summary>Initializes a new instance of the <see cref="InventoryController"/> class.</summary>
    public InventoryController(IInventoryRepository repo)
    {
        _repo = repo;
    }

    #region Overview

    /// <summary>
    /// Overview payload: every stocked item with summed stock, low-stock state, next expiry, and its
    /// open batches. The frontend groups by category and renders cards; it computes nothing itself.
    /// </summary>
    /// <param name="location">
    /// Optional storage location filter (exact, case-insensitive). When supplied, only items holding
    /// stock at that location are returned, and each card's batches, stock count and next expiry cover
    /// that location alone — the "what's in my travel bag?" view.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet("overview")]
    [RemoteQuery]
    [ProducesResponseType(typeof(InventoryOverview), StatusCodes.Status200OK)]
    public async Task<ActionResult<InventoryOverview>> GetOverview(
        [FromQuery] string? location = null,
        CancellationToken cancellationToken = default)
    {
        var filter = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        var items = (await _repo.GetAllItemsAsync(cancellationToken)).ToList();

        var cards = new List<InventoryOverviewItem>(items.Count);
        foreach (var item in items)
        {
            var allOpenBatches = (await _repo.GetOpenBatchesAsync(item.Id, cancellationToken)).ToList();
            var inStockTotal = allOpenBatches.Sum(b => b.Quantity);

            // The threshold is a property of the item, so low stock is always judged on the total —
            // only the visible batches and their count narrow to the filtered location.
            var openBatches = filter is null
                ? allOpenBatches
                : allOpenBatches.Where(b => string.Equals(b.Location, filter, StringComparison.OrdinalIgnoreCase)).ToList();

            if (filter is not null && openBatches.Count == 0)
                continue;

            var inStock = filter is null ? inStockTotal : openBatches.Sum(b => b.Quantity);
            var nextExpiry = openBatches
                .Where(b => b.ExpirationDate is not null)
                .Select(b => b.ExpirationDate!.Value)
                .DefaultIfEmpty()
                .Min();

            // Counted across every stash, not just the filtered one, and folded case-insensitively to
            // match the Locations page. Batches with no location share a single bucket, so an item
            // split between "car" and nowhere still reads as two places and forces an explicit pick.
            var locationCount = allOpenBatches
                .Select(b => string.IsNullOrWhiteSpace(b.Location) ? null : b.Location.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            cards.Add(new InventoryOverviewItem
            {
                Id = item.Id,
                Category = item.Category,
                Name = item.Name,
                Label = item.Label,
                InStock = inStock,
                InStockTotal = inStockTotal,
                LowStockThreshold = item.LowStockThreshold,
                IsLow = item.LowStockThreshold is { } threshold && inStockTotal <= threshold,
                NextExpiry = nextExpiry == default ? null : nextExpiry,
                LocationCount = locationCount,
                ProjectedRunOut = null, // Run-out projection wired as a fast follow (see plan).
                LinkedTrackerDefinitionId = item.LinkedTrackerDefinitionId,
                LinkedPatientInsulinId = item.LinkedPatientInsulinId,
                OpenBatches = openBatches,
            });
        }

        return Ok(new InventoryOverview(cards));
    }

    /// <summary>
    /// The distinct storage locations currently holding stock. Locations are free text, so the Add /
    /// Restock dialogs offer these as suggestions rather than letting the user retype and fork "car"
    /// into "Car".
    /// </summary>
    [HttpGet("locations")]
    [RemoteQuery]
    [ProducesResponseType(typeof(IEnumerable<string>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<string>>> GetLocations(CancellationToken cancellationToken = default)
    {
        var locations = await _repo.GetLocationsAsync(cancellationToken);
        return Ok(locations);
    }

    /// <summary>
    /// The Locations list: one row per stash holding stock, with what it holds. Ends with a bucket for
    /// stock that isn't in any stash — but only when at least one stash exists, since with none there
    /// is no distinction to draw.
    /// </summary>
    [HttpGet("locations/summary")]
    [RemoteQuery]
    [ProducesResponseType(typeof(IReadOnlyList<InventoryLocationSummary>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InventoryLocationSummary>>> GetLocationSummaries(
        CancellationToken cancellationToken = default)
    {
        var summaries = await _repo.GetLocationSummariesAsync(cancellationToken);
        return Ok(summaries);
    }

    /// <summary>
    /// One stash's contents: the items held there, each with its count here against its global total,
    /// and the batches behind them in FEFO order.
    /// </summary>
    /// <param name="slug">
    /// The stash name (matched case-insensitively), or
    /// <see cref="InventoryLocationName.UnassignedSlug"/> for stock with no location set. No valid
    /// location name can equal that reserved segment.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet("locations/{slug}")]
    [RemoteQuery]
    [ProducesResponseType(typeof(InventoryLocationDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InventoryLocationDetail>> GetLocationDetail(
        string slug,
        CancellationToken cancellationToken = default)
    {
        var isUnassigned = string.Equals(slug, InventoryLocationName.UnassignedSlug, StringComparison.Ordinal);
        var filter = isUnassigned ? null : slug.Trim();

        var items = await _repo.GetLocationContentsAsync(filter, cancellationToken);

        // A named stash exists only while something is in it, so an emptied one is genuinely gone and
        // a stale bookmark should say so. The unassigned bucket is different: "everything is in a
        // stash" is a good state to land on, not a missing page.
        if (items.Count == 0 && !isUnassigned)
            return NotFound();

        return Ok(new InventoryLocationDetail
        {
            // Echo the canonical casing the repository resolved, not whatever the URL happened to say.
            Name = isUnassigned ? null : items.SelectMany(i => i.BatchesHere)
                .Select(b => b.Location)
                .FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim() ?? filter,
            IsUnassigned = isUnassigned,
            TotalUnits = items.Sum(i => i.InStockHere),
            Items = items,
        });
    }

    #endregion

    #region History

    /// <summary>
    /// History payload: upcoming expirations (open batches with a date, soonest first) and the
    /// filterable transaction ledger.
    /// </summary>
    [HttpGet("history")]
    [RemoteQuery]
    [ProducesResponseType(typeof(InventoryHistory), StatusCodes.Status200OK)]
    public async Task<ActionResult<InventoryHistory>> GetHistory(
        [FromQuery] InventoryTransactionType? type = null,
        [FromQuery] int limit = 100,
        [FromQuery] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        offset = Math.Max(0, offset);

        var items = (await _repo.GetAllItemsAsync(cancellationToken)).ToList();
        var nameById = items.ToDictionary(i => i.Id, i => i.Name);

        var expirations = new List<InventoryExpiringBatch>();
        foreach (var item in items)
        {
            var openBatches = await _repo.GetOpenBatchesAsync(item.Id, cancellationToken);
            foreach (var b in openBatches.Where(b => b.ExpirationDate is not null))
            {
                expirations.Add(new InventoryExpiringBatch
                {
                    BatchId = b.Id,
                    ItemDefinitionId = item.Id,
                    ItemName = item.Name,
                    Remaining = b.Quantity,
                    ExpirationDate = b.ExpirationDate!.Value,
                    BatchLotNumber = b.BatchLotNumber,
                    Location = b.Location,
                });
            }
        }

        var ledger = (await _repo.GetTransactionsAsync(type, limit, offset, cancellationToken))
            .Select(t => new InventoryLedgerEntry
            {
                Transaction = t,
                ItemName = nameById.TryGetValue(t.ItemDefinitionId, out var name) ? name : "(deleted item)",
            })
            .ToList();

        return Ok(new InventoryHistory
        {
            UpcomingExpirations = expirations.OrderBy(e => e.ExpirationDate).ToList(),
            Ledger = ledger,
        });
    }

    #endregion

    #region Items

    /// <summary>Lists the tenant's inventory item definitions.</summary>
    [HttpGet("items")]
    [RemoteQuery]
    [ProducesResponseType(typeof(IEnumerable<InventoryItemDefinition>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<InventoryItemDefinition>>> GetItems(CancellationToken cancellationToken = default)
    {
        var items = await _repo.GetAllItemsAsync(cancellationToken);
        return Ok(items);
    }

    /// <summary>
    /// Returns the starter catalog of common supplies for the Add Item picker. Static, read-only demo
    /// data (not per-tenant); picking an entry pre-fills the manual Add Item dialog on the frontend.
    /// </summary>
    [HttpGet("catalog")]
    [RemoteQuery]
    [ProducesResponseType(typeof(IEnumerable<InventoryCatalogEntry>), StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<InventoryCatalogEntry>> GetCatalog()
    {
        return Ok(InventoryCatalog.Entries);
    }

    /// <summary>
    /// Creates an item definition and, when <see cref="CreateInventoryItemRequest.InitialBatch"/> is
    /// supplied, its first batch in the same call (the Add Item dialog's final step).
    /// </summary>
    [HttpPost("items")]
    [RemoteCommand(Invalidates = ["GetOverview", "GetItems", "GetHistory", "GetLocations", "GetLocationSummaries"])]
    [ProducesResponseType(typeof(InventoryItemDefinition), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InventoryItemDefinition>> CreateItem(
        [FromBody] CreateInventoryItemRequest request,
        CancellationToken cancellationToken = default)
    {
        // An initial batch of zero is a batch that stocks nothing — reject it rather than silently
        // dropping it, so the caller learns the item was created without the stock it asked for.
        if (request.InitialBatch is { Quantity: <= 0 })
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid starting quantity",
                Detail = "The starting quantity must be at least 1.",
                Status = StatusCodes.Status400BadRequest,
            });

        // Checked before the item is created: the two writes aren't in one transaction, so a location
        // rejected at the restock step would otherwise leave an item behind with none of its stock.
        if (!InventoryLocationName.IsValid(request.InitialBatch?.Location))
            return BadRequest(InvalidLocation());

        var created = await _repo.CreateItemAsync(request.Item, WriteOrigin.Live, cancellationToken);

        if (request.InitialBatch is { } batch)
        {
            await _repo.RestockAsync(new InventoryRestockRequest
            {
                ItemDefinitionId = created.Id,
                Amount = batch.Quantity,
                NewBatch = batch,
                Actor = User.Identity?.Name,
            }, WriteOrigin.Live, cancellationToken);
        }

        return CreatedAtAction(nameof(GetItems), created);
    }

    /// <summary>Updates an item definition's metadata (name, label, threshold, links).</summary>
    [HttpPut("items/{id:guid}")]
    [RemoteCommand(Invalidates = ["GetOverview", "GetItems"])]
    [ProducesResponseType(typeof(InventoryItemDefinition), StatusCodes.Status200OK)]
    public async Task<ActionResult<InventoryItemDefinition>> UpdateItem(
        Guid id,
        [FromBody] InventoryItemDefinition model,
        CancellationToken cancellationToken = default)
    {
        var updated = await _repo.UpdateItemAsync(id, model, WriteOrigin.Live, cancellationToken);
        return Ok(updated);
    }

    /// <summary>Soft-deletes an item definition and its batches.</summary>
    [HttpDelete("items/{id:guid}")]
    [RemoteCommand(Invalidates = ["GetOverview", "GetItems", "GetHistory", "GetLocations", "GetLocationSummaries"])]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> DeleteItem(Guid id, CancellationToken cancellationToken = default)
    {
        await _repo.DeleteItemAsync(id, WriteOrigin.Live, cancellationToken);
        return NoContent();
    }

    #endregion

    #region Stock actions

    /// <summary>
    /// Adds stock — either a new batch or a top-up of an existing one. Writes a Restock ledger row.
    /// </summary>
    [HttpPost("restock")]
    [RemoteCommand(Invalidates = ["GetOverview", "GetHistory", "GetLocations", "GetLocationSummaries"])]
    [ProducesResponseType(typeof(InventoryStockChange), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InventoryStockChange>> Restock(
        [FromBody] InventoryRestockRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!InventoryLocationName.IsValid(request.NewBatch?.Location))
            return BadRequest(InvalidLocation());

        request.Actor ??= User.Identity?.Name;
        try
        {
            var change = await _repo.RestockAsync(request, WriteOrigin.Live, cancellationToken);
            return Ok(change);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>
    /// Removes stock from a specific batch — a manual "use", auto-use, or waste/adjustment. Rejects
    /// (409) if the batch lacks the requested quantity; stock never goes negative.
    /// </summary>
    [HttpPost("consume")]
    [RemoteCommand(Invalidates = ["GetOverview", "GetHistory", "GetLocations", "GetLocationSummaries"])]
    [ProducesResponseType(typeof(InventoryStockChange), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InventoryStockChange>> Consume(
        [FromBody] InventoryConsumeRequest request,
        CancellationToken cancellationToken = default)
    {
        request.Actor ??= User.Identity?.Name;
        var result = await _repo.ConsumeAsync(request, WriteOrigin.Live, cancellationToken);

        return result.Status switch
        {
            InventoryStockResultStatus.Success => Ok(result.Change),
            InventoryStockResultStatus.NotFound => NotFound(),
            InventoryStockResultStatus.InsufficientStock => Conflict(new ProblemDetails
            {
                Title = "Insufficient stock",
                Detail = "The selected batch does not have enough stock for this operation.",
                Status = StatusCodes.Status409Conflict,
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    #endregion

    /// <summary>
    /// The 400 body for a storage location that isn't safe to use as a URL segment. Shared by the two
    /// endpoints that write a location so both reject the same names with the same explanation.
    /// </summary>
    private static ProblemDetails InvalidLocation() => new()
    {
        Title = "Invalid location name",
        Detail = InventoryLocationName.ValidationMessage,
        Status = StatusCodes.Status400BadRequest,
    };
}

/// <summary>
/// Body for creating an inventory item. The Add Item dialog only ever adds the tenant's own stock, so
/// the optional <see cref="InitialBatch"/> carries the first count/lot/expiry/location alongside the
/// item metadata.
/// </summary>
public sealed class CreateInventoryItemRequest
{
    /// <summary>The item definition to create.</summary>
    public required InventoryItemDefinition Item { get; set; }

    /// <summary>Optional first batch to stock immediately (its Quantity becomes the initial count).</summary>
    public InventoryBatch? InitialBatch { get; set; }
}
