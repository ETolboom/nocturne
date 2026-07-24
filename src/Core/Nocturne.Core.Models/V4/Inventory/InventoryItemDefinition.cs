namespace Nocturne.Core.Models.V4.Inventory;

/// <summary>
/// One distinct supply the tenant stocks (e.g. "FreeStyle Libre 2 sensors", "Fiasp pens"). Holds
/// only the structured surface the product actually does something with — category, name, low-stock
/// threshold, and soft links to the tenant's existing catalogs. Physical stock (counts, lots,
/// expiry, location) lives in the batches under this definition.
/// </summary>
/// <remarks>
/// <para>
/// The two link FKs — <see cref="LinkedPatientInsulinId"/> and <see cref="LinkedTrackerDefinitionId"/>
/// — let the Add Item flow read a name off an existing per-tenant catalog instead of re-typing product
/// data. They are <b>soft</b> references: the underlying catalog row can be edited or deleted
/// independently, so <see cref="Name"/> is snapshotted at link time and the definition survives its
/// source being removed.
/// </para>
/// </remarks>
public class InventoryItemDefinition
{
    /// <summary>UUID v7 primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>Grouping category — drives icons/grouping and default alert behavior.</summary>
    public InventoryCategory Category { get; set; }

    /// <summary>
    /// Display name (e.g. "BD Ultra-Fine Pen Needles, 4mm x 32g"). When a link FK is set this is a
    /// snapshot taken from the linked catalog row at link time, not re-entered by the user.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional free-text label/notes for specifics that don't warrant structured columns
    /// (subtype, gauge, tubing length, etc.).
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Stock level at or below which the item is considered "low". Null = no low-stock signal.
    /// Mirrors <c>TrackerDefinition.LowReservoirUnits</c>.
    /// </summary>
    public int? LowStockThreshold { get; set; }

    /// <summary>
    /// Insulin-category items only: units per container (e.g. a 3 mL U-100 cartridge = 300).
    /// Used by the run-out projection to convert container counts to remaining units. Null for
    /// non-insulin items.
    /// </summary>
    public int? UnitsPerContainer { get; set; }

    /// <summary>
    /// Soft link to the <c>TrackerDefinition</c> this item supplies (sensor/cannula/reservoir).
    /// Used for consumption prompts on tracker start and the tracker-interval run-out projection.
    /// Nulled (not cascaded) if the tracker definition is deleted.
    /// </summary>
    public Guid? LinkedTrackerDefinitionId { get; set; }

    /// <summary>
    /// Soft link to the tenant's <c>PatientInsulin</c> row (Insulin category only). When set,
    /// <see cref="Name"/> was snapshotted from that record. Nulled (not cascaded) on delete.
    /// </summary>
    public Guid? LinkedPatientInsulinId { get; set; }

    /// <summary>
    /// Whether this item shows in the suggested/quick-add list. Matches the "Enable suggested list"
    /// affordance in the mockup.
    /// </summary>
    public bool IsFavorite { get; set; }

    /// <summary>When this record was first created (UTC).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When this record was last modified (UTC).</summary>
    public DateTime ModifiedAt { get; set; }
}
