# Avionique civile et vision synthétique

MFDConnect 2.0.0 ajoute un environnement civil VFR/IFR à côté de la présentation militaire existante. Les pages militaires, la carte mobile, le HUD, la mécanique ENGINE et le mapping physique restent disponibles. Ce guide décrit le comportement publié. Une donnée simulateur absente reste indisponible.

## Choisir MIL ou CIV

Utilisez le sélecteur physique à trois positions du MFD :

| Sélecteur | HID | Résultat |
| --- | --- | --- |
| Bas | 45 | Environnement civil, PFD civil |
| Centre | 46 | La page courante est conservée |
| Haut | 47 | Environnement militaire, HOME militaire |

Le dernier environnement est mémorisé. Si le sélecteur est au centre au démarrage, MFDConnect restaure cet environnement, ou MIL s’il n’en existe aucun. Les réglages du Launcher permettent de laisser les écrans indépendants ou de synchroniser MIL/CIV entre les écrans connectés.

## Affectations OSB civiles

Ouvrez Layout / Key Bindings et choisissez **CIV**. Les affectations civiles et militaires sont enregistrées séparément dans le même profil. Modifier un environnement ne réécrit pas l’autre.

Touches civiles par défaut sur HOME, déplaçables ensuite :

- MAP, FPL, NRST, RADIO, AP
- ENG, SYS, CHK, RDR
- PiP, SVS, RNG −, RNG +

SYS civil ouvre ELEC, HYD, GEAR et FUEL. ENG civil ouvre FUEL et PERF. Le format de profil conserve les affectations militaires 1.0.0 ; les affectations civiles sont stockées à côté. Sauvegardez les profils avant la mise à niveau.

## PFD civil

En CIV, HOME est un Primary Flight Display :

- Attitude, vitesse indiquée, altitude, vario, cap et calage altimétrique
- Annonces pilote automatique et directeur de vol lorsque ces valeurs sont disponibles
- Vent, vitesse sol et prochain point
- Un HSI avec guidage GPS ou NAV1 lorsque le simulateur fournit cette source
- SVS activable ou non
- PiP en OFF, MAP ou TERR, avec une portée de 1,25 à 10 NM
- Le tracé du plan de vol chargé sur la carte PiP

La vision synthétique dessine le relief externe et, lorsque les données aéroportuaires sont disponibles, les pistes d’atterrissage en perspective. C’est une aide d’affichage. Ce n’est ni un système d’évitement du relief ni un moyen de navigation.

Le roulis reste continu au passage de ±180°, y compris en vol inversé.

## FPL

La page FPL civile liste les points du plan de vol chargé, la route, la distance de branche et l’heure estimée lorsque la vitesse sol est disponible. PROC affiche les noms de procédure connus sans charger une procédure.

Le profil vertical est dessiné lorsque des altitudes planifiées ou des altitudes terrain sont disponibles. Le bridge Community livré avec la 2.0.0 reste le paquet 1.0.0, protocole 2. Il fournit le plan de vol et ne fournit pas les altitudes planifiées. Dans ce cas, le profil peut encore marquer les altitudes terrain, et la page indique que l’altitude planifiée est absente lorsqu’aucune hauteur utilisable n’est disponible. Direct-to et l’activation de branche restent indisponibles, car le bridge EFB est en lecture seule.

## NEAREST

NEAREST liste les aérodromes proches à partir des données Facilities du simulateur, avec relèvement vrai et distance. L’aérodrome sélectionné présente :

- Un diagramme de pistes nord en haut, avec orientation, famille de revêtement, marquages simplifiés et identifiants lorsque la géométrie est disponible
- La piste identifiée la plus longue et sa longueur
- L’altitude du terrain
- La fréquence tour lorsqu’un canal tour valide est présent

TUNE copie cette fréquence tour dans COM1 STBY. La confirmation n’apparaît qu’après le retour de la fréquence standby correspondante. Une fréquence CTAF ou UNICOM n’est pas substituée à une tour absente. La couverture des aérodromes dépend de MSFS 2024.

## Pages systèmes civiles

- ENGINE utilise une présentation civile des instruments tout en conservant les familles moteur et les données existantes.
- FUEL affiche une coupe de réservoir animée. Le fluide réagit à la quantité indiquée, à l’attitude, aux accélérations et aux indices de turbulence déduits du mouvement de l’avion.
- HYD utilise le même type de présentation fluide animée pour la quantité hydraulique.
- SYS résume batterie, bus principal, générateur, carburant, pompe hydraulique, levier de train et frein de parc.
- PERF affiche l’autonomie, la distance estimée, la vitesse sol et la vitesse vraie.

Ces pages utilisent les valeurs exposées par l’avion et le SDK. Elles n’inventent pas une mesure absente. Les vues fluides sont des représentations génériques, pas un modèle des réservoirs ou de la plomberie de chaque avion.

## FLIR synthétique

En MIL, ouvrez HUD, puis FLIR. Les modes sont OFF, White Hot (WHOT) et Black Hot (BHOT).

Le FLIR est une représentation synthétique du relief. Il dessine le terrain et, lorsqu’elles sont disponibles, les pistes d’atterrissage avec une palette chaud/froid. Ce n’est pas une simulation thermique du monde extérieur, ni un capteur certifié.

## Limites des données

Les pages civiles dépendent des informations exposées par MSFS 2024, du bridge EFB optionnel et des tuiles de relief externes. Le détail d’un aérodrome peut arriver après la liste. Les tuiles de relief peuvent manquer ou rester grossières. Une valeur non prise en charge ou périmée est affichée comme indisponible.

## Notes d’implémentation pour les contributeurs

Le PFD, FPL, NEAREST et les vues systèmes utilisent WinUI natif. La page MAP principale conserve MapLibre/WebView2. Le tracé PiP partage la source du plan de vol et la projection cartographique, découpe les segments dans la zone circulaire et conserve le HSI au premier plan. La clé persistée `Waypoints` et la fonction `civil.wpt` préservent les affectations existantes malgré le remplacement de WPT par NEAREST dans l’interface civile.

Les détails aéroportuaires utilisent le service Facilities natif SimConnect : liste régionale EX1 et requête standard de détail, cache commun lié à la session, résultats partiels et expiration explicites. La même géométrie de piste validée alimente SVS, FLIR synthétique et le cadran orienté nord. Le rendu utilise la géométrie disponible, un raccord local au relief et son occultation ; les marquages sont procéduraux. Le probe ABI `tools/NavaidProbe/abi.cpp` permet de reproduire les contrôles de structures avec le SDK installé.
