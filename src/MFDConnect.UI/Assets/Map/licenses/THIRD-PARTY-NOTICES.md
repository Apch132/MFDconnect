# Aircraft artwork notices

MFDConnect code remains MIT. The following icon artwork has its own license.

## Pinhead Map Icons (embedded fallbacks)
- Author/project: Wayside Mapping, Pinhead.
- Source: https://github.com/waysidemapping/pinhead/tree/11abf1206e721435b57e99f809601d40650e0a87
- License: CC0-1.0 Universal, full text in Pinhead-CC0-1.0.txt.
- Files: icons/f22_raptor_fighter_jet.svg, icons/plane_up.svg, icons/propeller_plane.svg, icons/quadcopter_drone.svg.
- SVGs embedded as data URIs in aircraft-library.js; runtime crops and tints rendered images.

## AircraftShapesSVG (optional separate user-installed data)
- Author/project: RexKramer1, AircraftShapesSVG. Upstream README credits amnesica, tar1090, dump1090 and contributors.
- Source: https://github.com/RexKramer1/AircraftShapesSVG/tree/0743718760c42a5e91801adc053b5b828a434a5e
- License: GPL-3.0 (per upstream LICENSE; individual SVG metadata also retained).
- Not included in the repository/default distribution. Installer downloads the pinned source archive and preserves original SVGs, README and complete GPL license in aircraft-pack/.
- pack.js is a lossless base64 representation of source SVGs; rendered variants are cropped and tinted at runtime. If redistributing the optional pack, retain its source, license, attribution and satisfy GPL obligations. Do not assume a combined distribution is automatically exempt.

Wingspan is not bundled or used in this implementation.
