namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// Closed grouping enum for inventory items. Drives UI grouping, icon selection, and default
/// low-stock alert behavior. Everything more specific than category (subtype, form, gauge, etc.)
/// lives in the item's free-text <see cref="InventoryItemDefinition.Name"/>/<c>Label</c> rather
/// than as structured, queryable columns — nobody filters or reports on those specifics, so
/// storing them as schema would be pure overhead.
/// </summary>
public enum InventoryCategory
{
    /// <summary>Rapid/long/intermediate-acting insulin in pens, cartridges, or vials.</summary>
    Insulin,

    /// <summary>Infusion sets, reservoirs, refill syringes, tubing.</summary>
    PumpSupplies,

    /// <summary>CGM sensors and blood-glucose test strips.</summary>
    StripsAndSensors,

    /// <summary>Pen needles, syringes, lancets.</summary>
    Sharps,

    /// <summary>Glucagon, ketone strips, glucose tabs.</summary>
    EmergencySupplies,

    /// <summary>Anything that doesn't fit another category.</summary>
    Misc,
}
