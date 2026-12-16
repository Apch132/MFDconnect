# Avionics design system

The native avionics UI uses separate avionics and launcher tokens. Use the actual resources and components rather than reproducing a historical design table.

## Resources

- `src/MFDConnect.UI/Themes/Tokens/MfdAvionicsTokens.xaml` — avionics brushes, spacing, typography and animation tokens.
- `Themes/AvionicsTokenKeys.cs` and `Themes/MfdAvionicsTheme.xaml` — resource keys and styles.
- `Themes/MfdShellGrid.cs` — reference 768 × 768 grid; individual pages and the full-bleed HUD may use their own composition. OSB alignment uses the common bezel geometry (see [OSB layout](../osb-layout.md)).
- `Controls/Avionics/` — reusable native indicators, gauges, labels and status components. See also [shared components](../shared-components.md).

Black is the avionics background. Green indicates normal/active, cyan navigation, amber caution, red warning/fault, and magenta flight-plan information. States include explicit unavailable and offline indications; combine visual cues with readable labels.

Keep controls presentation-only; Core projects domain values, and UI renders shared contracts. Avoid hard-coded values in new pages when existing tokens or components suffice. Verify physical readability, focus, state transitions and performance. For ENGINE-specific layout and animation, see [ENGINE](../engine.md).
