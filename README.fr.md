# MFDConnect

**MFD militaire et civil universel pour Microsoft Flight Simulator 2024**

Application Windows native · MFD WINWING / WINCTRL + D1 · Open source (MIT)

MFDConnect transforme des écrans multifonctions physiques compatibles en instruments de simulateur indépendants de l’avion. Il sert la conscience de la situation, avec des boutons physiques contextuels plutôt qu’une interaction tactile. Il n’émule pas l’avionique d’un avion particulier.

Version anglaise : [README.md](README.md). Historique : [CHANGELOG.md](CHANGELOG.md). Utilisation civile et FLIR : [guide d’avionique civile](docs/civil-avionics.fr.md).

## Ce que propose MFDConnect

- **Trois présentations natives du Launcher :** MFD, Tactical Kneeboard et Classic. Elles partagent les associations matérielles, la configuration d’affichage, les commandes de session et les préférences.
- **Mises à jour :** le Launcher consulte la release GitHub publique officielle, affiche un voyant inspiré du cockpit du F/A-18, et peut télécharger puis installer un setup plus récent après contrôle d’intégrité. Le téléchargement automatique et l’installation automatique restent désactivés tant que vous ne les activez pas.
- **Utilisation physique du MFD :** navigation OSB contextuelle, Layout / Key Bindings par écran, luminosité logicielle, préréglages jour/nuit et commandes matérielles dédiées.
- **Environnements MIL et CIV :** le sélecteur physique à trois positions choisit la présentation militaire ou civile. Le dernier environnement est mémorisé. Layout / Key Bindings conserve des affectations OSB MIL et CIV indépendantes.
- **HUD :** présentation tactique plein écran, alimentée par l’attitude, la vitesse, l’altitude et la navigation réelles du simulateur. En MIL, HUD → FLIR affiche une vue synthétique du relief en White Hot ou Black Hot.
- **PFD civil :** horizon, vitesse, altitude, vario, HSI GPS/NAV1, vision synthétique optionnelle et représentation des pistes, plus un picture-in-picture MAP ou TERR et le tracé du plan de vol chargé.
- **Carte mobile :** fonds vectoriels et satellite MapLibre, relief, vues 2D/inclinées, échelles indépendantes, FOLLOW/FREE/N UP, trace et symboles avion configurables.
- **Systèmes avion :** instruments ENGINE animés pour jet, turbopropulseur, piston et hélicoptère, avec vues MAIN/SYS et sélection moteur ; pages carburant, électrique, hydraulique, train et autres systèmes. En CIV, ENGINE, FUEL et HYD utilisent une présentation civile, avec carburant et fluide hydraulique animés.
- **Navigation et gestion du vol :** HSI, radio, pilote automatique, environnement, plan de vol EFB optionnel, pages civiles FPL et NEAREST, et checklists natives sur les avions compatibles.
- **Acquisition partagée :** une connexion SimConnect native C# x64 dessert des fenêtres MFD indépendantes. Une donnée absente ou non prise en charge reste explicitement indisponible.

## Captures

### Pages MFD

Exemples de l’affichage opérationnel natif. La zone noire supérieure de la capture D1 complète correspond à la partie masquée par le cadre physique.

| MAP | HUD |
| :---: | :---: |
| <img src="docs/assets/screenshots/page-map.webp" width="360" alt="Carte mobile avec aides à la navigation et trace de l’avion"> | <img src="docs/assets/screenshots/page-hud.webp" width="360" alt="HUD tactique en vol"> |
| Aides à la navigation, relief et suivi de l’avion | Informations de vol et d’attitude |

| ENGINE | RDR / TERR |
| :---: | :---: |
| <img src="docs/assets/screenshots/page-engine.webp" width="360" alt="Instruments moteur jet et représentation animée de la turbine"> | <img src="docs/assets/screenshots/page-rdr-terr.webp" width="360" alt="Visualisation du relief avant"> |
| Page MAIN moteur jet | Affichage du relief avant (pas un radar météo) |

### Trois présentations du Launcher

**MFD — association et routage des écrans**

![Association des écrans dans le Launcher MFD](docs/assets/screenshots/launcher-mfd-displays.webp)

**Tactical Kneeboard — Layout / Key Bindings**

![Affectations physiques dans le Tactical Kneeboard](docs/assets/screenshots/launcher-tactical-keybindings.webp)

**Classic — vue de configuration**

![Vue d’ensemble du Launcher Classic](docs/assets/screenshots/launcher-classic-overview.webp)

## Matériel de référence

<p align="center">
  <img src="src/MFDConnect.UI/Assets/Hardware/ddi-front.png" width="300" alt="Photographie de référence du matériel MFD">
</p>

Le périphérique de référence est un MFD WINWING / WINCTRL compatible avec l’écran USB D1. L’unité physique offre 44 boutons, un encodeur BRT, un axe et un sélecteur à trois positions. Windows expose le D1 en 768 × 1024 pixels ; l’instrument visible occupe un carré de 768 × 768 à partir de y = 256.

Les autres périphériques et simulateurs ne sont pas qualifiés actuellement. Voir le [guide matériel](docs/hardware.md) et le [mapping HID mesuré](docs/CARRIERACE-MFD-C-HID.md).

## Installation

Version actuelle : **2.0.0**

Windows x64 et Microsoft Flight Simulator 2024 sont requis pour l’usage normal avec le simulateur. L’installateur inclut les runtimes .NET et Windows App SDK, et vérifie Visual C++ x64 ainsi que WebView2 Evergreen. Un accès Internet est nécessaire pour les ressources cartographiques et le téléchargement des prérequis manquants.

