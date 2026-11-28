# Gloub Village

Un village de **Gloubs**, petites créatures végétales, qui vivent en autonomie. Chaque Gloub gère ses besoins (eau, nourriture, sommeil, amitié) grâce à une IA **GOAP** (Goal-Oriented Action Planning) et a une personnalité de type **MBTI** qui change ses choix.

- 8 Gloubs : Glim (ENTJ), Nuage (INFP), Pépin (ISTP), Lune (ENFJ), Mochi (INTP), Kiki (ISFP), Bleuet (INFJ), Pompom (ESTJ).
- 4 traits de 0 à 100 : Sociabilité (introverti ↔ extraverti), Imagination (pragmatique ↔ imaginatif), Rationalité (empathique ↔ logique), Organisation (spontané ↔ organisé).
- Les besoins baissent avec le temps. Le planificateur A* choisit une suite d'actions (aller au puits, cueillir un fruit, dormir, discuter avec un ami...) et l'agent replanifie quand la situation change. Les amitiés évoluent au fil des conversations.

## Version

- Unity **6000.3.28f1**, **URP 17.3.0**, AI Navigation 2.0.16 (NavMesh), Input System 1.20.1.

## Ouvrir / lancer

1. Ouvrir le dossier avec Unity Hub (Unity 6000.3.28f1).
2. Ouvrir `Assets/Scenes/GloubVillage.unity` puis Play.
3. Pour reconstruire le village : menu **Gloub › Build Village Scene** (ou **Gloub › Build Village and Simulate**).

`Assets/Scenes/GloubShowcase.unity` présente le modèle du Gloub seul.

## Scripts principaux

- `Assets/Gloub/AI/GOAP/` : cœur GOAP (`WorldState`, `GoapAction`, `GoapGoal`, `GoapPlanner` en A*, `GoapAgent`)
- `Assets/Gloub/AI/` : `GloubNeeds` (besoins), `GloubPersonality` (traits MBTI), `PersonalityActions` et `VillageActions` (actions), `FriendshipSystem`, `GloubVillager`, `GloubMover` / `GloubLocomotion` (déplacement NavMesh), `GloubAgentUI` (étiquettes)
- `Assets/Gloub/Village/` : lieux du village (`WaterSource`, `FruitBush`, `HomeBed`, `SocialSpot`), `VillageController`, outils de capture vidéo
- `Assets/Gloub/Scripts/Editor/GloubBuilder.cs` : génère le modèle du Gloub (maillages, matériaux, prefab)

## THE GLOUB EXPERIMENT (série TikTok)

Mode à part, conçu pour être enregistré en 9:16. Un seul Gloub arrive dans un monde vide et gris. Ce sont ses vrais besoins (faim, soif, stress, énergie, santé) et l'IA GOAP qui le font agir : il cherche de la nourriture, de l'eau ou un abri, s'assoit ou s'allonge quand il n'en peut plus, et meurt pour de vrai. Rien n'est pré-animé.

Sans rien autour de lui, il passe naturellement par **STRESSED → HUNGRY → STARVING → DEHYDRATED**, puis meurt de **Dehydration**. L'écran affiche la cause réelle calculée par la simulation, et le temps de survie en jours / heures de simu.

Objectif de la série : chaque jour, le commentaire le plus liké ajoute **un** élément, jusqu'à une population stable (ou jusqu'à tout perdre).

### Lancer le mode

Dans l'éditeur Unity (6000.3.28f1) :

1. Menu **Gloub › Experiment › Build Experiment Scene** (crée / met à jour `Assets/Scenes/GloubExperiment.unity`).
2. Ouvrir cette scène et lancer Play.
3. Pour un enregistrement TikTok : fenêtre en 9:16 (F2 cycle 576×1024, 720×1280, 1080×1920), ou lancer le player avec `-expRes 1080x1920`.

Le player Windows se trouve dans les [releases GitHub](https://github.com/DorianG-Epitech/GloubVillage/releases). Dézipper et lancer `GloubExperiment.exe`. Pour forcer le format vertical :

```
GloubExperiment.exe -expRes 1080x1920
```

Pour repartir d'un monde vide (épisode 1) :

```
GloubExperiment.exe -expFresh -expRes 1080x1920
```

### Raccourcis

| Touche | Action |
| --- | --- |
| **Tab** | Ouvrir / fermer le menu **Add element** |
| **N** | Faire arriver un nouveau Gloub (la tombe du précédent reste) |
| **Espace** | Pause / lecture |
| **1 / 2 / 3 / 4 / 5** | Vitesse ×1, ×2, ×5, ×10, ×50 (quelques jours de simu tiennent dans ~30 s de vidéo) |
| **H** | Masquer les boutons (garde le HUD de la série) |
| **I** | Masquer le panneau d'inspection |
| **F1** | Masquer tout le HUD (pour une prise de vue brute) |
| **F** | Passer au Gloub suivant |
| **G** | Cadre tout le groupe |
| **C** | Revenir au suivi auto |
| **O** | Orbite cinématique lente |
| **ZQSD / WASD** | Déplacer la caméra (annule le suivi) |
| **A / E** | Tourner, molette zoomer, clic droit orbiter |
| **F2** | Changer la résolution 9:16 |
| **F5** | Relancer la scène |
| **Échap** | Fermer le menu ou la carte de mort |

L'interface de ce mode est en anglais (titre de la série, états, cause de la mort).

### Ajouter un élément (sans coder)

Deux façons, équivalentes :

1. **En jeu :** Tab, taper le `@pseudo` du commentaire, choisir l'élément. Cocher *Save to experiment.json* pour le retrouver au prochain lancement.
2. **Fichier :** `StreamingAssets/experiment.json` (à côté du player : `GloubExperiment_Data/StreamingAssets/experiment.json`). Exemple :

```json
{
  "title": "THE GLOUB EXPERIMENT",
  "seed": 1,
  "episode": 2,
  "previousDeaths": 1,
  "startGloubs": 1,
  "startSpeed": 1,
  "slowMotionOnDeath": true,
  "pauseOnDeath": false,
  "elements": [
    { "type": "berry_bush", "by": "@lucas_92", "day": 2 }
  ]
}
```

`previousDeaths` reprend le compteur « Gloubs lost » des épisodes précédents. `episode` affiche « EPISODE N » sous le titre. On peut aussi passer un autre fichier avec `-expConfig chemin/experiment.json`.

Catalogue : `berry_bush`, `fruit_tree`, `pond`, `river`, `shelter`, `campfire`, `stone_tools`, `seeds`, `medicinal_herb`, `male_gloub`, `female_gloub`, `predator`, `disease`, `rain`, `heatwave`, `cold_snap`, `lightning_storm`, `meteor`, `new_gloub`.

Le Gloub #2 (et les suivants) arrive à côté de la tombe, qui reste en place.

### Options en ligne de commande

| Option | Effet |
| --- | --- |
| `-expFresh` | Ignore les éléments déjà sauvés, monde vide |
| `-expConfig <fichier>` | Charge un autre `experiment.json` |
| `-expSpeed <n>` | Vitesse de départ (1, 2, 5, 10, 50…) |
| `-expRes 1080x1920` | Force la résolution |
| `-expHideControls` | Cache les boutons dès le départ (idéal pour filmer) |
| `-expSmoke <dossier>` | Capture un PNG à chaque état, plus la carte de mort, puis quitte |
