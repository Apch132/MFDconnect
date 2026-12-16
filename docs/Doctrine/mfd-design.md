# MFD display geometry and navigation

## Physical D1 reference

Windows reports the reference portrait display as 768 × 1024 pixels. The visible square is **768 × 768**, starting at x = 0, y = 256. Do not add the hidden-area offset twice. The desktop fallback is separate from the physical D1 display mode. See [display windows](../display-windows.md).

The D1 panel is not treated as a touch interface. The full hardware has 36 perimeter OSBs plus auxiliary controls; see the [measured HID mapping](../CARRIERACE-MFD-C-HID.md), [OSB layout](../osb-layout.md) and [physical controls](../physical-controls.md). The common bezel geometry and configured bindings determine where flags appear. The optical estimates are not a physical calibration.

## Operational layout

HOME is the navigation root. The selected runtime page is displayed without ordinary desktop chrome. HUD uses full-bleed symbology without visible OSB labels; physical navigation remains available. ENGINE, FUEL, ELECTRICAL, HYDRAULICS and other pages expose contextual actions, using the active instance's layout. An empty binding stays empty.

The runtime and the three Launcher presentations have separate design roles. Changes to desktop styling must not change the D1 viewport, hardware mapping or shared acquisition. See [Launcher](../launcher.md) and [MFD pages](../mfd-pages.md).
