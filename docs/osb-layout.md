# Launcher and MFD1 OSBs • 13 December 2026

## Sources and limitations

- [DDI reference photo](../src/MFDConnect.UI/Assets/Hardware/ddi-front.png): retouched project photograph. The optical estimates below document the historical measurements, not calibration of the new image. For HID numbering, see the [hardware survey](CARRIERACE-MFD-C-HID.md).
- [WINWING MFD1 V1.4](https://uk.winwingsim.com/static/assets/files/en/MFD1-User%20Manual%20EN%20V1.4.pdf), pp. 5–9. Use the drawing arrows showing 167 × 185 × 30 mm. The conflicting text line 170 × 107 × 95 warrants a hardware check. Mounting-hole center spacing does not dimension the buttons.
- [D1 V1.4](https://winwingsim.com/static/download/QmXEVVaBXkwT8RfKKrfgfn3ymLQu9yYvvXQdHf4LrKcUyX?filename=D1-User+Manual+EN+V1.4.pdf), p. 4. Indicated area 117 × 149 mm, resolution distinct from that of the visible area. The manufacturer specifies neither the mounted illuminated square nor OSB centers in these drawings.

## Provisional optical projection

MfdBezelGeometry in Shared is the common source. Origin at the top left in front view, X to the right and Y downward. Body framing [149,870[ × [89,887[ in the photo. Graphical conversion to mm per axis using the external dimensions. Estimated opening [254,764[ × [297,808[, or approximately (24.3 • 48.2) and 118.1 × 118.5 mm. This discrepancy with the D1's 117 mm prevents a claim of physical calibration. The relative offsets in the photo can be used for initial alignment. Button cap width and height are contour estimates. The nearly constant pitch observed comes from individually recorded coordinates.

For horizontal rows, axis = 768 × (Xcenter − Xscreen) / screen width. For columns, use Y and height. The Windows portrait viewport starts at (0,256). Never add 256 a second time within the square. The runtime grid uses the full edges instead of 9 cells over 656 or 712. Space around text depends on the closest adjacent axis. The interactive face follows the same projection. Auxiliary controls retain their palette outside the frame.

### Estimates per button

Decimals allow reproduction of the calculation. They do not represent instrumental precision. Normal distance from the center to the opening edge, center-to-center spacing and free gap to the next button in visual order. All values are in mm except HID and axis.

| Side | HID | Center X | Center Y | W × H | Distance | Pitch | Gap | Axis px |
|---|---:|---:|---:|---|---:|---:|---:|---:|
| Top | 42 | 42.9 | 32.2 | 9.3 × 9.3 | 16.0 | 10.2 | 3.5 | 120.5 |
| Top | 41 | 53.0 | 33.7 | 4.2 × 12.3 | 14.5 | 10.2 | 3.5 | 186.7 |
| Top | 40 | 63.2 | 32.2 | 9.3 × 9.3 | 16.0 | 10.2 | 3.5 | 253.0 |
| Top | 39 | 73.4 | 33.7 | 4.2 × 12.3 | 14.5 | 10.2 | 3.5 | 319.2 |
| Top | 38 | 83.6 | 32.2 | 9.3 × 9.3 | 16.0 | 10.2 | 3.5 | 385.5 |
| Top | 37 | 93.8 | 33.7 | 4.2 × 12.3 | 14.5 | 10.2 | 3.5 | 451.8 |
| Top | 36 | 104.0 | 32.2 | 9.3 × 9.3 | 16.0 | 10.2 | 3.5 | 518.0 |
| Top | 35 | 114.2 | 33.7 | 4.2 × 12.3 | 14.5 | 10.2 | 3.5 | 584.3 |
| Top | 34 | 124.4 | 32.2 | 9.3 × 9.3 | 16.0 | — | — | 650.5 |
| Left | 1 | 7.6 | 67.3 | 9.3 × 9.0 | 16.7 | 10.2 | 3.7 | 124.0 |
| Left | 2 | 8.6 | 77.5 | 11.1 × 3.9 | 15.8 | 10.2 | 3.7 | 190.1 |
| Left | 3 | 7.6 | 87.7 | 9.3 × 9.0 | 16.7 | 10.2 | 3.7 | 256.3 |
| Left | 4 | 8.6 | 97.9 | 11.1 × 3.9 | 15.8 | 10.2 | 3.7 | 322.4 |
| Left | 5 | 7.6 | 108.1 | 9.3 × 9.0 | 16.7 | 10.2 | 3.7 | 388.5 |
| Left | 6 | 8.6 | 118.3 | 11.1 × 3.9 | 15.8 | 10.2 | 3.7 | 454.6 |
| Left | 7 | 7.6 | 128.5 | 9.3 × 9.0 | 16.7 | 10.2 | 3.7 | 520.8 |
| Left | 8 | 8.6 | 138.8 | 11.1 × 3.9 | 15.8 | 10.2 | 3.7 | 586.9 |
| Left | 9 | 7.6 | 149.0 | 9.3 × 9.0 | 16.7 | — | — | 653.0 |
| Right | 31 | 159.4 | 67.3 | 9.3 × 9.0 | 16.9 | 10.2 | 3.7 | 124.0 |
| Right | 30 | 158.7 | 77.5 | 11.1 × 3.9 | 16.2 | 10.2 | 3.7 | 190.1 |
| Right | 29 | 159.4 | 87.7 | 9.3 × 9.0 | 16.9 | 10.2 | 3.7 | 256.3 |
| Right | 28 | 158.7 | 97.9 | 11.1 × 3.9 | 16.2 | 10.2 | 3.7 | 322.4 |
| Right | 27 | 159.4 | 108.1 | 9.3 × 9.0 | 16.9 | 10.2 | 3.7 | 388.5 |
| Right | 26 | 158.7 | 118.3 | 11.1 × 3.9 | 16.2 | 10.2 | 3.7 | 454.6 |
| Right | 25 | 159.4 | 128.5 | 9.3 × 9.0 | 16.9 | 10.2 | 3.7 | 520.8 |
| Right | 24 | 158.7 | 138.8 | 11.1 × 3.9 | 16.2 | 10.2 | 3.7 | 586.9 |
| Right | 23 | 159.4 | 149.0 | 9.3 × 9.0 | 16.9 | — | — | 653.0 |
| Bottom | 12 | 42.9 | 177.3 | 9.3 × 9.3 | 10.7 | 10.2 | 3.5 | 120.5 |
| Bottom | 13 | 53.0 | 176.4 | 4.2 × 11.1 | 9.7 | 10.2 | 3.5 | 186.7 |
| Bottom | 14 | 63.2 | 177.3 | 9.3 × 9.3 | 10.7 | 10.2 | 3.5 | 253.0 |
| Bottom | 15 | 73.4 | 176.4 | 4.2 × 11.1 | 9.7 | 10.2 | 3.5 | 319.2 |
| Bottom | 16 | 83.6 | 177.3 | 9.3 × 9.3 | 10.7 | 10.2 | 3.5 | 385.5 |
| Bottom | 17 | 93.8 | 176.4 | 4.2 × 11.1 | 9.7 | 10.2 | 3.5 | 451.8 |
| Bottom | 18 | 104.0 | 177.3 | 9.3 × 9.3 | 10.7 | 10.2 | 3.5 | 518.0 |
| Bottom | 19 | 114.2 | 176.4 | 4.2 × 11.1 | 9.7 | 10.2 | 3.5 | 584.3 |
| Bottom | 20 | 124.4 | 177.3 | 9.3 × 9.3 | 10.7 | — | — | 650.5 |

## Measurements required on assembled MFD1 and D1

1. Confirm body width and height excluding the switch and knobs. Use extensions of the straight edges to define the origin despite the chamfers.
2. Display a white 768 × 768 square in the native viewport at 100%. Measure the X coordinates of both illuminated boundaries at the top and bottom and the Y coordinates of the top and bottom boundaries on the left and right. Separately record the inner bezel lips and any obscured pixels. A difference by side reveals angular misalignment.
3. For each HID in the table, measure left/right X and top/bottom Y of the resting button cap in the same coordinate system. Derive centers, widths, heights, center spacings and free gaps. Do not infer any side by symmetry. Record instrument resolution and hardware revision.
4. Enter the measured rectangles into the profile in mm, revise reference tests, then compare the 36 centers on D1. Until this check is completed, IsPhysicallyCalibrated remains false.

## Navigation

The initial repository declares 16 views in MfdPageFactory. HOME is the root. There are 15 destinations, two of which were absent from the previous default profile. No distinct BuilderSubPage in the embedded definition. System sections are controlled by internal actions. The section labels below refer to these actions rather than new modules.

| Default HOME | View | Sections and commands |
|---|---|---|
| Left 1 | HUD | Fullscreen unchanged |
| Left 2 | ENG | FOCUS declared without a routable function or handler, excluded from flags |
| Left 3 | INFO | Overview, session, aircraft, collector, systems, availability, capabilities, groups, bag probe and dump |
| Left 4 | HSI | Overview, HSI, navigation, CDI, waypoint, wind, status |
| Left 5 | RADIO | Overview, COM, NAV, XPDR, status |
| Left 6 | CHK | List, active, status, up, down, select, start, complete, skip, previous, reset |
| Left 7 | MAP | See navigation path below |
| Left 8 | SET | Up, down, select, back, inc, dec, validate, cancel |
| Left 9 | HW | Up, down, select, back, refresh |
| Right 1 | FUEL | Overview, tanks, flow, range, status |
| Right 2 | ELEC | Overview, sources, buses, status |
| Right 3 | HYD | Overview, circuits, status |
| Right 4 | GEAR | Overview, gear, brakes, status |
| Right 5 | AP | Overview, modes, targets, status |
| Right 6 | ENV | Overview, atmosphere, wind, weather, time, status |

Top 1 and 9 carry HOME and BACK. The HOME list excludes DIAG without a view and WX, a legacy shortcut to ENV retained on read. AP and ENV can be placed on free buttons in older profiles.

The positions in this table are defaults. MAP opens OVRLYS on L7, then MORE on L7, and offers THEME on L4 and VIEW on L6. [Layout Builder](mfd-layout-builder.md) allows these links to be moved independently in each context. The physical return from THEME or VIEW leads to MAIN, and from MORE to OVRLYS. The Launcher breadcrumb follows its own history.

## Windows and D1 validation

- Use a separate working copy and test profile. Check the face, chamfers, five light buttons and four intermediate buttons on each edge at several sizes. Hover over the targets and compare HIDs against the table. Do not confuse window scaling with physical pixels.
- Compare each HOME flag with the physical press, then return to HOME before each other module. Move MAP from L7 to bottom 9, verify L7 is freed, close and restart. Verify HOME and BACK remain reserved.
- Browse the sections in each row. Compare the five MAP menus and empty locations, test a custom FOLLOW assignment, verify the return, then remove the customization. Check that HUD flags remain absent. Compare results with hardware before modifying reference assignments.
