# SimConnect — physical validation record

## Native C# x64 baseline (December 2026)

The native acquisition replaced the historical managed push/pull architecture. On the Windows decision bench, two runs on the 12 December baseline measured 19.86 and 19.94 fresh sequences per second; P95 age was 16.7 and 16.4 ms respectively. The three-consumer topology was exercised. The measured result applies to that build and test scene; it is not a guarantee of fixed simulator FPS or universal field support.

The final Release x64 automated suite passed 1,720 tests on the reference development PC. The local installer and live SimConnect startup, Launcher and MFD operation, FPL and CHK on compatible aircraft were tested. Automated tests and these checks do not establish exhaustive aircraft, multi-device or endurance coverage.

## Reproduce the measurements

Follow the [validation guide](validation.md) for profiles, comparable references, short and endurance measurements, per-channel results, message correlation, latency and consumer counts. Do not compare unlike scenes or treat a successful synthetic test as physical validation.

Check startup before and after MSFS, pause and resume, disconnect/reconnect, aircraft change, stopping and restarting the session, stale/unavailable fields and multiple consumers. Record only the scenarios actually executed. Physical D1 geometry and HUD signs must be checked on the actual display.

The old 0.6.8 and 0.16.3.x smoke results used a different transport and are not the current release acceptance record.
