using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// 016.4A — HOME is the only context allowed to open modules.
/// Domain pages may only run local page functions; HOME/BACK remain global.
/// </summary>
public static class MfdModuleNavigationRules
{
    /// <summary>True when the FunctionId opens a module page (not HOME/BACK).</summary>
    public static bool IsModuleOpenFunction(string? functionId)
    {
        if (string.IsNullOrWhiteSpace(functionId))
        {
            return false;
        }

        return functionId.StartsWith("mfd.page.", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Module open is allowed only while the Runtime page is HOME.</summary>
    public static bool CanOpenModuleFrom(MfdPageKey currentPage) =>
        currentPage == MfdContextualNavigationRules.GlobalHomePage;

    /// <summary>Maps a CarrierAce OSB physical id to Builder edge + 1-based index.</summary>
    public static bool TryMapPhysicalToOsb(
        PhysicalInputId physicalInputId,
        out BuilderOsbEdge edge,
        out int index)
    {
        edge = default;
        index = 0;

        if (physicalInputId.IsEmpty)
        {
            return false;
        }

        foreach (CarrierAceButton button in Enum.GetValues<CarrierAceButton>())
        {
            if (!string.Equals(
                    physicalInputId.Value,
                    CarrierAceControlIds.Button(button),
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return TryMapButton(button, out edge, out index);
        }

        return false;
    }

    private static bool TryMapButton(CarrierAceButton button, out BuilderOsbEdge edge, out int index)
    {
        switch (button)
        {
            case >= CarrierAceButton.Left1 and <= CarrierAceButton.Left9:
                edge = BuilderOsbEdge.Left;
                index = (int)(button - CarrierAceButton.Left1) + 1;
                return true;
            case >= CarrierAceButton.Right1 and <= CarrierAceButton.Right9:
                edge = BuilderOsbEdge.Right;
                index = (int)(button - CarrierAceButton.Right1) + 1;
                return true;
            case >= CarrierAceButton.Top1 and <= CarrierAceButton.Top9:
                edge = BuilderOsbEdge.Top;
                index = (int)(button - CarrierAceButton.Top1) + 1;
                return true;
            case >= CarrierAceButton.Bottom1 and <= CarrierAceButton.Bottom9:
                edge = BuilderOsbEdge.Bottom;
                index = (int)(button - CarrierAceButton.Bottom1) + 1;
                return true;
            default:
                edge = default;
                index = 0;
                return false;
        }
    }
}
