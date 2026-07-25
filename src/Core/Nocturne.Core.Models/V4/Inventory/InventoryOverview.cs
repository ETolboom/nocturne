namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// The Overview screen payload: every item the tenant stocks with its summed stock, low-stock state,
/// next expiry, and per-batch breakdown — everything the Overview cards render, computed
/// server-side (no frontend calculation).
/// </summary>
/// <param name="Items">One card per item definition, grouped in the UI by <see cref="InventoryOverviewItem.Category"/>.</param>
public sealed record InventoryOverview(IReadOnlyList<InventoryOverviewItem> Items);

/// <summary>
/// One Overview card: an item definition plus its computed stock summary and open batches.
/// </summary>
public sealed record InventoryOverviewItem
{
    /// <summary>The item definition id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Grouping category (drives the card's group heading and icon).</summary>
    public required InventoryCategory Category { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; init; }

    /// <summary>Free-text label/subtype shown under the name.</summary>
    public string? Label { get; init; }

    /// <summary>
    /// On-hand count summed across the open batches this payload covers. When the Overview is
    /// filtered by location this is the count <em>at that location</em>; otherwise it equals
    /// <see cref="InStockTotal"/>.
    /// </summary>
    public required int InStock { get; init; }

    /// <summary>
    /// On-hand count across every open batch regardless of location — what
    /// <see cref="LowStockThreshold"/> and <see cref="IsLow"/> are measured against. Lets a
    /// location-filtered card show "3 here of 12 total" without the frontend summing anything.
    /// </summary>
    public required int InStockTotal { get; init; }

    /// <summary>Low-stock threshold, if set.</summary>
    public int? LowStockThreshold { get; init; }

    /// <summary>
    /// True when a threshold is set and <see cref="InStockTotal"/> is at or below it. Low stock is a
    /// property of the item, not of a location, so it is unaffected by the location filter.
    /// </summary>
    public required bool IsLow { get; init; }

    /// <summary>The soonest expiration date across open batches, if any batch carries one.</summary>
    public DateOnly? NextExpiry { get; init; }

    /// <summary>
    /// How many distinct stashes hold this item's open stock, folding casing the same way the
    /// Locations page does; batches with no location count as one bucket. At 1 every unit sits in
    /// one place, so the Use dialog may safely preselect the first-to-expire batch; above 1 it must
    /// make the user pick, rather than silently drawing from whichever stash happened to sort first.
    /// </summary>
    public required int LocationCount { get; init; }

    /// <summary>
    /// Projected run-out date, if computable. Null in v1 for every category — the TDD-average
    /// (insulin) and tracker-interval (sensors/cannulas) projections are wired as a fast follow.
    /// The field exists now so the card layout and client type are stable.
    /// </summary>
    public DateOnly? ProjectedRunOut { get; init; }

    /// <summary>Soft link to the supplied tracker definition, if any (drives the "Change X" action).</summary>
    public Guid? LinkedTrackerDefinitionId { get; init; }

    /// <summary>Soft link to the source PatientInsulin, if any.</summary>
    public Guid? LinkedPatientInsulinId { get; init; }

    /// <summary>The open batches behind <see cref="InStock"/>, for the expandable per-batch/location breakdown.</summary>
    public required IReadOnlyList<InventoryBatch> OpenBatches { get; init; }
}
