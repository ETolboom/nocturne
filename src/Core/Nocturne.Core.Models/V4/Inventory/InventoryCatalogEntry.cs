namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// A suggested, pre-filled supply the user can pick from the Add Item flow instead of typing product
/// data by hand. The catalog is a curated starter list of common diabetes supplies; picking an entry
/// pre-populates the manual Add Item dialog (category, name, and any defaults) which the user can then
/// tweak before saving. Entries are not stored per-tenant — they seed the form only.
/// </summary>
/// <remarks>
/// This is a demo/starter catalog served as a static list. It is intentionally read-only and has no
/// database backing: it exists solely to give the Add Item picker something to offer out of the box.
/// A future iteration may replace it with a per-tenant or shared editable catalog.
/// </remarks>
public class InventoryCatalogEntry
{
    /// <summary>Stable identifier for the entry (kebab-case), used as the picker's key. Not a DB id.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The category this suggestion belongs to — drives grouping in the picker.</summary>
    public InventoryCategory Category { get; set; }

    /// <summary>Display name pre-filled into <c>InventoryItemDefinition.Name</c> (e.g. "FreeStyle Libre 2 sensors").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional label/notes suggestion pre-filled into <c>InventoryItemDefinition.Label</c> (e.g. "4mm x 32g").</summary>
    public string? DefaultLabel { get; set; }

    /// <summary>Optional low-stock threshold suggestion pre-filled into <c>InventoryItemDefinition.LowStockThreshold</c>.</summary>
    public int? SuggestedThreshold { get; set; }

    /// <summary>Insulin-only: units per container suggestion (e.g. 300 for a 3 mL U-100 cartridge). Null otherwise.</summary>
    public int? UnitsPerContainer { get; set; }
}
