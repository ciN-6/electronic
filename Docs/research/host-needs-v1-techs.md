# Ce que l'hôte doit fournir pour les 11 techs de la V1

Relevé du 2026-12-26, tiré du code de la V1 (`6502-builder`, d64d345) et comparé aux contrats de la V2 (`electronic`).
Il dit **ce qu'il faut**, pas comment le construire.

## La règle de tri

> L'hôte ne connaît que ce qu'il fait lui-même : placer les pièces, calculer le circuit, sauvegarder la Build, disposer les panneaux.
> Tout le reste va dans le mod.
>
> Ce qui se passe **dans** une pièce va dans le mod ; ce qui se passe **entre** les pièces va dans l'hôte.

- **Compris** : l'hôte agit dessus, donc il doit savoir ce que c'est.
- **Transporté** : l'hôte passe ou garde une valeur sans savoir ce qu'elle veut dire.
- **Dans le mod** : l'hôte n'a rien à fournir.

**Tech** : la première qui en a besoin.
1 *A hard-wired NOP* · 2 *A ROM full of instructions* · 3 *Assembly* · 4 *Hello, one line* · 5 *Hello, two lines* · 6 *Subroutines and stack* · 7 *RAM for the stack* · 8 *Quiet power* · 9 *A clean 1 MHz clock* · 10 *Waiting on the LCD* · 11 *A message in memory*

## 1. Transporté par l'hôte

| # | Besoin | À quoi ça sert dans `core` | Tech |
|---|---|---|---|
| T1 | **Reading** : ce qu'une pièce affiche ou mesure. Sa puce l'écrit ; son dessin, les validations et les panneaux le lisent | Texte affiché par le LCD, courbe de l'oscilloscope, cycles notés par l'Arduino pour la Console | 1 |
| T2 | **Données gardées avec une pièce** : lues par sa puce, changées par un mod en une étape qu'on peut défaire, sauvegardées avec la Build | Programme de l'EEPROM et sa source assembleur | 2 |
| T3 | **Grade** de la pièce, donné à sa puce | Fréquence de l'horloge, bande passante de l'oscilloscope | 1 |
| T4 | **Texte complété par un mod** : l'hôte met en page l'explication et demande au mod la figure ou la valeur nommée | Pinouts colorés selon le câblage, prix cités dans un texte | 1 |
| T5 | **Niveaux des broches** d'une pièce placée, donnés à un panneau à chaque image | Face de l'Arduino | 1 |
| T6 | **Images PNG** dans le dessin d'une pièce : le mod fournit le fichier et sa place, l'hôte le charge une fois et l'affiche. Une image manquante refuse le mod ; les broches viennent toujours des coordonnées, jamais de l'image | *Ajout pour les moddeurs* : `core` dessine tout par traits | aucune |

**Le Reading ne sert pas à lire le bus.** Les puces et les validations lisent les broches directement (ADR-0019, ADR-0030), et un panneau aussi avec T5. Le Reading contient seulement ce que les broches ne disent pas. Sa place en mémoire est réservée une fois, avant la simulation.

## 2. Compris par l'hôte, dans un contrat

| # | Besoin | Pourquoi l'hôte doit le comprendre | Tech |
|---|---|---|---|
| C1 | **Boîtier libre** : le mod place ses broches et ses trous où il veut, les deux dans une même pièce | Il branche les pièces | 1 |
| C2 | **Câble** à plusieurs conducteurs | Il trace les fils et les relie | 1 |
| C3 | **Vue complète de la Build** : place des pièces, broches reliées par un fil ou par le même métal, valeur des contrôles, nom donné par le joueur | Il est seul à la connaître | 1 |
| C4 | **Commandes ouvertes aux mods** : régler un contrôle, mettre ou couper le courant | Il est seul à changer la Build | 1 |
| C5 | **Panneau en plusieurs copies**, avec son menu | Il dispose les panneaux | 1 |
| C6 | **Textes qui suivent la langue** sans refaire le panneau | Il tient les langues | aucune |
| C7 | **Sommeil** d'une puce non sélectionnée | Il réveille les puces | 2 |
| C8 | **Contrôle plus souple** : beaucoup de positions, une valeur de départ, une place facultative sur la pièce | Il reçoit le geste et garde la valeur | 4 |
| C9 | **Résistance variable** réglée par un contrôle | Il calcule le circuit | 4 |
| C10 | **Seuils propres à une broche** | Il décide si une broche lit 0 ou 1 | 4 |
| C11 | **Tension** d'une broche, lue par la puce | Il la calcule | 4 |
| C12 | **Forme du signal** sur une broche : une puce peut demander comment la tension a changé (montée, rebond, fausse impulsion), pas seulement sa valeur finale | Il est seul à connaître la longueur des fils et ce qui y est branché | 8 |
| C13 | **Capacité** d'une pièce : le mod donne sa valeur et les deux pattes de la pièce entre lesquelles elle se trouve | Il calcule le circuit, donc l'effet de la capacité | 8 |
| C14 | **Vitesse de front** d'une sortie, en nanosecondes : le temps qu'elle met à passer de 0 à 1 | Il calcule le rebond d'un fil et le ground bounce | 8 |

