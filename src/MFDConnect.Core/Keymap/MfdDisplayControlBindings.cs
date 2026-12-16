using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Keymap;

/// <summary>Reference bindings for dedicated CarrierAce controls; no HID number remapping.</summary>
public static class MfdDisplayControlBindings
{
    private static readonly HashSet<PhysicalInputId> DedicatedInputs = Create(CarrierAcePhysicalInputCatalog.Create())
        .Select(b => b.PhysicalInputId).ToHashSet();

    public static bool IsDedicated(PhysicalInputId id) => DedicatedInputs.Contains(id);

    public static IReadOnlyList<KeymapBinding> Create(IReadOnlyList<PhysicalInputDescriptor> inputs)
    {
        var byId = inputs.ToDictionary(p => p.Id);
        var entries = new (string Control, string Function)[]
        {
            (CarrierAceControlIds.Button(CarrierAceButton.GainUp), GainUp),
            (CarrierAceControlIds.Button(CarrierAceButton.GainDown), GainDown),
            (CarrierAceControlIds.Button(CarrierAceButton.ContUp), ContrastUp),
            (CarrierAceControlIds.Button(CarrierAceButton.ContDown), ContrastDown),
            (CarrierAceControlIds.Button(CarrierAceButton.SymUp), SymbolsUp),
            (CarrierAceControlIds.Button(CarrierAceButton.SymDown), SymbolsDown),
            (CarrierAceControlIds.Button(CarrierAceButton.Day), DayMode),
            (CarrierAceControlIds.Button(CarrierAceButton.Ngt), NightMode),
            (CarrierAceControlIds.BrightnessEncoderCw, BrightnessUp),
            (CarrierAceControlIds.BrightnessEncoderCcw, BrightnessDown),
            (CarrierAceControlIds.BrightnessButton, DisplayPower),
        };
        var result = new List<KeymapBinding>();
        foreach (var (control, function) in entries)
        {
            var id = new PhysicalInputId(control);
            if (byId.TryGetValue(id, out var descriptor))
                result.Add(new(new KeymapBindingId("017-" + function), id, descriptor.Kind,
                    function, KeymapBindingContext.Global, Origin: KeymapBindingOrigin.Default));
        }
        return result;
    }
}
