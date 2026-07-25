namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// One row of the Locations list: a stash and what it currently holds. A location is not an entity —
/// it is a grouping over <see cref="InventoryBatch.Location"/>, so every field here is computed on
/// read and nothing about a stash is stored anywhere.
/// </summary>
public sealed record InventoryLocationSummary
{
    /// <summary>
    /// Display name in its canonical casing, or null for the bucket holding stock with no location
    /// set.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// True for the synthetic bucket of stock that isn't in any named stash. Never null, so callers
    /// branch on this rather than on <see cref="Name"/> being null.
    /// </summary>
    public required bool IsUnassigned { get; init; }

    /// <summary>
    /// URL segment for this stash's page. Equals <see cref="Name"/> for a real location and
    /// <see cref="InventoryLocationName.UnassignedSlug"/> for the bucket — which no valid name can
    /// shadow, so the reserved segment needs no collision handling.
    /// </summary>
    public required string Slug { get; init; }

    /// <summary>How many distinct item definitions hold open stock here.</summary>
    public required int ItemCount { get; init; }

    /// <summary>Units on hand across every open batch here.</summary>
    public required int TotalUnits { get; init; }

    /// <summary>Soonest expiry among this stash's open batches, if any carries one.</summary>
    public DateOnly? NextExpiry { get; init; }

    /// <summary>
    /// True when any item stocked here is at or below its low-stock threshold. Measured on the
    /// item's global total, never on what's in this one stash — a full travel bag does not mean
    /// you're stocked.
    /// </summary>
    public required bool HasLowStock { get; init; }
}

/// <summary>
/// One stash's contents: the items held there and how much of each, for the per-location page.
/// </summary>
public sealed record InventoryLocationDetail
{
    /// <summary>Display name in its canonical casing, or null for the unassigned bucket.</summary>
    public string? Name { get; init; }

    /// <summary>True when this is the bucket of stock with no location set.</summary>
    public required bool IsUnassigned { get; init; }

    /// <summary>Units held here across every item.</summary>
    public required int TotalUnits { get; init; }

    /// <summary>The items holding open stock here, by category then name.</summary>
    public required IReadOnlyList<InventoryLocationItem> Items { get; init; }
}

/// <summary>
/// One item's presence at a location: what's here, and what that is out of globally.
/// </summary>
public sealed record InventoryLocationItem
{
    /// <summary>The item definition id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Grouping category.</summary>
    public required InventoryCategory Category { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; init; }

    /// <summary>Free-text label/subtype shown under the name.</summary>
    public string? Label { get; init; }

    /// <summary>Units of this item held at this location.</summary>
    public required int InStockHere { get; init; }

    /// <summary>
    /// Units of this item held everywhere — the denominator in "3 here of 12 total", so the page can
    /// show local stock in context without the frontend summing anything.
    /// </summary>
    public required int InStockTotal { get; init; }

    /// <summary>Low-stock threshold, if set.</summary>
    public int? LowStockThreshold { get; init; }

    /// <summary>
    /// True when a threshold is set and <see cref="InStockTotal"/> is at or below it. Low stock is a
    /// property of the item, never of a location.
    /// </summary>
    public required bool IsLow { get; init; }

    /// <summary>Soonest expiry among the batches held here.</summary>
    public DateOnly? NextExpiry { get; init; }

    /// <summary>
    /// The open batches held <em>here</em>, FEFO-ordered. The Use dialog draws its default from this
    /// list, so a consume started from a location page can never reach the global first-to-expire
    /// batch sitting in another room.
    /// </summary>
    public required IReadOnlyList<InventoryBatch> BatchesHere { get; init; }
}
