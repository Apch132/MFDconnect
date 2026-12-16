# Hardware — HID mapping and implementation

Reference WINWING / WINCTRL MFD + D1. The measurements, report format, parser behavior and discovery decisions below are retained for developers and other hardware-integration projects. The full hardware provides 44 buttons, a BRT encoder, an axis and a three-position switch. See the [independently measured CarrierAce mapping](CARRIERACE-MFD-C-HID.md), [physical controls](physical-controls.md) and [OSB layout](osb-layout.md). Historical report captures describe the tested hardware revision, not every firmware version.

## Target hardware (known)

| Signal | Value | Confidence |
| ------ | ----- | ---------- |
| Product family | WinWing / WINCTRL MFD + USB D1 screen | Product intent |
| Buttons | **44** | Physical layout validated |
| BRT encoder | **1** (push + CW/CCW pulses) | Measured 005.5 |
| Unknown Slider field | **1** `uint16` @ bytes[8..9] (not BRT) | Measured 005.4–005.5 |
| 3-position switch | **1** (side) | Measured 005.2 / 005.4 |
| Top / bottom rows | 9 + 9 | Layout known |
| Left / right columns | 9 + 9 | Layout known |
| Side rockers | GAIN · CONT · SYM · DAY/NGT | Mapped 005.2 |

Frozen HID mapping (public): [`docs/CARRIERACE-MFD-C-HID.md`](CARRIERACE-MFD-C-HID.md).

### Measured on this workstation (005.1–005.5)

| Signal | Observed value | Notes |
| ------ | -------------- | ----- |
| Manufacturer string | `Winwing` | From HidSharp / Windows |
| Product string (MFD) | `WINCTRL CarrierAce MFD C` | One physical MFD present |
| VID | `0x4098` | Observed |
| PID (MFD C) | `0xBEE0` | Specific to CarrierAce MFD C |
| Serial (MFD C) | present (unique string) | High-confidence identity when paired with VID/PID |
| Input report length | `14` | Includes Report ID byte |
| Output report length | `14` | Vendor Report ID `0x02` (brightness / heartbeat) |
| HID interfaces (MFD C) | **1** observed path | No silent merge with other WinWing devices |
| BRT wheel | HID **49** CCW · HID **50** CW pulses · HID **48** push | Not the Slider field |

## Separation (mandatory)

```text
ObservedHardwareDevice     ≠ HardwareTargetConfiguration
HardwareSnapshot           ≠ HardwareInputEvent
CarrierAceState            ≠ raw HID report
PhysicalButton / Axis / Switch  ≠ application function
ResolvedFunctionCommand    ≠ executed avionics action
HardwareRuntimeDevice      ≠ persisted association
```

## Flow (005.3 → 009.2)

```text
Windows HID (HidSharp)
        ↓
Hardware Discovery Adapter (enumeration / identity)
        ↓
IHardwareInputReaderHost  (one reader per PhysicalMfd)
        ↓
IHidReportStream (continuous non-blocking read)
        ↓
CarrierAceParser  (MFDConnect.Hardware.Parsing)
        ↓
CarrierAceState   (MFDConnect.Shared — official contract)
        ↓
CarrierAceStateDiffer (MFDConnect.Core — press/release · switch · axis · rising-edge BRT)
        ↓
IHardwareInputBus.Publish
        ↓
IPhysicalInputAdapter → PhysicalInputId
        ↓
IKeymapRuntimeCatalog → FunctionId
        ↓
MfdOsbNavigationBridge / BuilderNavigationDispatcher → IMfdNavigationService
```

**Rule:** no UI, Renderer, Bindings, or SimConnect layer may decode HID report bytes. Only `CarrierAceParser` turns reports into `CarrierAceState`.

**Keymap / Layout (013.6 FROZEN):** user configuration is `MfdLayoutDefinition` → projected `KeymapDefinition` Runtime. See [`docs/keymap-builder.md`](keymap-builder.md).  
During a learn-by-press session (Layout), the Runtime bridge is **disarmed**: the captured input is consumed without MFD dispatch.

## Layer responsibilities

| Project | Owns | Must not |
| ------- | ---- | -------- |
| **Shared** | Contracts, DTOs, `CarrierAceState`, `CarrierAceButton` | HID SDK, report offsets |
| **Core** | Classification, target resolution, axis/switch helpers, bindings | HID SDK, UI |
| **Hardware** | HidSharp adapter, discovery, **CarrierAceParser** | UI, SimConnect, renderer, business rules |
| **UI** | Launcher Hardware page projections · runtime HARDWARE observation page (010.4) | Direct HID / report parsing |
| **Launcher** | DI composition | Business decisions inside adapters |

**010.4 / 010.5 split:** the Launcher Hardware page configures association / discovery / targets. The runtime MFD **HARDWARE** page (`MfdPageKey.Hardware`) only observes connection, D1, live inputs, and diagnostics — never edits mapping, profiles, or display placement. Keyboard / mouse remain `IrrelevantHid` (not simulation hardware). See [`docs/mfd-pages.md`](mfd-pages.md). Module **010** is frozen (`0.10.5`).

## Official parser (005.3) + BRT encoder (005.6)

| Type | Location | Role |
| ---- | -------- | ---- |
| `CarrierAceParser` | `MFDConnect.Hardware.Parsing` | Report ID `0x01` → `CarrierAceState` |
| `CarrierAceParseResult` / `CarrierAceParseStatus` | same | Success / Ignored (RID `0x02`) / Rejected |
| `CarrierAceState` | `MFDConnect.Shared` | 44 buttons · unknown slider field · side switch · BRT levels |
| `CarrierAceButton` | `MFDConnect.Shared` | Stable functional button IDs |
| `CarrierAceStateDiffer` | `MFDConnect.Core.Hardware` | Snapshot diff → press/release / encoder steps |
| `EncoderSteppedEvent` | `MFDConnect.Shared` | One detent (rising edge only) |

