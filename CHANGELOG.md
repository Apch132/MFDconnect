# Changelog

## 2.0.0 — Civil Avionics & Synthetic Vision

- Added the civil VFR/IFR MFD environment.
- Added MIL/CIV switching from the physical MFD selector, with last-environment memory.
- Added independent MIL and CIV OSB assignments, edited from the CIV menu in Key Bindings.
- Added a civil Primary Flight Display with GPS/NAV1 HSI, SVS, landing-runway depiction, and MAP/TERR picture-in-picture including the loaded flight-plan route.
- Added civil FPL, with a vertical profile when planned altitudes or field elevations are available, and NEAREST with runway chart, length, field elevation, tower frequency and COM1 standby tune. The packaged Community bridge remains protocol 2 and does not supply planned altitudes.
- Added civil ENGINE, FUEL, HYD, SYS and PERF presentations. FUEL and HYD animate fluid from quantity and aircraft motion.
- Added synthetic MIL FLIR from HUD, with White Hot and Black Hot palettes, terrain and landing runways. FLIR is not a thermal simulation.
- Corrected HUD and FLIR roll continuity through ±180°, including inverted flight.
- Improved display stability and fluidity.
- Added automatic detection of new MFDConnect versions, an F/A-18-inspired update light in the three Launcher presentations, integrated download with progress and integrity check, and manual or automatic installation according to user preferences.

The 2.0.0 profile format retains 1.0.0 military assignments; back up settings before updating. An actual 1.0.0-to-2.0.0 installation migration has not yet been qualified end to end. See [README.md](README.md) and [docs/civil-avionics.md](docs/civil-avionics.md).

## 2.0.0 — Avionique civile et vision synthétique

- Ajout de l’environnement civil VFR/IFR dans le MFD.
- Basculement MIL/CIV par le sélecteur physique, avec mémorisation du dernier environnement.
- Affectations OSB MIL et CIV indépendantes, éditables depuis le menu CIV de Key Bindings.
- PFD civil avec HSI GPS/NAV1, SVS, représentation des pistes, et picture-in-picture MAP/TERR incluant le plan de vol chargé.
- Pages civiles FPL, avec profil vertical lorsque les altitudes planifiées ou les altitudes terrain sont disponibles, et NEAREST avec diagramme de pistes, longueur, altitude terrain, fréquence tour et réglage COM1 STBY. Le bridge Community livré reste en protocole 2 et ne fournit pas les altitudes planifiées.
- Présentations civiles ENGINE, FUEL, HYD, SYS et PERF. FUEL et HYD animent le fluide selon la quantité et le mouvement de l’avion.
- FLIR synthétique MIL depuis le HUD, palettes White Hot et Black Hot, relief et pistes. Le FLIR n’est pas une simulation thermique.
- Continuité du roulis HUD et FLIR au franchissement de ±180°, y compris en vol inversé.
- Amélioration de la stabilité et de la fluidité de l’affichage.
- Ajout de la détection automatique des nouvelles versions, d’un voyant de mise à jour inspiré du F/A-18 dans les trois présentations du Launcher, du téléchargement intégré avec progression et vérification d’intégrité, et de l’installation manuelle ou automatique selon les préférences.

Le format de profil 2.0.0 conserve les affectations militaires 1.0.0 ; sauvegardez les réglages avant la mise à jour. La migration réelle de l’installation 1.0.0 vers 2.0.0 n’a pas encore été qualifiée de bout en bout. Voir [README.fr.md](README.fr.md) et [docs/civil-avionics.fr.md](docs/civil-avionics.fr.md).

## 1.0.0 — First public release

- Native Launcher with MFD, Tactical Kneeboard and Classic presentations.
- Military MFD pages, tactical HUD, moving map, ENGINE and aircraft-system pages.
- Physical OSB navigation, Layout / Key Bindings and D1 display support.
- Optional EFB bridge for flight plan and native checklists on compatible aircraft.
