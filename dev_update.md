# MFDConnect — Development updates

A journal following the progress of MFDConnect towards its first public release.

[Back to the project overview](README.md)

---

## 12/12/26 — A major step forward

After a period of slower development, work on MFDConnect has resumed with substantial progress. The original vision remains unchanged: a universal, tactical MFD for Microsoft Flight Simulator 2024, designed around physical cockpit controls.

### A stronger technical foundation

One of the biggest challenges during earlier development was obtaining consistent and responsive aircraft data. Although many features were already functional, occasional freezes and incomplete system information prevented the project from delivering the experience intended for V1.

The simulator data acquisition layer has now been extensively rebuilt. Initial flight tests show a significant improvement in responsiveness, continuity and the availability of aircraft system information.

During short development benchmarks, the rate of fresh flight data delivered to the application increased from just over two updates per second to approximately 20. Tests with multiple simultaneous display consumers were also encouraging, with no unexpected disconnections or distribution losses during those sessions.

The first in-simulator application test following this work was very positive. Longer sessions and broader aircraft testing are still required before the new foundation can be considered fully validated.

### Aircraft systems and MFD interfaces

Work has also progressed on the presentation of aircraft systems, including fuel, electrical, hydraulic, landing gear and flight control information.

The objective remains to present aircraft information through clear, readable instruments and system diagrams rather than conventional desktop dashboards. Only data actually available from the simulator should be displayed.

The existing HUD remains a reference for the project, while other MFD pages continue to evolve. The hardware-first approach remains central to every design decision.

### What comes next

With the new technical foundation in place, the next development priorities are:

- Further reliability and endurance testing across different aircraft.
- Refinement of MFD pages and physical button navigation.
- Improvements to the configuration application and overall user experience.
- Continued validation on the WINCTRL / WinWing MFD + D1 hardware.
- Stabilization and preparation for the first public release.

### Project status

**MFDConnect is still in active development, and the recent progress represents an important milestone on the road to V1.**

The project is not yet available for download. There is no announced release date: the priority is to deliver a reliable, coherent experience rather than rush the first release.

More development updates will be shared here as the project progresses.
