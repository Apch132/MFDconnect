# CarrierAce MFD C — HID mapping (validated)

Synthetic public reference for the WinWing / WINCTRL **CarrierAce MFD C** input report.
Derived from physical validation (005.2–005.5). Investigation artefacts under `artifacts/` are **not** versioned.

## Device identity

| Signal | Value | Status |
| ------ | ----- | ------ |
| Manufacturer | `Winwing` | Measured |
| Product | `WINCTRL CarrierAce MFD C` | Measured |
| VID | `0x4098` | Measured |
| PID | `0xBEE0` | Measured (MFD C) |
| Input / output report length | `14` | Measured |
| HID interfaces | `1` | Measured |

## Report ID `0x01` (input)

| Bytes | Content |
| ----- | ------- |
| `[0]` | Report ID = `0x01` |
| `[1..7]` | 50 button bits (HID usages **1..50**) + 6 pad bits |
| `[8..9]` | `uint16` LE — HID **Slider** usage, logical `0..65535` |
| `[10..13]` | Constant pad |

Report ID `0x02` (vendor) is ignored by `CarrierAceParser` for **input**. Host may use output `0x02` for panel brightness / heartbeat (ecosystem convention) — out of scope for the input parser.

Idle sample (switch mid, unknown slider mid-scale):

```text
01 00 00 00 00 00 20 00 00 80 00 00 00 00
```

## Validated control mapping

### 44 push-buttons → `CarrierAceButton`

| Group | Physical order | HID usages |
| ----- | -------------- | ---------- |
| Left | top → bottom | 1..9 |
| Bottom | left → right | 12..20 |
| Right | top → bottom | 31..23 (descending) |
| Top | left → right | 42..34 (descending) |
| Rockers | GAIN up/down · CONT up/down · SYM up/down · DAY · NGT | 10/11 · **22/21** · 33/32 · 43 · 44 |

Note: CONT up/down HID order is **22 / 21** (parser correct). Do not “fix” the illustration if labels look swapped.

### Side switch (3 positions)

| Physical | HID | `SwitchLogicalPosition` |
| -------- | --- | ----------------------- |
| Bas | 45 | `Position1` |
| Centre | 46 | `Position2` (idle) |
| Haut | 47 | `Position3` |

Mutually exclusive bits. Ambiguous combinations → `Unknown`.

### BRT encoder (incremental — not an axis)

| Physical | HID | Model / event |
| -------- | --- | ------------- |
| Push | **48** | `BrightnessButtonPressed` · `ButtonPressed` / `ButtonReleased` |
| Counter-clockwise detent | **49** | Pulse · rising edge → `EncoderSteppedEvent` (`CounterClockwise`) |
| Clockwise detent | **50** | Pulse · rising edge → `EncoderSteppedEvent` (`Clockwise`) |

**Pulse semantics (validated):** each detent drives the bit high briefly (~30 ms) then returns to idle.  
Product rule:

- emit **one** step on **rising** edge only  
- **no** event while held high  
- **no** event on falling edge  
- a new rising edge → a new step  

Control ids: `carrierace.brt.press` · `carrierace.brt.ccw` · `carrierace.brt.cw`.

### Unknown 16-bit field (bytes 8..9)

| Observation | Detail |
| ----------- | ------ |
| Resting value | **32768** (`0x8000`) — stable |
| BRT wheel | **Does not** change this field |
| Product exposure | Kept as `SliderNormalized` (0→1) for diagnostics / descriptor fidelity only |
| User control | **Not** mapped as the BRT encoder; **no** encoder events from this field |

Function of this HID Slider usage remains **unknown**. Do not invent a brightness-axis binding from it.

## Software contract

```text
HID report 0x01
    → CarrierAceParser
    → CarrierAceState  (44 buttons · side switch · BRT levels · unknown slider field)
    → CarrierAceStateDiffer  (rising-edge encoder steps · press/release)
    → HardwareInputEvent
```

| Type | Project |
| ---- | ------- |
| `CarrierAceParser` | Hardware |
| `CarrierAceState` / `CarrierAceButton` / `EncoderDirection` | Shared |
| `CarrierAceStateDiffer` / `EncoderSteppedEvent` handling | Core |

## Validation method (summary)

1. Descriptor + idle capture (005.2)  
2. Guided press of all 44 buttons + switch + BRT push (005.4)  
3. Timed journal of `0x01`/`0x02` during slow / fast / continuous BRT rotation (005.5) — confirmed HID49/50 pulses, slider frozen  

Lab runners, raw logs, and investigation reports stay under gitignored `artifacts/`.

## Still unknown / out of scope here

- Continuous HID read loop / hot-plug session policy  
- Function → command binding catalogue for BRT  
- Exact host output `0x02` brightness protocol for this PID  
- Meaning of the mid-scale Slider field beyond “present in descriptor, idle 32768”

## See also

- Architecture: [`hardware.md`](hardware.md)  
- Technical documentation: [`README.md`](README.md)