1. Téléchargez l’installateur Windows depuis les [releases GitHub](https://github.com/Apch132/MFDconnect/releases) lorsqu’une release est disponible.
2. Lancez l’installation puis MFDConnect. L’installateur prend en charge la mise à niveau d’une installation 1.0.0 et est conçu pour conserver les profils et réglages dans `%LOCALAPPDATA%\MFDConnect`. Sauvegardez ce répertoire avant la mise à niveau.
3. Associez le matériel physique et le D1 dans le Launcher, configurez Layout / Key Bindings, puis démarrez la session MFD.
4. Utilisez le sélecteur latéral pour MIL ou CIV. Le centre conserve la page courante et restaure le dernier environnement après un redémarrage.
5. Pour FPL et CHK, installez le bridge Community optionnel depuis les réglages du Launcher, MSFS fermé, puis redémarrez le simulateur.

Voir [installation et mises à jour](tools/Installer/README.md) et [utilisation du Launcher](docs/launcher.md). L’installateur n’est pas signé. Aucun SDK de développement n’est requis pour les utilisateurs.

## Limitations connues

- WXR et MAP WX n’ont pas de source externe vérifiée de retours météo natifs ; ils affichent explicitement un état indisponible. TERR est une visualisation du relief, pas un radar météo.
- Le trafic natif et les installations de navigation régionales dépendent de la couverture et des données du simulateur. AIRSPC n’a pas de source d’acquisition implémentée.
- La disponibilité des checklists natives dépend de l’avion ; la synchronisation des checklists est unidirectionnelle.
- Les mesures systèmes individuelles dépendent des capacités de l’avion et du SDK. Aucune compatibilité universelle, aucun usage sur avion réel et aucune validation physique exhaustive multi-écrans ne sont revendiqués.
- Le SVS civil, le FLIR et le diagramme NEAREST dépendent des tuiles de relief externes et des données aéroportuaires exposées par MSFS 2024. Le relief est une aide d’affichage, pas un système d’évitement du terrain. La peinture des pistes est procédurale.
- Le FLIR est une représentation synthétique du relief, avec les palettes White Hot et Black Hot. Ce n’est pas une simulation thermique.
- Le profil vertical FPL civil utilise les altitudes planifiées lorsque le bridge Community les fournit. Le bridge livré avec cette version reste le paquet 1.0.0, protocole 2, et ne fournit pas les altitudes planifiées. Les altitudes terrain peuvent encore marquer le profil ; sinon la page indique que l’altitude planifiée est absente. Direct-to et l’activation de branche restent indisponibles, car le bridge EFB est en lecture seule.
- Les coupes carburant et hydraulique sont des représentations animées génériques, alimentées par les quantités disponibles et le mouvement de l’avion. Elles ne reproduisent pas la plomberie de chaque avion.
- La V1.0.0 a été qualifiée sur le PC de référence pour l’installation, la réinstallation et la désinstallation. La chaîne Launcher–NSIS a permis de réinstaller la 2.0.0 sur elle-même dans une VM Windows. Les prérequis sur Windows propre, la migration réelle 1.0.0 vers 2.0.0, le retour arrière et le téléchargement d’une release publique plus récente ne sont pas encore qualifiés de bout en bout.

## Compiler et contribuer

L’application est écrite en C# / .NET 10 avec WinUI 3 et Windows App SDK 2.4.0. MAP utilise WebView2 et MapLibre. Depuis un environnement de développement Windows x64 :

```powershell
dotnet restore src/MFDConnect.sln
dotnet build src/MFDConnect.sln -c Release -p:Platform=x64
dotnet test src/MFDConnect.sln -c Release -p:Platform=x64
dotnet run --project tools/LauncherChecks -c Release
dotnet run --project tools/TelemetryBench -c Release -- selftest
dotnet run --project src/MFDConnect.Launcher -c Release -p:Platform=x64 -r win-x64
```

La validation finale Windows Release x64 de la 2.0.0 a enregistré 1 914 tests automatisés réussis, zéro échec et une compilation sans erreur ni avertissement. LauncherChecks et TelemetryBench selftest ont réussi. Ces résultats ne remplacent pas les essais physiques avec le simulateur ni les tests de migration. Le [bridge EFB](docs/efb-bridge.md) optionnel a sa propre procédure de compilation SDK. Voir la [documentation technique](docs/README.md), le [guide de contribution](CONTRIBUTING.md) et la [politique de sécurité](SECURITY.md). Les recherches techniques sur les rapports HID, l’ABI SimConnect, le trafic, les installations de navigation et le radar météo sont conservées pour permettre à d’autres développeurs de reproduire les constatations. Les contributions vers une source météo native documentée sont bienvenues.

## Licence et indépendance

MFDConnect est sous licence [MIT](LICENSE) pour le contenu appartenant au projet. Les composants et illustrations tiers conservent leurs propres conditions ; voir les [notices tierces](THIRD-PARTY-NOTICES.md). La DLL SimConnect native est propriétaire et n’est pas couverte par MIT.

MFDConnect est un projet indépendant et non officiel, sans affiliation ni approbation de Microsoft, Asobo Studio, WINWING ou WINCTRL. Réservé à la simulation — pas à la navigation réelle ni aux opérations aériennes.

## Soutenir le projet

Si mon travail vous plaît, vous pouvez m’offrir une bière. Votre soutien est apprécié, jamais exigé.

[![Buy me a beer](https://img.shields.io/badge/Buy%20me%20a%20beer-Support-FFDD00?style=flat&logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/apch132)