## 3. Compris par l'hôte, sans contrat

| # | Besoin | Tech |
|---|---|---|
| P1 | **Gestes du Workbench** : défaire et refaire, tourner, coudes et bouts de fil, nommer une pièce, menu du clic droit | 1 |
| P2 | **Chauffe** d'une puce en contention, puce abîmée ou brûlée | 2 |
| P3 | **Rebond d'un fil trop long** (*ringing*), qui ajoute un front d'horloge : une formule, calculée au câblage | 9 |
| P4 | **Ground bounce** : quand beaucoup de sorties d'une puce montent ensemble, une formule donne le saut de sa masse, selon la capacité branchée entre son plus et sa masse et sa distance | 8 |

P3 et P4 sont des règles du moteur, à côté du solveur. Avec elles, aucune des 11 techs n'a besoin du solveur dans le temps.

Reste aussi une mesure à faire : la vitesse avec l'EEPROM, le 65C22 et le LCD branchés.

## 4. Dans le mod

L'hôte n'a rien à fournir de plus que les besoins ci-dessus.

- **Chaque pièce** : broches, prix, grades et leurs valeurs, dessin, code de la puce.
- **Animation du LCD** : sa puce fait le fondu des pixels et le clignotement du curseur, en temps simulé, et les écrit dans son Reading.
- **Programmateur** : une pièce avec 28 trous reliés à rien. La puce qu'on y plante n'a pas de courant, donc elle est hors du circuit. Il n'y a plus de « support » à connaître.
- **Oscilloscope** : écran, déclenchement, mesures, réglages. Sa sonde est un câble (C2) tiré entre ses broches et des trous, avec l'allure que le mod lui donne ; la masse se lit par la tension de sa broche (C11).
- **Breadboard alimentée** : une pièce à part, avec des trous et une alimentation, au lieu d'un grade.
- **Techs** : Hints, connexions attendues, message attendu par une validation du LCD.
- **Validations** : juges, métriques, essais.
- **Processeur** : table des opcodes, assembleur, désassembleur.
- **Panneaux** : Console, Editor, Control panel, faces, Datasheets, Tech tree, Opcode sheet, Calculator.

## 5. Ce que le joueur verrait changer par rapport à la V1

Le tri simplifie l'hôte, mais ces quatre points ne seraient plus comme en V1.

1. **Programmateur** : la puce s'y plante sur le Workbench. En V1, on pouvait aussi la déposer dans le Control panel.
2. **Breadboard alimentée** : une autre pièce dans le Shop, au lieu d'un meilleur grade de la breadboard.
3. **LCD brûlé** : il porte la marque de brûlure commune, que l'hôte dessine déjà, au lieu de la sienne.
4. **Sonde de l'oscilloscope** : elle se branche comme un câble, au lieu d'avoir son propre geste.

## 6. À ne pas reprendre de la V1

- **Générateur**, une validation qui envoie des signaux : aucune validation de `core` n'en a.
- **Source réglable par la puce** : aucune puce ne s'en sert. Le contraste du LCD se décrit avec une résistance fixe de 11 kΩ.
- **Plafond de vitesse d'une tech** : il vaut 1 partout et ne sert que de valeur citée dans les textes.

## 7. À vérifier ou à trancher

- **Formule du ground bounce** : à écrire et à essayer. Celle de la V1 ne tient compte que de la distance, pas de la capacité.
- **Capaciteur branché ailleurs qu'entre plus et masse** : sans effet jusqu'à M6. À dire au joueur comme une limite.
- **Spec V2 à corriger** : elle confie le rebond d'un fil au solveur, alors que P3 en fait une formule.
- **Programmateur en trous** : pas encore essayé. En V2, une breadboard a des trous mais aucune broche ; il suffit peut-être déjà.
- **Sonde en câble** : pas encore essayé. Le câble ne doit pas compter dans la longueur du fil mesuré, et la puce doit apprendre la distance entre ses deux bouts, que l'hôte connaît (C3).
- **Forme d'une pièce sauvegardée** : la spec V2 y compte la taille de la mémoire et le support. À revoir avec T2 et C1.

## 8. Ce que la suite de la roadmap ajouterait

- M5 : bouton pressé par une pièce ou une validation, rebond d'un contact.
- M6 : clavier du joueur envoyé à une pièce, hystérésis, délai de propagation d'une puce, et le solveur dans le temps, pour les capaciteurs qui se chargent et se vident (circuits RC).
- M8 et M9 : adaptateur série, pompe de charge et MAX232. La pompe de charge utilise le solveur dans le temps de M6.
- Plus tard : sketches écrits par le joueur, générateur de signaux.
- Plus tard : règles physiques ajoutées par un mod, quand un moddeur aura besoin d'un phénomène que l'hôte n'a pas. D'ici là, le mod donne les chiffres de ses pièces et l'hôte garde les formules.
