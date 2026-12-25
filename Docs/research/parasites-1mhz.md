# Parasites à 1 MHz : fronts, ringing, ground bounce, découplage

Recherche pour le ticket #396 (carte #395), faite le 2026-12-23. Elle calibre les parasites de l'[ADR-0002](../Spec/adr/0002-local-analog-models-no-general-solver.md).

Chaque nombre est marqué **publié** (lu dans un document d'un fabricant, liste sous [Sources](#sources), citée `[n]`), **dérivé** (calculé à partir de nombres publiés) ou **estimé** (hypothèse de ce document, qu'aucun fabricant ne donne). Rien n'a été mesuré sur du matériel.

## Résumé

- **Aucun oscillateur lu ne publie un front de 3 ns à 1 MHz** : ils publient des maximums de 10 ns [8][9][10] (40 ns pour la série ACH [11]). Le NE555 publie 100 ns typiques, 300 ns au plus [3], et non « un peu plus de 5 ns ». La limite d'horloge du W65C02S est bien de 5 ns [1]. Les fronts de 3 ns et 5,5 ns sont donc des choix de jeu.
- **Le ringing existe avec des fils réalistes, mais il ne fait presque jamais un vrai front en trop.** Avec R = 50 Ω (estimé), fil 22 AWG à 5 mm de la masse et front de 3 ns, le signal repasse :
  - le seuil de PHI2 (4,6 V) à partir de **13,5 cm** (23 cm à 5,5 ns) ;
  - le VIH du W65C22S (4,0 V) à partir de **33,5 cm** (48 cm) ;
  - le VIL d'un 74HC (1,35 V) à partir de **61,5 cm** (80 cm) ;
  - **le point de bascule à mi-course : jamais** (testé jusqu'à 3 m).
- Sur **une seule Breadboard** (fils coupés de 20 cm au plus), seul PHI2 est donc touché. Des jumpers Dupont de 25 à 30 cm, loin de la masse, atteignent aussi les seuils 74HC et W65C22S. Le signal entre alors dans la bande indéterminée ; à 50 Ω il ne traverse pas jusqu’au seuil opposé.
- **La résistance de sortie décide de tout** : à 20 Ω, un 74HC « repasse » dès 13 cm ; à 130 Ω et plus, aucun seuil n'est repassé, quelle que soit la longueur. Les seuls maximums dérivés des datasheets WDC (125 à 571 Ω) donneraient « jamais ».
- **Ground bounce** : c'est l'effet le plus net. Pour 8 sorties et un front de 3 ns, la masse de la puce saute d'environ 1,2 V avec le condensateur de 0,1 µF collé à la puce, 1,7 V à 5 cm, 2,3 V sans condensateur (alimentation à 30 cm). Avec un front de 8 ns : 0,4 V, 1,1 V, 1,9 V. Tout cela est estimé.

## 1. Temps de montée et de descente

| Source du front | Valeur | Conditions | Statut |
|---|---|---|---|
| Oscillateur ECS-100X (DIP-14, TTL), 1 à 25 MHz | 10 ns max | 0,4 à 2,4 V | publié [8] (« not recommended for new designs ») |
| Raltron CO6/CO12 (HCMOS), sous 24 MHz | 10 ns max | charge 15 pF | publié [9] |
| Abracon ACO (5 V, HCMOS/TTL), 0,32 à 24 MHz | 10 ns max | - | publié [10] |
| Abracon ACH (demi-DIP, 5 V), sous 2 MHz | 40 ns max | - | publié [11] |
| NE555 (bipolaire, TI) | 100 ns typ, 300 ns max | 20 à 80 %, 15 pF | publié [3] |
| 74HC00 (TI) | 8 ns typ, 15 ns max (19 ns de -40 à 85 °C) | VCC 4,5 V | publié [4] |
| W65C02S, horloge PHI2 (entrée) | **5 ns max** | 5 V | publié [1] |
| W65C22S, PHI2 (entrée) | 5 ns max | 5 V | publié [2] |
| W65C02S et W65C22S, **sorties** | non publié | | |

- Aucune valeur typique n'a été trouvée pour les oscillateurs : un maximum de 10 ns n'interdit pas 3 ns, mais ne le dit pas.
- Le 74HC00 typique (8 ns) est déjà au-dessus des 5 ns de PHI2. TI tient ses spécifications jusqu’à 50 pF de charge [4] ; à charge plus faible le front est sans doute plus court (non publié).
- **NE555 et « module un peu au-dessus de 5 ns »** (issue 8) : la datasheet ne le permet pas pour une sortie directe de 555. Il faut que le module d'horloge sorte par une porte logique, ou assumer une valeur de jeu. De plus, le VOH publié du NE555 à 5 V est de 3,3 V typ à 100 mA [3] ; à faible charge il reste **estimé** sous les 4,6 V que demande PHI2.

## 2. Résistances de sortie, capacités, seuils (à 5 V)

### Résistance de sortie

R = (VCC - VOH) / IOH en haut, VOL / IOL en bas. Avec un courant **minimum garanti**, on n'obtient qu'un **maximum** de R : la vraie sortie est plus forte.

| Puce | R haute | R basse | Point publié | Statut |
|---|---|---|---|---|
| W65C02S [1] | ≤ 571 Ω | ≤ 250 Ω | 0,7 mA à VDD - 0,4 V ; 1,6 mA à 0,4 V | dérivé (maximum) |
| W65C22S [2] | ≤ 125 Ω | ≤ 125 Ω | 3,2 mA à 0,4 V d'écart | dérivé (maximum) |
| 74HC00 [4], typique | 50 Ω | 43 Ω | 4,3 V et 0,17 V à 4 mA, 4,5 V, 25 °C | dérivé |
| 74HC00 [4], garanti | ≤ 130 Ω | ≤ 65 Ω | 3,98 V et 0,26 V à 4 mA | dérivé (maximum) |
| NE555 [3] | pas une résistance | ≈ 20 Ω (≤ 70 Ω) | 0,1 V typ à 5 mA ; étage haut Darlington, avec un décalage fixe | dérivé |
| Oscillateur ECS-100X [8] | - | ≤ 25 Ω | 20 mA à 0,5 V | dérivé (maximum) |

TI retient lui aussi environ 50 Ω pour un HC [5]. Les oscillateurs HCMOS [10][11] donnent VOH et VOL sans courant : R non dérivable. **Estimation retenue pour le calcul : 50 Ω**, de 20 à 250 Ω pour la sensibilité.

### Capacités d'entrée

| Puce | Capacité | Statut |
|---|---|---|
| W65C02S | 5 pF (BE, IRQB, NMIB, PHI2, RESB, RDY, SOB), vérifiée sur échantillon | publié [1] |
| W65C22S | entrée 5 pF max, sortie 5 pF max, marquées « estimées » par WDC | publié [2] |
| 74HC00 | 3 pF typ, 10 pF max | publié [4] |
| NE555, oscillateur | non publiée | |

La valeur du bus de données du W65C02S n'a pas été retrouvée dans le texte extrait.

### Seuils

| Entrée | VIL max | VIH min | Marge basse / haute (fraction de 5 V) | Statut |
|---|---|---|---|---|
| W65C02S : PHI2, IRQB, NMIB, RESB | 0,4 V | VDD - 0,4 = 4,6 V | 0,08 / 0,08 | publié [1] |
| W65C02S : D0-D7, BE, RDY, SOB | 0,3 VDD = 1,5 V | 0,7 VDD = 3,5 V | 0,30 / 0,30 | publié [1] |
| W65C22S : toutes les entrées | 0,2 VDD = 1,0 V | 0,8 VDD = 4,0 V | 0,20 / 0,20 | publié [2] |
| 74HC (VCC 4,5 V) | 1,35 V | 3,15 V | 0,27 / 0,37 | publié [4] |

## 3. Fils et Strips

| Élément | Inductance | Capacité | Statut |
|---|---|---|---|
| Fil droit ou piste | 6 à 12 nH/cm | - | publié [6] |
| Patte de composant | environ 8 nH/cm | - | publié [6] |
| Fil 22 AWG (r = 0,32 mm) à h = 1 / 2 / 5 / 10 / 25 mm | 0,37 / 0,51 / 0,69 / 0,83 / 1,01 nH/mm | 0,046 / 0,033 / 0,024 / 0,020 / 0,017 pF/mm | dérivé de la formule de l'ADR, rayon AWG normalisé ; h et ε effectif 1,5 estimés |
| Jumper Dupont (r = 0,18 mm, âme 26 à 28 AWG) de 20 cm, h = 5 à 25 mm | 160 à 230 nH | environ 4 pF | estimé |
| Strip, par point de contact | - | 2 à 25 pF | publié [7] |
| Strip de 5 Holes | environ 5 nH | 2 à 3 pF vers ses voisines | estimé |

- Formule : L' = 0,2 nH/mm × ln(2h/r) ; C' = 2π ε0 εeff / acosh(h/r). La formule de L tombe dans la fourchette de TI [6] dès que h ≥ 3 mm.
- BusBoard situe la limite d'une Breadboard sous 10 MHz en général, à cause de la capacité, de l'inductance et d'une résistance de contact peu reproductible [7].

## 4. Ringing : à partir de quelle longueur ?

### Modèle

Une source en rampe (durée tr / 0,8, tr mesuré de 10 à 90 %) derrière R, une inductance L = l × L', une capacité C = Cfix + l × C' : H(s) = 1 / (LC s² + RC s + 1), avec ζ = (R/2) √(C/L) et f0 = 1 / (2π √(LC)). Le « creux » est le plus grand retour sous le niveau final après l'avoir dépassé, en fraction de l'excursion. Un seuil est repassé quand le creux dépasse sa marge. Le front descendant est symétrique.

Hypothèses (**estimées**) : R = 50 Ω ; Cfix = 11 pF (deux broches et deux Strips) ; h = 5 mm ; r = 0,32 mm ; εeff = 1,5 ; inductance des Strips et des broches ignorée (elle raccourcirait les longueurs d'environ 1 à 2 cm) ; pas de diodes de clamp.

### Creux pour R = 50 Ω

| Fil | L / C | ζ | f0 | Creux tr 3 ns | tr 5,5 ns | tr 10 ns |
|---|---|---|---|---|---|---|
| 5 cm | 34 nH / 12 pF | 0,47 | 245 MHz | 0,01 | 0,01 | 0,00 |
| 10 cm | 69 nH / 13 pF | 0,35 | 166 MHz | 0,05 | 0,02 | 0,01 |
| 20 cm | 138 nH / 16 pF | 0,27 | 108 MHz | 0,13 | 0,06 | 0,03 |
| 30 cm | 207 nH / 18 pF | 0,24 | 82 MHz | 0,19 | 0,12 | 0,04 |
| 60 cm | 413 nH / 26 pF | 0,20 | 49 MHz | 0,27 | 0,23 | 0,14 |

### Première longueur qui repasse le seuil

« jamais » : pas jusqu'à 3 m. Les colonnes portent la marge du seuil.

| Front | PHI2 (0,08) | W65C22S (0,20) | 74HC bas (0,27) | 0,3 VDD (0,30) | mi-course (0,50) |
|---|---|---|---|---|---|
| 3 ns | 13,5 cm | 33,5 cm | 61,5 cm | 86 cm | jamais |
| 5,5 ns | 23 cm | 48 cm | 80 cm | 108 cm | jamais |
| 8 ns | 34,5 cm | 65 cm | 103 cm | 133 cm | jamais |
| 10 ns | 44 cm | 80 cm | 122 cm | 156 cm | jamais |
| 15 ns | 71 cm | 119 cm | 172 cm | 214 cm | jamais |
| 100 ns | jamais | jamais | jamais | jamais | jamais |

### Sensibilité (front de 3 ns / 5,5 ns)

| Variante | PHI2 | W65C22S | 74HC bas | mi-course |
|---|---|---|---|---|
| R = 20 Ω | 6,5 / 15,5 | 10,5 / 22,5 | 13 / 27 | 35,5 / 60 |
| R = 35 Ω | 9 / 18 | 17,5 / 30,5 | 25,5 / 41,5 | jamais |
| R = 50 Ω (référence) | 13,5 / 23 | 33,5 / 48 | 61,5 / 80 | jamais |
| R = 75 Ω | 30,5 / 40 | 197 / 214 | jamais | jamais |
| R = 100 Ω | 84 / 94 | jamais | jamais | jamais |
| R = 130 Ω et plus | jamais | jamais | jamais | jamais |
| Cfix = 5 pF | 12,5 / 25,5 | 25 / 44 | 41 / 65 | jamais |
| Cfix = 35 pF (bus chargé) | 29 / 32,5 | 84 / 90 | 166 / 174 | jamais |
| h = 1 mm (plan de masse proche) | 39,5 / 54,5 | jamais | jamais | jamais |
| h = 2 mm | 20,5 / 31,5 | 78 / 98 | jamais | jamais |
| h = 25 mm | 9 / 16 | 19 / 30 | 29 / 42 | jamais |
| Dupont, h = 5 mm | 11,5 / 19,5 | 26 / 39 | 42,5 / 58,5 | jamais |
| Dupont, h = 25 mm | 8 / 14,5 | 16,5 / 27 | 25 / 37 | 175 / 201 |

Longueurs en cm. R domine, puis h, puis C. Plus de capacité **éloigne** en général le seuil.

### Ce que ce modèle ne dit pas

- **Au-delà d'environ 35 cm à 3 ns (65 cm à 5,5 ns), le fil n'est plus une constante localisée** (retard d'environ 4 ns/m, Z0 ≈ 170 Ω, estimés). Une ligne sans pertes donnerait un creux d'environ ((Z0 - R) / (Z0 + R))², soit 0,30 à 50 Ω et 0,62 à 20 Ω : le RLC localisé **sous-estime** le ringing des longs fils.
- À l'inverse, les diodes de clamp des entrées amortissent le dépassement et ne sont pas modélisées.
- Ni diaphonie ni stubs (exclus par l'ADR).

### Conséquences pour le jeu

- Avec les seuils de datasheet, le ringing a un effet logique sur des câblages ordinaires : PHI2 dès 13,5 cm. Or l'ADR veut qu'un câblage raisonnable ne plante jamais. Il faut calibrer R (et le front de la source) par Part en sachant que le résultat en dépend entièrement, et vérifier les montages par le test prévu.
- Si un front en trop doit venir d'une **traversée du point de bascule**, des fils réalistes n'en produisent jamais avec R ≥ 35 Ω : le ringing serait alors presque purement visuel (oscilloscope). C'est le choix de la règle de lecture qui tranche, pas la physique seule.

## 5. Ground bounce et découplage

TI : le rebond vaut V = L × N × di/dt, croît avec le nombre de sorties et la tension, et dépend de l'inductance du boîtier ; la loi proportionnelle cesse quand la puce ne peut plus fournir le courant [12]. Ses mesures vont d'environ 1 V (boîtier SSOP) à 0,3 V (BGA) sur un 16 bits, avec au plus 8 nH de la puce à la broche en SSOP-48 [12].

### Modèle (estimé)

N sorties montent ensemble, chacune 50 Ω et 15 pF, à travers une inductance de boucle L : un RLC série dont on prend la tension maximale aux bornes de L.

- Avec condensateur à la distance d : L = 20 nH (broches VCC et GND du DIP) + 10 nH (pattes et corps du condensateur) + d × 1 nH/mm (aller et retour).
- Sans condensateur : L = 20 nH + D × 1 nH/mm, D étant la distance à l'alimentation.
- La masse de la puce porte **la moitié** de la tension de boucle. C'est elle qu'un récepteur voit.

### Saut de la masse de la puce, en volts

| Front, sorties | 0,1 µF à 0 mm | 10 mm | 25 mm | 50 mm | 100 mm | 200 mm | sans, D = 30 cm | sans, D = 1 m |
|---|---|---|---|---|---|---|---|---|
| 3 ns, 1 | 0,24 | 0,32 | 0,44 | 0,62 | 0,89 | 1,20 | 1,36 | 1,95 |
| 3 ns, 4 | 0,84 | 1,00 | 1,17 | 1,36 | 1,57 | 1,90 | 2,05 | 2,35 |
| 3 ns, 8 | 1,22 | 1,36 | 1,50 | 1,68 | 1,96 | 2,18 | 2,27 | 2,43 |
| 8 ns, 1 | 0,09 | 0,11 | 0,14 | 0,18 | 0,25 | 0,35 | 0,55 | 1,41 |
| 8 ns, 4 | 0,23 | 0,28 | 0,34 | 0,55 | 0,93 | 1,35 | 1,55 | 2,02 |
| 8 ns, 8 | 0,36 | 0,55 | 0,80 | 1,09 | 1,43 | 1,73 | 1,87 | 2,18 |

- La tension sature vers la moitié de 5 V : au-delà, ce sont les fronts qui s'allongent [12].
- À comparer au VIL : 1,35 V (74HC), 1,0 V (W65C22S), 0,4 V (PHI2). Avec 3 ns et 8 sorties, même un condensateur collé laisse 1,2 V. Pour qu'un câblage raisonnable ne plante pas, les sorties d'un bus devraient avoir des fronts d'environ 8 ns (valeur de jeu).
- Le condensateur lui-même ne faiblit pas : 8 × 15 pF × 5 V = 0,6 nC, soit 6 mV sur 0,1 µF (dérivé). Seule son inductance compte, pattes comprises [6] ; Abracon recommande environ 0,01 µF aux bornes de ses oscillateurs [10].
- **Nuance physique** : le condensateur raccourcit la boucle des fronts **montants** (et du courant de traversée). Sur un front **descendant**, la charge se vide par la broche GND et le fil de masse vers le récepteur : un condensateur proche y change peu. L'ADR ne raisonne que sur le chemin d'alimentation ; le jeu peut garder cette simplification, mais elle en est une.

## Non trouvé

- Un front typique d'oscillateur 1 MHz en DIP, et tout front de 3 ns.
- Les temps de montée en sortie des W65C02S et W65C22S.
- Les vraies résistances de sortie des puces WDC.
- L'inductance des broches d'un DIP et celle d'une Strip.
- La capacité d'entrée du NE555 et des oscillateurs.
- Les tutoriels d'Analog Devices sur le découplage (MT-101) n'ont pas pu être ouverts (le site ne répond pas) ; Nexperia (74HC00) refuse la récupération automatique, les chiffres HC sont ceux de TI ; CTS (MXO45) aussi.

## Sources

1. Western Design Center, *W65C02S*, 8 avril 2022, tables 6-2 et 6-3. <https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf>
2. Western Design Center, *W65C22*, tables 4-2b et AC. <https://www.westerndesigncenter.com/wdc/documentation/w65c22.pdf>
3. Texas Instruments, *NE555*, SLFS022K, sections 5.5 et 5.6. <https://www.ti.com/lit/ds/symlink/ne555.pdf>
4. Texas Instruments, *SN74HC00*, SCLS181H, sections 6.3, 6.5, 6.7. <https://www.ti.com/lit/ds/symlink/sn74hc00.pdf>
5. Texas Instruments, *HCMOS design considerations*, SCLA007. <https://www.ti.com/lit/pdf/scla007>
6. Texas Instruments, *Op Amps for Everyone*, SLOD006B, chapitre 17 (copie hébergée par le MIT). <https://web.mit.edu/6.101/www/reference/op_amps_everyone.pdf>
7. BusBoard Prototype Systems, datasheet *BB170*. <https://www.busboard.com/documents/datasheets/BPS-DAT-(BB170)-Datasheet.pdf>
8. ECS, *ECS-100X*. <https://ecsxtal.com/store/pdf/ecs-100x.pdf>
9. Raltron, *CO6/CO12* (copie hébergée par l'université Bilkent). <https://www.ee.bilkent.edu.tr/~eee211/data%20sheets/IC/CO12.pdf>
10. Abracon, *ACO* et *ACOL*. <https://abracon.com/Oscillators/ACO.pdf>, <https://abracon.com/Oscillators/ACOL.pdf>
11. Abracon, *ACH*. <https://abracon.com/Oscillators/ACH.pdf>
12. Texas Instruments, *Simultaneous-Switching Performance of TI Logic Devices*, SZZA038B. <https://www.ti.com/lit/pdf/szza038>

## Annexe : script

Python 3, sans dépendance, quelques secondes. Il produit les tables des sections 4 et 5 (pour la section 5, la table montre la moitié de sa sortie).

```python
import cmath, math

def poles(R, L, C):
    a = R / (2 * L)
    d = cmath.sqrt(a * a - 1 / (L * C) + 0j)
    if abs(d) < 1e-6 * a: d = 1e-6 * a
    return -a + d, -a - d

def step(t, p, q):
    return 0 if t <= 0 else (1 + (q * cmath.exp(p * t) - p * cmath.exp(q * t)) / (p - q)).real

def ramp(t, p, q):
    return 0 if t <= 0 else (t + (q / p * (cmath.exp(p * t) - 1) - p / q * (cmath.exp(q * t) - 1)) / (p - q)).real

def impulse(t, p, q):
    return 0 if t <= 0 else (p * q * (cmath.exp(p * t) - cmath.exp(q * t)) / (p - q)).real

def dip(R, L, C, tr):
    """Deepest return below the final level (fraction of the swing); tr = 10-90 %."""
    T = tr / 0.8
    p, q = poles(R, L, C)
    end = T + min(8 * 2 * math.pi * math.sqrt(L * C) + 5 * R * C, 2e-6)
    n = 600
    top, worst = False, 0.0
    for i in range(1, n + 1):
        t = end * i / n
        y = (ramp(t, p, q) - ramp(t - T, p, q)) / T
        if y > 1: top = True
        elif top: worst = max(worst, 1 - y)
    return worst

def first_length(margin, tr, R, h, r=0.32, Cfix=11.0):
    lp = 0.2e-9 * math.log(2 * h / r)                      # H/mm
    cp = 2 * math.pi * 8.854e-15 * 1.5 / math.acosh(h / r)  # F/mm, eps_eff 1.5
    over = lambda mm: dip(R, mm * lp, mm * cp + Cfix * 1e-12, tr * 1e-9) > margin
    lo, hi = 0, 10
    while not over(hi):
        lo, hi = hi, hi * 1.3
        if hi > 3000: return None
    while hi - lo > 5:
        mid = (lo + hi) / 2
        lo, hi = (lo, mid) if over(mid) else (mid, hi)
    return 5 * round(hi / 5)

M = {"PHI2 65C02 (0,08)": 0.08, "65C22S (0,20)": 0.20, "74HC bas (0,27)": 0.27,
     "seuil 0,3 VDD (0,30)": 0.30, "mi-course (0,50)": 0.50}
def fmt(x): return "jamais" if x is None else f"{x/10:g} cm"
def table(title, rows):
    print("\n##", title)
    print("cas | " + " | ".join(M))
    for name, kw in rows:
        print(name, "|", " | ".join(fmt(first_length(m, **kw)) for m in M.values()))

base = dict(tr=3, R=50, h=5)
table("fronts", [(f"tr={t} ns", {**base, "tr": t}) for t in (3, 5.5, 8, 10, 15, 100)])
for tr in (3, 5.5):
    b = {**base, "tr": tr}
    table(f"R, tr={tr}", [(f"R={R}", {**b, "R": R}) for R in (20, 35, 50, 75, 100, 130, 250)])
    table(f"C, tr={tr}", [(f"Cfix={c} pF", {**b, "Cfix": c}) for c in (5, 8, 11, 20, 35, 60)])
    table(f"h, tr={tr}", [(f"h={h} mm", {**b, "h": h}) for h in (1, 2, 5, 10, 25)])
    table(f"Dupont r=0.18, tr={tr}", [(f"h={h}", {**b, "h": h, "r": 0.18}) for h in (5, 25)])

print("\n## amplitude du creux, R=50 h=5 Cfix=11")
for tr in (3, 5.5, 10):
    for mm in (50, 100, 200, 300, 600):
        lp = 0.2e-9 * math.log(10 / 0.32); cp = 2 * math.pi * 8.854e-15 * 1.5 / math.acosh(5 / 0.32)
        L, C = mm * lp, mm * cp + 11e-12
        print(tr, mm, f"L={L*1e9:.0f}nH C={C*1e12:.1f}pF zeta={25*math.sqrt(C/L):.2f} f0={1/(2*math.pi*math.sqrt(L*C))/1e6:.0f}MHz dip={dip(50,L,C,tr*1e-9):.2f}")

def bounce(N, L, tr, R=50, CL=15e-12, V=5):
    """Peak voltage across the supply-loop inductance L when N outputs rise together."""
    T = tr / 0.8; C = N * CL
    p, q = poles(R / N, L, C)
    end = T + min(4 * 2 * math.pi * math.sqrt(L * C) + 5 * R * CL, 1e-6)
    return V * L * C * max(abs(impulse(end*i/4000, p, q) - impulse(end*i/4000 - T, p, q)) / T for i in range(1, 4001))

print("\n## ground bounce : V sur la boucle d'alim (la masse en porte la moitie)")
for tr in (3, 8):
    for N in (1, 4, 8):
        cells = [f"cap {d} mm: {bounce(N, (20+10+d)*1e-9, tr*1e-9):.2f}" for d in (0, 10, 25, 50, 100, 200)]
        cells += [f"sans, {D} mm: {bounce(N, (20+D)*1e-9, tr*1e-9):.2f}" for D in (300, 1000)]
        print(f"tr={tr} N={N} |", " | ".join(cells))
```
