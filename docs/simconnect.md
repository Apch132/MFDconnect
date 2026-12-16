# SimConnect — native acquisition architecture

## Current transport

MFDConnect uses a single native C# x64 SimConnect connection shared by all runtime displays. `SimConnectTelemetryProvider` remains the provider facade, while `SimConnectNetSession` uses `NativeTransport` (P/Invoke against the native SimConnect.dll). The acquisition is not the former sequential managed GetAsync loop or the old push/pull fallback.

Source: `src/MFDConnect.SimConnect/Acquisition/`.

| Component | Responsibility |
| --- | --- |
| NativeTransport | Native SDK calls and ABI boundary |
| DispatchPump | Connection owner and message dispatch |
| BlockPlan | Ordered field definitions, cadence groups and indexed channels |
| NativeAcquisition | Registration, routing, received values, expiry and retry |
| RequestRegistry | Correlation of sent packet IDs with requests and errors |
| NativeTimes | Reception timestamps |
| NavaidAcquisition / TrafficScan | Optional demand-driven regional facilities and traffic |

## Wire contracts and scheduling

The initial Realtime, Fast and Surface blocks use visual-frame subscriptions; Environment uses SECOND. Other periodic catalogue definitions are grouped by functional family, cadence and wire type, in chunks of at most eight fields; slow groups use SECOND and other periodic groups use visual frames. Discovery fields are independent one-shot requests. Indexed definitions are expanded per channel. Text fields are fixed 256-byte fields; other fields occupy eight bytes in the plan. Consult BlockPlan and NativeTransport for exact ordering, units and sizes. Do not guess payload offsets or mix struct layouts.

The optional traffic and navaid work must not block or replace the primary acquisition. See [traffic investigation](traffic.md) and [facilities investigation](navaids.md).

## Publication and availability

The native session projects samples into the raw frame and shared telemetry ingress. The provider publishes shared snapshots; Core projects the aircraft state and instrument presentation. Consumers observe the same acquisition without starting one connection per display. Publication cadence is distinct from SDK reception and UI render cadence.

Aircraft changes, disconnects, stale fields and errors must remain observable. Preserve independent block freshness and reset generations; a missing optional field must not clear unrelated attitude data. Never invent zero as a valid replacement for missing telemetry. Use the [catalogue](telemetry-catalog.csv) and source definitions as the contract; the CSV is a reference snapshot, not an exhaustive live capability claim.

## Why this architecture was adopted

Earlier sequential scalar requests created long request/response cycles. Grouped requests reduced round trips but revealed ABI/type-layout and cross-block freshness problems. Later managed push experiments could return no realtime samples, causing the hybrid fallback to freeze or become contention-bound. The native decision bench showed that the SDK transport could receive substantially faster than the old application's effective publication rate. The present design isolates dispatch, receipt, publication and consumers rather than masking transport failures with another polling loop.

The December 2026 Windows baseline recorded approximately 20 fresh publications/s and P95 age around 16 ms. These are measured conditions, not universal promises for every aircraft or scene. See the [physical validation record](simconnect-physical.md) and [reproducible benchmark procedure](validation.md).

## Development and troubleshooting

Use the x64 SDK ABI when developing native bindings. `MFD_NATIVE_DLL` is a diagnostic override for an existing absolute x64 SDK library, not a requirement for normal installation. `MFDCONNECT_TELEMETRY=Fake` is a synthetic development mode, not a physical test. For a live test use the normal native provider.

```powershell
dotnet test tests/MFDConnect.SimConnect.Tests -c Release
dotnet run --project tools/TelemetryBench -c Release -- selftest
dotnet run --project tools/TelemetryBench -c Release -- validate short
```

The selftest includes historical failure gates; it does not measure live simulator performance. The short qualification needs MSFS and a comparable reference/profile to declare a measured pass. See [validation](validation.md).

Microsoft's [SimConnect SDK](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/) defines the native API. See [third-party notices](../THIRD-PARTY-NOTICES.md) for native DLL provenance and redistribution conditions.
