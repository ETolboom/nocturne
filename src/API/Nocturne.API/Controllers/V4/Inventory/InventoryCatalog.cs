using Nocturne.Core.Models.V4.Inventory;

namespace Nocturne.API.Controllers.V4.Inventory;

/// <summary>
/// Curated starter catalog of common diabetes supplies for the Add Item picker. This is a static,
/// read-only demo list — no database backing, no per-tenant state. Picking an entry pre-fills the
/// manual Add Item dialog. A future iteration may replace this with an editable/shared catalog.
/// </summary>
internal static class InventoryCatalog
{
    /// <summary>The catalog entries, in category order. Deliberately hardcoded for the demo.</summary>
    public static IReadOnlyList<InventoryCatalogEntry> Entries { get; } =
    [
        // --- Insulin ---
        new() { Id = "novorapid-penfill", Category = InventoryCategory.Insulin, Name = "NovoRapid Penfill cartridges", DefaultLabel = "3 mL, 100 U/mL", UnitsPerContainer = 300, SuggestedThreshold = 2 },
        new() { Id = "fiasp-penfill", Category = InventoryCategory.Insulin, Name = "Fiasp Penfill cartridges", DefaultLabel = "3 mL, 100 U/mL", UnitsPerContainer = 300, SuggestedThreshold = 2 },
        new() { Id = "humalog-vial", Category = InventoryCategory.Insulin, Name = "Humalog vials", DefaultLabel = "10 mL, 100 U/mL", UnitsPerContainer = 1000, SuggestedThreshold = 1 },
        new() { Id = "lantus-solostar", Category = InventoryCategory.Insulin, Name = "Lantus SoloStar pens", DefaultLabel = "3 mL, 100 U/mL", UnitsPerContainer = 300, SuggestedThreshold = 2 },
        new() { Id = "tresiba-flextouch", Category = InventoryCategory.Insulin, Name = "Tresiba FlexTouch pens", DefaultLabel = "3 mL, 100 U/mL", UnitsPerContainer = 300, SuggestedThreshold = 2 },

        // --- Pump supplies ---
        new() { Id = "medtronic-mio-infusion", Category = InventoryCategory.PumpSupplies, Name = "Medtronic MiniMed Mio infusion sets", DefaultLabel = "6mm cannula, 60cm tubing", SuggestedThreshold = 3 },
        new() { Id = "tandem-tslim-cartridge", Category = InventoryCategory.PumpSupplies, Name = "Tandem t:slim X2 cartridges", DefaultLabel = "3 mL", SuggestedThreshold = 3 },
        new() { Id = "omnipod-dash-pods", Category = InventoryCategory.PumpSupplies, Name = "Omnipod DASH pods", SuggestedThreshold = 3 },
        new() { Id = "reservoir-refill-syringe", Category = InventoryCategory.PumpSupplies, Name = "Reservoir refill syringes", SuggestedThreshold = 5 },

        // --- Strips & sensors ---
        new() { Id = "libre2-sensors", Category = InventoryCategory.StripsAndSensors, Name = "FreeStyle Libre 2 sensors", DefaultLabel = "14-day wear", SuggestedThreshold = 2 },
        new() { Id = "libre3-sensors", Category = InventoryCategory.StripsAndSensors, Name = "FreeStyle Libre 3 sensors", DefaultLabel = "14-day wear", SuggestedThreshold = 2 },
        new() { Id = "dexcom-g6-sensors", Category = InventoryCategory.StripsAndSensors, Name = "Dexcom G6 sensors", DefaultLabel = "10-day wear", SuggestedThreshold = 2 },
        new() { Id = "dexcom-g7-sensors", Category = InventoryCategory.StripsAndSensors, Name = "Dexcom G7 sensors", DefaultLabel = "10-day wear", SuggestedThreshold = 2 },
        new() { Id = "bg-test-strips", Category = InventoryCategory.StripsAndSensors, Name = "Blood glucose test strips", DefaultLabel = "50 per box", SuggestedThreshold = 50 },

        // --- Sharps ---
        new() { Id = "pen-needles-4mm", Category = InventoryCategory.Sharps, Name = "Pen needles", DefaultLabel = "4mm x 32g", SuggestedThreshold = 20 },
        new() { Id = "lancets", Category = InventoryCategory.Sharps, Name = "Lancets", DefaultLabel = "30g", SuggestedThreshold = 25 },
        new() { Id = "syringes-u100", Category = InventoryCategory.Sharps, Name = "Insulin syringes", DefaultLabel = "U-100, 0.5 mL, 8mm", SuggestedThreshold = 20 },

        // --- Emergency supplies ---
        new() { Id = "baqsimi", Category = InventoryCategory.EmergencySupplies, Name = "Baqsimi nasal glucagon", DefaultLabel = "3 mg", SuggestedThreshold = 1 },
        new() { Id = "gvoke-hypopen", Category = InventoryCategory.EmergencySupplies, Name = "Gvoke HypoPen", SuggestedThreshold = 1 },
        new() { Id = "glucose-tabs", Category = InventoryCategory.EmergencySupplies, Name = "Glucose tablets", DefaultLabel = "4g each", SuggestedThreshold = 10 },
        new() { Id = "ketone-strips", Category = InventoryCategory.EmergencySupplies, Name = "Blood ketone strips", SuggestedThreshold = 5 },

        // --- Misc ---
        new() { Id = "alcohol-swabs", Category = InventoryCategory.Misc, Name = "Alcohol swabs", SuggestedThreshold = 20 },
        new() { Id = "adhesive-patches", Category = InventoryCategory.Misc, Name = "Adhesive patches", DefaultLabel = "for sensor/site", SuggestedThreshold = 5 },
        new() { Id = "skin-barrier-wipes", Category = InventoryCategory.Misc, Name = "Skin barrier wipes", SuggestedThreshold = 10 },
    ];
}
