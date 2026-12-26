# Ground bounce : la capacité, plusieurs capaciteurs, les règles de V1 et le front en trop

Recherche pour le ticket [#95](https://github.com/ciN-6/electronic/issues/95), faite le 2026-12-26. Elle prolonge [`parasites-1mhz.md`](parasites-1mhz.md), sans le refaire.

Chaque nombre est marqué **publié** (lu dans un document d'un fabricant, liste sous [Sources](#sources), citée `[n]`), **dérivé** (calculé à partir de nombres publiés ou du modèle) ou **estimé** (hypothèse de ce document ou de la note précédente). Les nombres de V1 sont des **valeurs lues dans son code**. Rien n'a été mesuré sur du matériel. Les erreurs données plus bas sont des écarts avec le modèle, pas avec la réalité.

## Résumé

- **Capacité** : à 10 pF, presque rien ne change. Entre 100 pF et 4,7 nF, le saut descend. À partir de **10 nF**, il reste à 0,04 V près celui de 0,1 µF. Au-delà, seule la distance compte.
- **Plusieurs capaciteurs** d'au moins 10 nF : leurs inductances s'ajoutent en parallèle. La formule retrouve le modèle à 0,02 V près. Les 20 nH de la puce restent : à 8 sorties et 8 ns, quatre capaciteurs à 1 cm donnent encore 0,32 V.
- **V1** ne calcule pas le saut : il lit une table de la distance (0,36 à 1,09 V avec capaciteur, 1,9 V sans). La fausse impulsion frappe à partir de 1,5 V, donc seulement sans capaciteur à 5 cm ou moins.
- **V2** : avec « 1, indéfini, 1 ne fait aucun front », un fil ne fait un front en trop que si la source a **25 Ω au plus** (seuil à mi-course) ou **15 Ω au plus** (seuils CMOS actuels de V2). À 50 ou 70 Ω : **jamais**, jusqu'à 3 m. V1 y arrivait parce qu'il frappe dès que le signal passe sous 4,6 V, sans exiger le niveau 0.

## 1. Le saut de masse selon la capacité

### Modèle (estimé)

Le même que `parasites-1mhz.md` §5 : N sorties de 50 Ω et 15 pF, 20 nH dans les broches VCC et GND, la masse porte la moitié de la tension. On ajoute deux chemins **en parallèle** au-delà des broches :

- le capaciteur : C, en série avec 10 nH + 1 nH/mm × d, et 0,1 Ω ;
- l'alimentation, supposée parfaite au bout : 1 nH/mm × D, et 0,5 Ω. **D = 30 cm** partout ci-dessous.

Les résistances de 0,1 et 0,5 Ω sont estimées. La note précédente comptait le capaciteur seul, sans le chemin de l'alimentation en parallèle. L'écart est nul à 0 mm et ne dépasse pas 0,1 V jusqu'à 5 cm. À 20 cm il atteint 0,25 V (1,48 au lieu de 1,73 V à 8 ns).

### Saut en volts (dérivé du modèle)

**Front de 3 ns**

| C | 1 s., 0 mm | 1 s., 50 mm | 1 s., 200 mm | 4 s., 0 | 4 s., 50 | 4 s., 200 | 8 s., 0 | 8 s., 10 | 8 s., 25 | 8 s., 50 | 8 s., 100 | 8 s., 200 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 0 | 1,35 | 1,35 | 1,35 | 2,05 | 2,05 | 2,05 | 2,27 | 2,27 | 2,27 | 2,27 | 2,27 | 2,27 |
| 10 pF | 1,11 | 1,05 | 1,10 | 1,85 | 1,74 | 1,81 | 2,13 | 2,13 | 2,10 | 2,06 | 2,05 | 2,09 |
| 100 pF | 0,30 | 0,43 | 0,79 | 0,89 | 1,11 | 1,62 | 1,27 | 1,32 | 1,47 | 1,66 | 1,85 | 2,02 |
| 470 pF | 0,23 | 0,48 | 0,90 | 0,62 | 1,07 | 1,60 | 0,98 | 1,15 | 1,36 | 1,60 | 1,83 | 2,01 |
| 1 nF | 0,23 | 0,52 | 0,92 | 0,66 | 1,15 | 1,60 | 0,97 | 1,14 | 1,35 | 1,59 | 1,83 | 2,01 |
| 4,7 nF | 0,23 | 0,54 | 0,94 | 0,79 | 1,26 | 1,60 | 1,12 | 1,25 | 1,39 | 1,58 | 1,82 | 2,01 |
| 10 nF | 0,23 | 0,54 | 0,94 | 0,81 | 1,27 | 1,60 | 1,16 | 1,29 | 1,43 | 1,58 | 1,82 | 2,01 |
| 0,1 µF à 10 µF | 0,24 | 0,55 | 0,94 | 0,83 | 1,29 | 1,60 | 1,20 | 1,33 | 1,46 | 1,59 | 1,82 | 2,01 |

**Front de 8 ns**

| C | 1 s., 0 mm | 1 s., 50 mm | 1 s., 200 mm | 4 s., 0 | 4 s., 50 | 4 s., 200 | 8 s., 0 | 8 s., 10 | 8 s., 25 | 8 s., 50 | 8 s., 100 | 8 s., 200 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 0 | 0,54 | 0,54 | 0,54 | 1,53 | 1,53 | 1,53 | 1,83 | 1,83 | 1,83 | 1,83 | 1,83 | 1,83 |
| 10 pF | 0,65 | 0,64 | 0,53 | 1,44 | 1,43 | 1,42 | 1,75 | 1,76 | 1,76 | 1,75 | 1,78 | 1,74 |
| 100 pF | 0,27 | 0,21 | 0,26 | 0,80 | 0,67 | 0,84 | 1,18 | 1,19 | 1,17 | 1,05 | 1,33 | 1,40 |
| 470 pF | 0,09 | 0,16 | 0,26 | 0,27 | 0,40 | 0,85 | 0,46 | 0,49 | 0,58 | 0,70 | 0,85 | 1,15 |
| 1 nF | 0,09 | 0,16 | 0,26 | 0,23 | 0,40 | 0,93 | 0,36 | 0,43 | 0,56 | 0,72 | 1,01 | 1,31 |
| 4,7 nF | 0,09 | 0,16 | 0,26 | 0,23 | 0,42 | 0,99 | 0,36 | 0,44 | 0,66 | 0,92 | 1,20 | 1,44 |
| 10 nF | 0,09 | 0,16 | 0,26 | 0,23 | 0,43 | 1,00 | 0,36 | 0,48 | 0,70 | 0,95 | 1,22 | 1,46 |
| 0,1 µF à 10 µF | 0,09 | 0,16 | 0,26 | 0,23 | 0,44 | 1,00 | 0,36 | 0,51 | 0,73 | 0,98 | 1,25 | 1,47 |

(« s. » = sorties. Le script donne aussi les colonnes non montrées.)

### Ce qu'on y lit

- La charge à fournir vaut N × 15 pF × 5 V, soit 0,6 nC pour 8 sorties (dérivé). Un capaciteur de 100 pF n'en contient pas assez : il ne fait qu'une partie du travail.
- TI calcule de son côté, pour 8 sorties, 750 mA, 4 ns et 0,1 V de chute, un minimum de 0,030 µF, et conseille 0,047 µF ou plus [1] (publié). C'est le même ordre que le palier du modèle.
- **La courbe n'est pas toujours monotone.** Entre 470 pF et 4,7 nF, le modèle donne parfois moins qu'à 0,1 µF (0,56 contre 0,73 V à 2,5 cm, 8 ns) : le capaciteur et son inductance résonnent près de la fréquence du front. À 10 pF, une sortie à 8 ns saute un peu **plus** qu'avec rien (0,65 contre 0,54 V).
- Les 1 µF et 10 µF sont calculés avec le même boîtier que 0,1 µF. Un vrai gros capaciteur a plus d'inductance et de résistance (non chiffré ici).

### Formules possibles pour le moteur

L'inductance vue par la puce, en nH, avec d et D en mm (estimé) :

    L = 20 + 1 / ( somme des 1/(10 + d) + 1/D )        sans capaciteur : L = 20 + D

**A. Deux valeurs et un poids.** Prendre `V_sans` (C = 0) et `V_plein` (C ≥ 0,1 µF) dans une table, puis :

    V = V_sans + (V_plein − V_sans) × w
    w = 1 / (1 + (0,5 × N × 15 pF / C)^1,25)

Écart avec le modèle : **0,06 V en moyenne, 0,43 V au pire**. Au-dessus de 4,7 nF : 0,08 V au pire. Les grands écarts sont entre 10 pF et 1 nF, là où la courbe résonne.

`V_sans` et `V_plein` peuvent aussi venir d'une formule, avec T = tr / 0,8 (tr de 10 à 90 %, L en H) :

    x = 18,69 × L × N × 15 pF / (T² + (5,89 × 50 Ω × 15 pF)²)
    V(L) = (x^−1,17 + 2,33^−1,17)^(−1/1,17)

Les quatre constantes sont ajustées sur le modèle. `V(L)` seule : 0,05 V en moyenne, 0,12 V au pire. Avec le poids `w` : 0,09 V en moyenne, 0,41 V au pire.

**B. Une table interpolée.** C = 10 pF, 100 pF, 1 nF, 10 nF (au-delà : 10 nF), interpolé sur log C et sur d, pour chaque front et chaque N. Écart sur les points absents de la table :

| Distances gardées | Moyen | 95 % | Pire |
|---|---|---|---|
| 0, 50, 200 mm | 0,04 V | 0,13 V | 0,19 V |
| 0, 25, 100, 200 mm | 0,03 V | 0,13 V | 0,26 V |

La table ne couvre que les fronts et les nombres de sorties qu'elle contient.

Une règle « assez gros ou rien » (C ≥ k × N × 15 pF) est mauvaise : au moins 1,18 V d'écart au pire.

## 2. Plusieurs capaciteurs autour d'une puce

Modèle (estimé) : chaque capaciteur a son propre chemin jusqu'à la puce (en étoile). 8 sorties, D = 30 cm. « 0,1 µ à 10 » : 0,1 µF à 10 mm.

| Montage | 3 ns | 8 ns |
|---|---|---|
| aucun | 2,27 | 1,83 |
| 0,1 µ à 10 | 1,33 | 0,51 |
| 0,1 µ à 100 | 1,82 | 1,25 |
| 2 × 0,1 µ à 10 | 1,20 | 0,36 |
| 4 × 0,1 µ à 10 | 1,12 | 0,32 |
| 0,1 µ à 10 et 0,1 µ à 100 | 1,30 | 0,46 |
| 2 × 0,1 µ à 100 | 1,57 | 0,94 |
| 4 × 0,1 µ à 100 | 1,41 | 0,64 |
| 10 µ à 100 et 0,1 µ à 10 | 1,30 | 0,46 |
| 0,1 µ à 100 et 10 n à 10 | 1,27 | 0,44 |
| 0,1 µ à 100 et 1 n à 10 | 1,08 | 0,41 |
| 0,1 µ à 100 et 100 p à 0 | 1,35 | 1,04 |

- Un deuxième capaciteur loin ajoute peu à côté d'un proche (0,51 → 0,46 V).
- Plusieurs capaciteurs moyennement loin s'additionnent vraiment (1,25 → 0,64 V avec quatre à 10 cm), sans rattraper un seul à 1 cm.
- **Règle des inductances en parallèle** (la formule de L ci-dessus, les capaciteurs sous 10 nF ignorés) : 0,02 V d'écart au pire quand tous font 10 nF ou plus. Elle est fausse quand un petit capaciteur proche accompagne un gros lointain : le petit aide pour de vrai (jusqu'à 0,84 V d'écart).
- **Règle « seul le meilleur compte »** (celle de V1) : 0,12 V en moyenne, 0,61 V au pire.
- Deux valeurs très différentes en parallèle peuvent créer une pointe d'impédance (anti-résonance), pire quand les chemins sont longs ; des valeurs égales l'évitent [2] (publié). Dans les cas calculés (0,1 µF à 10 cm, plus 10 pF, 100 pF ou 1 nF collé), le pic du saut ne monte jamais.
- Non modélisé : la mutuelle inductance entre chemins voisins, et des capaciteurs en chaîne le long d'un même rail, qui partagent une partie du fil et aident donc moins qu'en étoile (estimé).

## 3. Les règles de V1

Dépôt `6502-builder`, lu à `d64d345` (2026-12-25). Les commits cités sont tous dans `origin/main`.

### Ground bounce (commit `6296715`, 2026-12-24)

| Règle | Valeur | Fichier |
|---|---|---|
| Sorties qui doivent monter ensemble | 8 | `modding/RetroComputer.Modding/GroundBounce.cs:29` |
| Saut qui frappe | ≥ 1,5 V | `GroundBounce.cs:32` |
| Durée de la fausse impulsion | 10 ns | `GroundBounce.cs:35` |
| Saut sans capaciteur | 1,9 V | `GroundBounce.cs:37` |
| Avec capaciteur à 0, 10, 25, 50 mm | 0,36 ; 0,55 ; 0,80 ; 1,09 V, linéaire entre les points | `GroundBounce.cs:51-55` |
| Portée d'un capaciteur | 2000 mils (5 cm), en ligne droite, patte la plus proche à broche la plus proche | `mods/core/Capacitor.cs:17`, `parts/capacitor-100n.json:11` |
| Branchement exigé | entre le net d'alimentation et le net de masse de la puce | `src/RetroComputer.Simulation/SimulationEngine.cs`, `CapacitorMils` |
| Plusieurs capaciteurs | **le plus proche seulement** | même méthode |
| Une montée | sortie pilotée à 0 puis à 1, comptée dans **un même appel** de la puce | `PartSlot.cs:556-557`, `SimulationEngine.cs:820-828` |
| Victimes | les broches à front (`edge`) sur un net que la puce tient à 0 | `SimulationEngine.cs:741-780`, `886-930` |
| Passes en chaîne | 8 au plus | `SimulationEngine.cs:735` |

La capacité n'entre pas dans le calcul : tout « capaciteur de découplage » vaut 0,1 µF. Comme la table avec capaciteur culmine à 1,09 V, sous les 1,5 V, **la règle revient à : sans capaciteur à 5 cm, l'impulsion part ; avec, elle ne part pas**. La table ne sert qu'au dessin de l'oscilloscope.

### Ringing (commit `c30a5d5` pour le moteur, `ae675b4` pour la forme du front, 2026-12-24)

| Règle | Valeur | Fichier |
|---|---|---|
| Modèle | RLC série, rampe de durée tr / 0,8, forme close | `modding/RetroComputer.Modding/EdgeShape.cs` |
| Fil | 22 AWG, h = 5 mm, εeff = 1,5 | `EdgeShape.cs:17-18` |
| Capacité fixe | 10,5 pF (la note précédente prenait 11) | `EdgeShape.cs:21` |
| Longueur | le plus court chemin par les fils ; les branches ne comptent pas | `CompiledCircuit.cs:272` |
| Condition | `5 V × creux le plus bas < seuil haut de la broche` | `SimulationEngine.cs:835-865` |
| Fronts concernés | **montants seulement** | `SimulationEngine.cs:1552-1553`, `870-878` |
| Oscillateur 1 MHz | 70 Ω, 3 ns (valeurs de jeu) | `mods/core/parts/crystal-oscillator-1mhz.json:15` |
| Module d'horloge | 100 ns, pas de résistance : ne sonne jamais | `parts/clock-module.json:11` |
| Seuils PHI2 W65C02S / W65C22 | 0,4 et 4,6 V / 1 et 4 V | `parts/w65c02s.json:44`, `parts/w65c22.json:32` |
| Effet sur le processeur | le cycle finit trop tôt | `mods/core/Cpu/W65C02S.cs:158-163` |

Longueurs qui en sortent : PHI2 du processeur à partir d'environ 25 cm, celui du 65C22 vers 1,1 m (dérivé, et fixé par les tests de V1).

### Quand c'est recalculé

À chaque compilation du circuit : `SimulationEngine.Load` appelle `FindBounces` puis `FindRingings` (`SimulationEngine.cs:319-320`), et `LogicLoop.Recompile` compile quand le montage change. Les longueurs de fils et les places des broches ne sont mesurées que si le montage contient une sonde, un capaciteur ou une sortie qui peut sonner (`LogicLoop.cs`, `CircuitOf`). Pendant la simulation, le moteur ne fait que compter les montées et livrer les impulsions, sans allocation.

### Les Techs 8 et 9

**Tech 8, *Quiet power*** (`core.quiet-power`, commit `97436fa`).

- Validation `core.whole-message` avec `█Hello, \nworld!`. Sans capaciteur, `$FF` écrit sur un port qui tenait `$00` lève 8 sorties : E (piloté par PA7) reçoit une fausse impulsion, le LCD lit `$FF` comme une instruction, le bloc est perdu.
- Le programme doit mettre le port à `$00` avant : sinon 7 sorties montent et la Tech réussit sans capaciteur.
- Les connexions attendues ne demandent que le capaciteur entre + et −. La distance de 5 cm n'est vérifiée que par la physique du jeu.
- L'oscilloscope montre une pointe d'environ 1,7 V selon le texte de la Tech (non revérifié ici).

**Tech 9, *A clean 1 MHz clock*** (`core.clean-clock`, commit `51e6565` ; validations `c0c774e`, `21d3505`, `9c226db`).

- Deux validations, `core.ringing-clock` et `core.clean-clock`, 1000 périodes de 1 µs ± 10 ns, sonde sur PHI2, masse à 2 cm au plus (`mods/core/ClockValidations.cs`).
- Un front sonne si le creux mesuré passe **sous 4,75 V** (`ClockValidations.cs:86`). Ce creux est lu **à travers l'oscilloscope** (bande passante 100 ou 200 MHz, `StepResponse.cs`), pas par la règle du moteur.
- Il y a donc deux seuils : 4,75 V pour la validation, 4,6 V pour que le programme déraille. La Tech demande un fil de moins de 10 cm pour l'horloge propre, et de plus de 25 cm pour la faire sonner.

## 4. Un front en trop avec la règle de V2

### Faits

- ADR-0018 : un front va d'un niveau défini au niveau **opposé**. Après une montée, il faut donc redescendre jusqu'à **VIL** puis remonter jusqu'à VIH. Entre les deux, le bruit ne réveille aucune puce.
- V2 ne déclare pas de seuils pour le W65C02S : PHI2 prend les seuils CMOS par défaut, **1,5 et 3,5 V** (`src/Electronic.Host/ElectricalReader.cs:40`), et non les 0,4 et 4,6 V de la datasheet [3].
- ADR-0028 garde « 25 cm pour l'oscillateur » comme point de départ. Avec la règle de l'ADR-0018, les valeurs de V1 (70 Ω, 3 ns) ne donnent aucun front en trop à cette longueur.
- Le signal doit repasser une part de l'excursion : 0,50 (mi-course), 0,63 (74HC), 0,70 (CMOS de V2), 0,80 (W65C22S), 0,92 (PHI2 de datasheet). On prend la plus facile des deux directions.

### Résistance de source maximale

Ligne sans pertes, Z0 = 170 Ω (estimé), front instantané : creux = ((Z0 − R)/(Z0 + R))². Résistance au-delà de laquelle aucune longueur ne suffit (dérivé) :

| Seuils | mi-course | 74HC | CMOS V2 | W65C22S | PHI2 datasheet |
|---|---|---|---|---|---|
| R maximale | 29 Ω | 19 Ω | 15 Ω | 9,5 Ω | 3,5 Ω |

### Première longueur qui donne le front, en cm (dérivé, jusqu'à 3 m)

Chaque case : **RLC localisé / ligne sans pertes** (4 ns/m, estimé). « – » : jamais. h = 5 mm, 22 AWG, 11 pF fixes pour le RLC.

| Front, R | mi-course | 74HC | CMOS V2 | W65C22S | PHI2 datasheet |
|---|---|---|---|---|---|
| 3 ns, ≈ 0 Ω | 12 / 36 | 16 / 40 | 18 / 40 | 24 / 44 | 48 / 46 |
| 3 ns, 5 Ω | 14 / 38 | 20 / 40 | 26 / 42 | 46 / 46 | – |
| 3 ns, 10 Ω | 18 / 38 | 30 / 42 | 46 / 46 | 158 / – | – |
| 3 ns, 15 Ω | 26 / 40 | 50 / 46 | 108 / 48 | – | – |
| 3 ns, 20 Ω | 36 / 42 | 114 / – | – | – | – |
| 3 ns, 25 Ω | 56 / 46 | – | – | – | – |
| 3 ns, 35 Ω et plus | – | – | – | – | – |
| 8 ns, ≈ 0 Ω | 46 / 94 | 58 / 102 | 68 / 108 | 88 / 114 | 154 / 122 |
| 8 ns, 10 Ω | 60 / 102 | 88 / 112 | 118 / 118 | – | – |
| 8 ns, 15 Ω | 70 / 106 | 120 / 120 | 210 / 126 | – | – |
| 8 ns, 25 Ω | 116 / 120 | – | – | – | – |
| 8 ns, 35 Ω et plus | – | – | – | – | – |

Les deux modèles divergent : le RLC place souvent le seuil plus court, la ligne demande que l'aller-retour dépasse à peu près la durée du front. Aucun ne compte les diodes de clamp, qui amortissent, ni les fils en branches, qui pourraient creuser davantage (non calculé).

Avec les sorties de V2 (50 Ω, W65C02S et module d'horloge) : **aucun fil** ne fait de front en trop.

### Ce que fait V1

Il n'a pas besoin d'un niveau 0. Avec 70 Ω et 3 ns, le creux vaut 0,082 de l'excursion à 25 cm : le signal tombe à 4,59 V, juste sous le VIH de 4,6 V, et le moteur livre une impulsion. À 3 m le creux n'est que de 0,24 (3,8 V). Avec la règle de V2, ces mêmes fils ne font rien.

### Options (la décision est à l'auteur)

1. **Garder ADR-0018 et des seuils réalistes.** Le ringing se voit à l'oscilloscope et ne fait jamais dérailler. La Tech 9 de V1 perd sa conséquence, et le « 25 cm » de l'ADR-0028 n'a plus d'effet logique.
2. **Une exception pour les broches à front, comme V1** : une sonnerie qui passe sous un seuil donné ajoute un front. Les longueurs de V1 reviennent. Il faut amender l'ADR-0018.
3. **Des seuils de front propres à la broche, distincts des seuils de lecture** (par exemple deux valeurs de jeu vers 4,5 et 4,6 V). La règle « bas, indéfini, haut » reste, mais 0 ne veut plus dire la même chose pour un front et pour une lecture.
4. **Une source très forte** (15 Ω au plus) sur l'oscillateur. La règle ne change pas. Avec les seuils CMOS et un front de 3 ns, à 15 Ω, il faut 108 cm de fil (RLC) ou 48 cm (ligne) ; à 5 Ω, 26 ou 42 cm. Avec les seuils de datasheet de PHI2, rien au-dessus de 3,5 Ω. Aucun fabricant lu ne publie une résistance d'oscillateur ; la note précédente donne au plus 25 Ω pour l'ECS-100X (dérivé d'un maximum).

## Non trouvé ou non vérifié

- Aucun document lu ne donne une courbe mesurée du saut de masse selon la capacité. La section 1 n'est que du modèle.
- L'inductance et la résistance série d'un capaciteur à pattes selon sa valeur : reprises ou estimées (10 nH, 0,1 Ω).
- La mutuelle inductance entre capaciteurs, et l'effet d'un rail partagé.
- Le creux de V1 vu à travers les 100 MHz de l'oscilloscope n'a pas été recalculé, et la suite de tests de V1 n'a pas été lancée.

## Sources

1. Texas Instruments, *AN-643 EMI/RFI Board Design*, SNLA016B, section « Decoupling ». <https://www.ti.com/lit/an/snla016b/snla016b.pdf>
2. Murata, *Noise suppression by EMI suppression filters*, section 2, thème 6. <https://www.murata.com/en-global/products/emc/emifil/library/knowhow/basic/s2-chapter06-p1>
3. Western Design Center, *W65C02S*, table 6-2 (lue pour `parasites-1mhz.md`). <https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf>

## Annexe : script

Python 3, sans dépendance, environ 35 secondes. La section A intègre le circuit par la méthode des trapèzes (pas de 0,05 ns ; avec 0,01 ns le résultat bouge de moins de 0,001 V sur le cas vérifié).

```python
import cmath, math

# ---------- A. ground bounce with a finite capacitor ----------
def inv(M):
    n = len(M); A = [r[:] + [float(i == j) for j in range(n)] for i, r in enumerate(M)]
    for c in range(n):
        p = max(range(c, n), key=lambda r: abs(A[r][c])); A[c], A[p] = A[p], A[c]
        d = A[c][c]; A[c] = [x / d for x in A[c]]
        for r in range(n):
            if r != c and A[r][c]:
                f = A[r][c]; A[r] = [x - f * y for x, y in zip(A[r], A[c])]
    return [r[n:] for r in A]

def gb(N, tr, caps, D=300.0, R=50, CL=15e-12, V=5, Lp=20e-9, Lc=10e-9, rc=0.1, ra=0.5, dt=0.05e-9, after=250e-9):
    """Peak ground jump (V). caps = [(farads, distance_mm)]; D = distance to the supply (mm), None = no supply path."""
    T = tr * 1e-9 / 0.8; Rn = R / N; Cn = N * CL
    br = [((10e-9 if Lc is None else Lc) + d * 1e-9, rc, C) for C, d in caps if C > 0]
    if D is not None: br.append((D * 1e-9, ra, None))
    K = len(br); idx = [K + 1 + j for j, b in enumerate(br) if b[2]]
    n = K + 1 + len(idx)                      # x = branch currents, load voltage, capacitor voltages
    E = [[0.0] * n for _ in range(n)]; F = [[0.0] * n for _ in range(n)]; g = [0.0] * n
    j = K + 1
    for b, (L, r, C) in enumerate(br):
        for k in range(K): E[b][k] = Lp + (L if k == b else 0); F[b][k] = -Rn - (r if k == b else 0)
        F[b][K] = -1; g[b] = 1
        if C:
            F[b][j] = -1; E[j][j] = C; F[j][b] = 1; j += 1
    E[K][K] = Cn
    for k in range(K): F[K][k] = 1
    Mi = inv([[E[i][k] - dt / 2 * F[i][k] for k in range(n)] for i in range(n)])
    P = [[E[i][k] + dt / 2 * F[i][k] for k in range(n)] for i in range(n)]
    A = [[sum(Mi[i][m] * P[m][k] for m in range(n)) for k in range(n)] for i in range(n)]
    B = [dt / 2 * sum(Mi[i][m] * g[m] for m in range(n)) for i in range(n)]
    x = [0.0] * n; u0 = 0.0; peak = 0.0
    for s in range(1, int((T + after) / dt) + 1):
        u = V * min(1.0, s * dt / T); us = u0 + u; u0 = u
        x = [sum(a * y for a, y in zip(row, x)) + b * us for row, b in zip(A, B)]
        v = abs(u - Rn * sum(x[:K]) - x[K])
        if v > peak: peak = v
    return peak / 2

INF = 1.0                                     # 1 F: an ideal capacitor
CAPS = [("0", 0), ("10 pF", 10e-12), ("100 pF", 100e-12), ("470 pF", 470e-12), ("1 nF", 1e-9),
        ("4,7 nF", 4.7e-9), ("10 nF", 10e-9), ("0,1 uF", 1e-7), ("1 uF", 1e-6), ("10 uF", 1e-5)]
DS = (0, 10, 25, 50, 100, 200); NS = (1, 4, 8); TRS = (3, 8)
res = {}
for tr in TRS:
    for N in NS:
        for name, C in CAPS:
            for d in DS:
                res[tr, N, C, d] = gb(N, tr, [(C, d)])
        print(f"\n## tr={tr} ns N={N} (D=300 mm) | d = " + " | ".join(f"{d} mm" for d in DS))
        for name, C in CAPS:
            print(name, "|", " | ".join(f"{res[tr, N, C, d]:.2f}" for d in DS))
print("\n## check: old model (ideal cap, no supply path) vs new ideal cap with supply path, 8 outputs")
for tr in TRS:
    print(tr, "old", [round(gb(8, tr, [(INF, d)], D=None, rc=0), 2) for d in DS], "new", [round(gb(8, tr, [(INF, d)], rc=0), 2) for d in DS])
print("dt check", gb(8, 3, [(100e-12, 0)]), gb(8, 3, [(100e-12, 0)], dt=0.01e-9))
print("D=1 m, d=25", [(tr, N, round(gb(N, tr, [], D=1000), 2), round(gb(N, tr, [(1e-7, 25)], D=1000), 2)) for tr in TRS for N in NS])

# ---------- B. candidates for a game engine ----------
def stats(err):
    a = sorted(abs(e) for e in err)
    return f"mean {sum(a)/len(a):.3f} V, 95 % {a[int(.95*len(a))]:.3f}, max {a[-1]:.3f}"
keys = [(tr, N, C, d) for tr in TRS for N in NS for _, C in CAPS[1:] for d in DS]
def candA(k, m, key):
    tr, N, C, d = key; vn = res[tr, N, 0, d]; vi = res[tr, N, 1e-7, d]
    w = 1 / (1 + (k * N * 15e-12 / C) ** m)
    return vn + w * (vi - vn)
best = min(((max(abs(candA(k/2, m/4, q) - res[q]) for q in keys), k/2, m/4) for k in range(1, 81) for m in range(2, 17)))
_, k, m = best
print(f"\n## A: w = 1/(1+(k N CL/C)^m), k={k} m={m}:", stats([candA(k, m, q) - res[q] for q in keys]))
def step(th, q):
    tr, N, C, d = q
    return res[tr, N, 1e-7, d] if C >= th * N * 15e-12 else res[tr, N, 0, d]
for th in (3, 5, 8, 10, 20, 30):
    print("step C >=", th, "N CL:", stats([step(th, q) - res[q] for q in keys]))
print("worst A", sorted(((round(candA(k, m, q) - res[q], 2), q) for q in keys), key=lambda t: -abs(t[0]))[:5])
for _, C in CAPS:
    print("C", C, "worst A", round(max(abs(candA(k, m, q) - res[q]) for q in keys if q[2] == C), 2) if C else "-")

# closed form for V(L): L = loop inductance seen
pts = []
for tr in TRS:
    for N in NS:
        for d in DS:
            L1 = 1 / (1 / ((10 + d) * 1e-9) + 1 / 300e-9)
            pts.append((tr, N, 20e-9 + L1, res[tr, N, 1e-7, d]))
        pts.append((tr, N, 320e-9, res[tr, N, 0, 0]))
def closed(a, c, p, vm, tr, N, L):
    T2 = (tr * 1e-9 / 0.8) ** 2 + (c * 50 * 15e-12) ** 2
    x = a * L * N * 15e-12 / T2
    return (x ** -p + vm ** -p) ** (-1 / p)
def score(z): return math.sqrt(sum((closed(*z, *q[:3]) - q[3]) ** 2 for q in pts) / len(pts))
z = (2.5, 1.0, 1.5, 2.3); steps = [1.0, 0.5, 0.5, 0.2]
for _ in range(200):                            # coordinate descent
    moved = False
    for i in range(4):
        for sg in (1, -1):
            y = list(z); y[i] += sg * steps[i]
            if y[i] > 0 and score(y) < score(z): z, moved = tuple(y), True
    if not moved: steps = [s_ / 2 for s_ in steps]
print("closed V(L): a=%.2f c=%.2f p=%.2f Vmax=%.2f" % z, stats([closed(*z, *q[:3]) - q[3] for q in pts]))
def Lseen(d): return 20e-9 + 1 / (1 / ((10 + d) * 1e-9) + 1 / 300e-9)
def candB(q):
    tr, N, C, d = q
    vn = closed(*z, tr, N, 320e-9); vi = closed(*z, tr, N, Lseen(d))
    return vn + (vi - vn) / (1 + (k * N * 15e-12 / C) ** m)
print("A with closed form:", stats([candB(q) - res[q] for q in keys]))
# L: lookup table, linear in log C and in d; checked on the points left out
NC = [(10e-12, math.log10(10e-12)), (100e-12, -10), (1e-9, -9), (1e-8, -8)]
def lin(x, xs, ys):
    if x <= xs[0]: return ys[0]
    for i in range(1, len(xs)):
        if x <= xs[i]: return ys[i - 1] + (x - xs[i - 1]) / (xs[i] - xs[i - 1]) * (ys[i] - ys[i - 1])
    return ys[-1]
for nodes in ((0, 25, 100, 200), (0, 50, 200)):
    def look(q):
        tr, N, C, d = q
        return lin(math.log10(C), [x for _, x in NC], [lin(d, nodes, [res[tr, N, c_, n_] for n_ in nodes]) for c_, _ in NC])
    out = [q for q in keys if not (q[3] in nodes and any(abs(q[2] - c_) < c_ / 100 for c_, _ in NC))]
    print("lookup d =", nodes, "left-out points:", stats([look(q) - res[q] for q in out]))

# ---------- C. several capacitors ----------
print("\n## several capacitors, 8 outputs, D=300")
U, T_ = 1e-7, 1e-8
CFG = [("aucun", []), ("0,1u@10", [(U, 10)]), ("0,1u@100", [(U, 100)]), ("2 x 0,1u@10", [(U, 10)] * 2), ("4 x 0,1u@10", [(U, 10)] * 4),
       ("0,1u@10 + 0,1u@100", [(U, 10), (U, 100)]), ("2 x 0,1u@100", [(U, 100)] * 2), ("4 x 0,1u@100", [(U, 100)] * 4),
       ("10u@100 + 0,1u@10", [(1e-5, 100), (U, 10)]), ("0,1u@100 + 10n@10", [(U, 100), (T_, 10)]),
       ("0,1u@100 + 1n@10", [(U, 100), (1e-9, 10)]), ("0,1u@100 + 100p@0", [(U, 100), (1e-10, 0)]), ("1n@100", [(1e-9, 100)])]
multi = []
for name, caps in CFG:
    out = []
    for tr in TRS:
        v = gb(8, tr, caps); out.append(v)
        if caps:
            near = min(gb(8, tr, [c_]) for c_ in caps)
            big = [(C, d) for C, d in caps if C >= T_]
            deq = None
            if big:
                Lpar = 1 / sum(1 / (10 + d) for _, d in big); deq = gb(8, tr, [(U, Lpar - 10)])
            multi.append((name, tr, v, near, deq))
    print(name, "|", " | ".join(f"{v:.2f}" for v in out))
print("best single cap alone - model:", stats([near - v for _, _, v, near, _ in multi]))
print("parallel inductance rule - model:", stats([q - v for _, _, v, _, q in multi if q is not None]))
for name, tr, v, near, q in multi: print(name, tr, f"model {v:.2f} best single {near:.2f} parallel {q}")
ok = [(q - v) for n_, _, v, _, q in multi if not any(x in n_ for x in ("1n@10", "100p@0"))]
print("parallel rule, all caps >= 10 nF:", stats(ok))
print("antiresonance, 8 out", [(a, b, round(gb(8, 8, [(a, 100), (b, 0)]), 2), round(gb(8, 8, [(a, 100)]), 2)) for a, b in ((U, 10e-12), (U, 1e-10), (U, 1e-9))])

# ---------- D. an extra edge under the V2 rule ----------
def poles(R, L, C):
    a = R / (2 * L); d = cmath.sqrt(a * a - 1 / (L * C) + 0j)
    if abs(d) < 1e-6 * a: d = 1e-6 * a
    return -a + d, -a - d
def ramp(t, p, q):
    return 0 if t <= 0 else (t + (q / p * (cmath.exp(p * t) - 1) - p / q * (cmath.exp(q * t) - 1)) / (p - q)).real
def dip_lumped(R, mm, tr, h=5, Cfix=11e-12, r=0.32):
    L = mm * 0.2e-9 * math.log(2 * h / r); C = mm * 2 * math.pi * 8.854e-15 * 1.5 / math.acosh(h / r) + Cfix
    T = tr / 0.8 * 1e-9; p, q = poles(R, L, C)
    end = T + min(4 * 2 * math.pi * math.sqrt(L * C) + 5 * R * C, 2e-6)
    top, worst = False, 0.0
    for i in range(1, 601):
        t = end * i / 600; y = (ramp(t, p, q) - ramp(t - T, p, q)) / T
        if y > 1: top = True
        elif top: worst = max(worst, 1 - y)
    return worst
def dip_line(R, mm, tr, Z0=170, ns_per_m=4):
    tau = mm / 1000 * ns_per_m; T = tr / 0.8; rho = (Z0 - R) / (Z0 + R)
    if rho <= 0: return 0.0
    end = T + 12 * tau; top, worst = False, 0.0
    for i in range(1, 1201):
        t = end * i / 1200; y = 0.0
        n = -1
        while True:
            n += 1
            s = t - (2 * n + 1) * tau
            if s <= 0 or n > 2000: break
            y += (-rho) ** n * min(1.0, s / T)
        y *= 1 + rho
        if y > 1 + 1e-9: top = True
        elif top: worst = max(worst, 1 - y)
    return worst
def first(f, margin, R, tr):
    for mm in range(20, 3001, 20):
        if f(R, mm, tr) >= margin: return f"{mm/10:g}"
    return "jamais"
# margin = swing fraction the return must cover to reach the opposite level (worse of rise/fall = smallest)
TH = [("mi-course", .50), ("74HC 1,35/3,15", .63), ("V2 CMOS 1,5/3,5", .70), ("65C22 1,0/4,0", .80), ("PHI2 0,4/4,6", .92)]
for tr in (3, 8):
    for label, f in (("RLC", dip_lumped), ("ligne", dip_line)):
        print(f"\n## extra edge, {label}, tr={tr} ns, first length cm (<= 300) |", " | ".join(t for t, _ in TH))
        for R in (0.01, 5, 10, 15, 20, 25, 35, 50, 70):
            print(f"R={R:g}", "|", " | ".join(first(f, mg, max(R, 0.01), tr) for _, mg in TH))
print("\nRmax ideal line, step edge:", [(t, round(170 * (1 - math.sqrt(mg)) / (1 + math.sqrt(mg)), 1)) for t, mg in TH])
print("V1: 70 ohm 3 ns Cfix 10,5 dips", [(mm, round(dip_lumped(70, mm, 3, Cfix=10.5e-12), 3)) for mm in (240, 250, 350, 1000, 1100, 3000)])
```
