using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Stable V1 physical input catalogue for CarrierAce / WinWing MFD C.
/// Identifiers reuse <see cref="CarrierAceControlIds"/> — independent of HID report bit order.
/// Multi-hardware catalogues are reserved for V2.
/// </summary>
public static class CarrierAcePhysicalInputCatalog
{
    private static readonly IReadOnlyList<PhysicalInputDescriptor> All = Build();

    public static IReadOnlyList<PhysicalInputDescriptor> Create() => All;

    private static IReadOnlyList<PhysicalInputDescriptor> Build()
    {
        var list = new List<PhysicalInputDescriptor>(48);

        for (var i = 1; i <= 9; i++)
        {
            list.Add(Osb(PhysicalInputKind.OsbLeft, $"Left{i}", i));
            list.Add(Osb(PhysicalInputKind.OsbRight, $"Right{i}", i));
            list.Add(Osb(PhysicalInputKind.OsbTop, $"Top{i}", i));
            list.Add(Osb(PhysicalInputKind.OsbBottom, $"Bottom{i}", i));
        }

        list.Add(Button(PhysicalInputKind.IntermediateButton, CarrierAceButton.GainUp, "GAIN UP"));
        list.Add(Button(PhysicalInputKind.IntermediateButton, CarrierAceButton.GainDown, "GAIN DOWN"));
        list.Add(Button(PhysicalInputKind.IntermediateButton, CarrierAceButton.ContUp, "CONT UP"));
        list.Add(Button(PhysicalInputKind.IntermediateButton, CarrierAceButton.ContDown, "CONT DOWN"));
        list.Add(Button(PhysicalInputKind.IntermediateButton, CarrierAceButton.SymUp, "SYM UP"));
        list.Add(Button(PhysicalInputKind.IntermediateButton, CarrierAceButton.SymDown, "SYM DOWN"));
        list.Add(Button(PhysicalInputKind.MainButton, CarrierAceButton.Day, "DAY"));
        list.Add(Button(PhysicalInputKind.MainButton, CarrierAceButton.Ngt, "NGT"));

        list.Add(new PhysicalInputDescriptor(
            new PhysicalInputId(CarrierAceControlIds.BrightnessButton),
            PhysicalInputKind.IntermediateButton,
            "BRT PRESS"));
        list.Add(new PhysicalInputDescriptor(
            new PhysicalInputId(CarrierAceControlIds.BrightnessEncoderCcw),
            PhysicalInputKind.IntermediateButton,
            "BRT CCW"));
        list.Add(new PhysicalInputDescriptor(
            new PhysicalInputId(CarrierAceControlIds.BrightnessEncoderCw),
            PhysicalInputKind.IntermediateButton,
            "BRT CW"));

        list.Add(new PhysicalInputDescriptor(
            new PhysicalInputId(CarrierAceControlIds.SideSwitch),
            PhysicalInputKind.Switch3Position,
            "SIDE SWITCH"));

        list.Add(new PhysicalInputDescriptor(
            new PhysicalInputId(CarrierAceControlIds.UnknownSliderField),
            PhysicalInputKind.Axis,
            "SLIDER"));

        return list;
    }

    public static bool TryGet(PhysicalInputId id, out PhysicalInputDescriptor descriptor)
    {
        foreach (var candidate in All)
        {
            if (candidate.Id.Equals(id))
            {
                descriptor = candidate;
                return true;
            }
        }

        descriptor = null!;
        return false;
    }

    private static PhysicalInputDescriptor Osb(PhysicalInputKind kind, string buttonName, int index)
    {
        var button = Enum.Parse<CarrierAceButton>(buttonName);
        return new PhysicalInputDescriptor(
            new PhysicalInputId(CarrierAceControlIds.Button(button)),
            kind,
            buttonName.ToUpperInvariant(),
            BezelIndex: index);
    }

    private static PhysicalInputDescriptor Button(
        PhysicalInputKind kind,
        CarrierAceButton button,
        string displayName) =>
        new(
            new PhysicalInputId(CarrierAceControlIds.Button(button)),
            kind,
            displayName);
}