### Report ID `0x01` layout (frozen)

| Bytes | Content |
| ----- | ------- |
| `[0]` | Report ID = `0x01` |
| `[1..7]` | 50 button bits (HID usages 1..50) + 6 pad bits |
| `[8..9]` | Unknown Slider `uint16` LE, logical `0..65535` (**not** BRT) |
| `[10..13]` | Constant pad |

### Functional mapping (44 buttons)

| Group | Physical order | HID usages |
| ----- | -------------- | ---------- |
| Left | top → bottom | 1..9 |
| Bottom | left → right | 12..20 |
| Right | top → bottom | 31..23 (descending) |
| Top | left → right | 42..34 (descending) |
| Rockers | GAIN up/down · CONT up/down · SYM up/down · DAY · NGT | 10/11 · 22/21 · 33/32 · 43 · 44 |

### Switch / BRT / unknown field

| Control | Representation | Logical API |
| ------- | -------------- | ----------- |
| Side switch | Mutually exclusive HID 45 / 46 / 47 | `SwitchLogicalPosition` Position1 / 2 / 3 |
| BRT push | HID 48 held | `BrightnessButtonPressed` → press/release events |
| BRT CCW / CW | HID 49 / 50 pulses | Rising edge → `EncoderSteppedEvent` |
| Unknown Slider | LE16 @ `[8..9]` | `SliderNormalized` → `AxisChangedEvent` (jitter-filtered, 009.2) |

Idle observed: HID 46 on, slider raw `32768`, BRT idle.

Report ID `0x02` (vendor) is **Ignored** by the parser (not Rejected).

## Live HID reader (009.2)

| Type | Location | Role |
| ---- | -------- | ---- |
| `IHardwareInputReader` | Shared contract | Per-device continuous reader |
| `CarrierAceHardwareInputReader` | `MFDConnect.Hardware.Input` | Open / read / parse / differ / raise events |
| `IHardwareInputReaderHost` | Shared contract | Multi-device coordinator → bus |
| `HardwareInputReaderHost` | `MFDConnect.Hardware.Input` | Discover PhysicalMfd · Start/Stop · hot-plug reconcile |
| `IHidReportStream` / `HidSharpReportStreamFactory` | same | Non-blocking HID I/O (testable) |

Launcher starts the host at app launch and stops it on main-window close. Pages and ViewModels never open HID.

Full public mapping: [`CARRIERACE-MFD-C-HID.md`](CARRIERACE-MFD-C-HID.md).

## HID library choice (005.1)

| Option | Verdict |
| ------ | ------- |
| **HidSharp 2.6.4** (Apache-2.0) | **Selected** |
| HidLibrary | Rejected |
| Raw Win32 P/Invoke only | Rejected for discovery |
| Multiple HID libs | Forbidden — single adapter only |

## Identity

`HardwareDeviceIdentity` is **composite**. Never persist a native handle. Never use enumeration order or friendly name alone.

Resolution confidence (highest first):

1. VID+PID+serial → `LogicalId` `hid:{VID}:{PID}:sn:{serial}` · `PersistenceKey` `vidpid-serial:…`
2. VID+PID+interface+path fingerprint
3. Full device path fingerprint
4. Soft fallback fingerprint (documented last resort)

## Classification

| Level | Meaning |
| ----- | ------- |
| Confirmed | Strong multi-signal proof — **never emitted without measured multi-signal evidence beyond profile match** |
| PhysicalMfd | Supported physical MFD unit (CarrierAce MFD C today via VID `0x4098` + PID `0xBEE0`, or full CarrierAce+MFD name tokens when VID/PID unavailable) |
| SimulationPeripheral | Throttle / stick / rudder / other sim gear (e.g. WinWing Orion) — visible, **never** an MFD auto-association candidate |
| IrrelevantHid | Generic HID unrelated to flight-sim — **hidden** from the primary Hardware list |
| Unsupported | Absent / unsuitable |

**008.6C:** WinWing / WINCTRL / VID `0x4098` alone must **not** produce PhysicalMfd. Only explicit CarrierAce MFD C profile match does.

## Association order

1. Persisted stable identity (`ExternalId`)
2. Manual association
3. Unique Confirmed
4. Unique PhysicalMfd **physical unit** (008.6B/C: collapse HID interfaces by VID+PID[+serial]; prefer CarrierAce `0x4098`/`0xBEE0` + input length 14)
5. Refuse on ambiguity across **distinct physical units** (never “first interface”)
6. SimulationPeripheral never increases MFD candidate count and never receives an MFD HardwareTargetId via auto-assoc

## Smoke checklist

**Without MFD:** Launcher starts · Hardware page shows other HID or empty · Refresh · no blocking error.

**With MFD:** CarrierAce MFD C appears under PhysicalMfd · VID/PID/serial/path/report lengths · Orion throttle/stick/rudder as SimulationPeripheral · irrelevant HID masked · parser unit tests cover RID 0x01 decode without live device.

### Keymap Runtime bridge (013.2) — hardware

Build does **not** require a live MFD. For physical validation:

1. Start a Runtime session from the Launcher (registers navigation endpoints).
2. Press a mapped OSB (default: Left1 → HUD via Keymap).
3. In Launcher Diagnostics (`KeymapBridge`): confirm `LastPhysicalInputId`, resolved `FunctionId`, `LastDispatchStatus=Dispatched`, and the MFD page actually changed.
4. Release must not double-dispatch; axis/switch update diagnostics only when unbound.
5. Fake path: `FakeCarrierAceHidEventFactory.CreateCatalogueSmokeEvents()` covers all 49 V1 inputs without hardware.
