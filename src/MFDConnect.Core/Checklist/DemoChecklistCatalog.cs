using MFDConnect.Shared.Models.Checklist;

namespace MFDConnect.Core.Checklist;

/// <summary>
/// Small DEMO catalogue for checklist engine tests (010.1).
/// Not a real aircraft library — clearly labelled DEMO for future JSON / profile packs.
/// </summary>
public static class DemoChecklistCatalog
{
    public const string CatalogId = "demo";
    public const string SourceLabel = "DEMO";

    public static ChecklistCatalog Create() =>
        new(
            Id: CatalogId,
            Title: "DEMO Checklists",
            SourceLabel: SourceLabel,
            Version: "1",
            Definitions:
            [
                CreateBeforeStart(),
                CreateTaxi(),
                CreateBeforeTakeoff(),
                CreateAfterLanding(),
            ]);

    public static ChecklistCatalog CreateEmpty() =>
        new(
            Id: CatalogId,
            Title: "DEMO Checklists (empty)",
            SourceLabel: SourceLabel,
            Version: "1",
            Definitions: []);

    /// <summary>Invalid: empty id / no steps — used by availability tests.</summary>
    public static ChecklistCatalog CreateWithInvalidDefinition() =>
        new(
            Id: CatalogId,
            Title: "DEMO Checklists (invalid)",
            SourceLabel: SourceLabel,
            Version: "1",
            Definitions:
            [
                new ChecklistDefinition(
                    Id: "",
                    Title: "INVALID",
                    Category: "DEMO",
                    Steps: [],
                    IsDemo: true),
            ]);

    private static ChecklistDefinition CreateBeforeStart() =>
        new(
            Id: "demo.before-start",
            Title: "BEFORE START",
            Category: "DEMO",
            Description: "Demo pre-start flow",
            IsDemo: true,
            Steps:
            [
                new("demo.before-start.batt", "BATTERY", ExpectedValue: "ON"),
                new("demo.before-start.fuel", "FUEL PUMP", ExpectedValue: "ON"),
                new("demo.before-start.beacon", "BEACON", ExpectedValue: "ON", IsOptional: true),
                new("demo.before-start.clear", "PROP AREA", ExpectedValue: "CLEAR"),
            ]);

    private static ChecklistDefinition CreateTaxi() =>
        new(
            Id: "demo.taxi",
            Title: "TAXI",
            Category: "DEMO",
            Description: "Demo taxi flow",
            IsDemo: true,
            Steps:
            [
                new("demo.taxi.brakes", "BRAKES", ExpectedValue: "CHECK"),
                new("demo.taxi.taxi-light", "TAXI LIGHT", ExpectedValue: "ON", IsOptional: true),
                new("demo.taxi.controls", "FLIGHT CONTROLS", ExpectedValue: "FREE"),
            ]);

    private static ChecklistDefinition CreateBeforeTakeoff() =>
        new(
            Id: "demo.before-takeoff",
            Title: "BEFORE TAKEOFF",
            Category: "DEMO",
            Description: "Demo before-takeoff flow",
            IsDemo: true,
            Steps:
            [
                new("demo.before-takeoff.flaps", "FLAPS", ExpectedValue: "SET"),
                new("demo.before-takeoff.trim", "TRIM", ExpectedValue: "SET"),
                new("demo.before-takeoff.transponder", "TRANSPONDER", ExpectedValue: "ALT", IsOptional: true),
                new("demo.before-takeoff.lights", "LANDING LIGHTS", ExpectedValue: "ON"),
            ]);

    private static ChecklistDefinition CreateAfterLanding() =>
        new(
            Id: "demo.after-landing",
            Title: "AFTER LANDING",
            Category: "DEMO",
            Description: "Demo after-landing flow",
            IsDemo: true,
            Steps:
            [
                new("demo.after-landing.flaps", "FLAPS", ExpectedValue: "UP"),
                new("demo.after-landing.lights", "LANDING LIGHTS", ExpectedValue: "OFF", IsOptional: true),
                new("demo.after-landing.transponder", "TRANSPONDER", ExpectedValue: "STBY"),
            ]);
}
