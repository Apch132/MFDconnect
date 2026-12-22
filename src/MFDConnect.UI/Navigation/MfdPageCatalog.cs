using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.UI.Navigation;

/// <summary>
/// Operational catalogue (009–010 / 016.4). HOME is the navigation root; other pages are destinations.
/// </summary>
public static class MfdPageCatalog
{
    public static IReadOnlyList<MfdPageDescriptor> Phase1 { get; } =
    (MfdPageDescriptor[])[
        new(
            MfdPageKey.Home,
            Title: "HOME",
            ShortLabel: "HOME",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Hud,
            Title: "HUD",
            ShortLabel: "HUD",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Engine,
            Title: "ENGINE",
            ShortLabel: "ENG",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Info,
            Title: "INFO",
            ShortLabel: "INFO",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Fuel,
            Title: "FUEL",
            ShortLabel: "FUEL",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Electrical,
            Title: "ELECTRICAL",
            ShortLabel: "ELEC",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Hydraulics,
            Title: "HYDRAULICS",
            ShortLabel: "HYD",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Gear,
            Title: "GEAR",
            ShortLabel: "GEAR",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Radios,
            Title: "RADIO",
            ShortLabel: "RADIO",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Autopilot,
            Title: "AUTOPILOT",
            ShortLabel: "AP",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Hsi,
            Title: "HSI / NAV",
            ShortLabel: "HSI",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Radar, "RADAR", "RDR", MfdPageFamily.Action, IsAvailable: true),
        new(
            MfdPageKey.Environment,
            Title: "WEATHER",
            ShortLabel: "WX",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Checklist,
            Title: "CHECKLIST",
            ShortLabel: "CHK",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Map,
            Title: "MAP",
            ShortLabel: "MAP",
            Family: MfdPageFamily.Action,
            IsAvailable: true),
        new(
            MfdPageKey.Settings,
            Title: "SETTINGS",
            ShortLabel: "SET",
            Family: MfdPageFamily.Selection,
            IsAvailable: true),
        new(
            MfdPageKey.Hardware,
            Title: "HARDWARE",
            ShortLabel: "HW",
            Family: MfdPageFamily.Selection,
            IsAvailable: true),
    ];

    public static MfdPageDescriptor? Find(MfdPageKey key) =>
        Phase1.FirstOrDefault(p => p.Key == key) ?? (key switch
        {
            MfdPageKey.FlightPlan => new MfdPageDescriptor(key,"Flight plan","FPL",MfdPageFamily.Action,true),
            MfdPageKey.Waypoints => new MfdPageDescriptor(key,"Nearest airports","NRST",MfdPageFamily.Action,true),
            MfdPageKey.Systems => new MfdPageDescriptor(key,"Systems","SYS",MfdPageFamily.Action,true),
            MfdPageKey.Performance => new MfdPageDescriptor(key,"Performance","PERF",MfdPageFamily.Action,true),
            _ => null
        });
}
