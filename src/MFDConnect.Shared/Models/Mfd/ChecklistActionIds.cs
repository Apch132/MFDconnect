namespace MFDConnect.Shared.Models.Mfd;

/// <summary>In-page CHECKLIST sections (010.1) — not separate catalogue routes.</summary>
public enum ChecklistSection
{
    List = 0,
    Active = 1,
    Status = 2,
}

/// <summary>Stable domain action ids for CHECKLIST (never HID button numbers).</summary>
public static class ChecklistActionIds
{
    public const string Open = "checklist.open";
    public const string Select = "checklist.select";
    public const string Start = "checklist.start";
    public const string Complete = "checklist.complete";
    public const string Skip = "checklist.skip";
    public const string Previous = "checklist.previous";
    public const string Reset = "checklist.reset";
    public const string List = "checklist.list";
    public const string Active = "checklist.active";
    public const string Status = "checklist.status";
    public const string Up = "checklist.up";
    public const string Down = "checklist.down";
}
