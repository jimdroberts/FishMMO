# Tutorial module

**Short description:** A short playable prologue for a playable race. A new character begins in it unless **Skip Tutorial**
is ticked at creation: a film of who they are, a run from raiders over broken roofs, a weapon and a first ability, two easy
fights, a small shop and a crafting table, and a crossing to the starting location picked at creation. Everybody plays in
one copy of the scene and nobody meets anybody in it.

| | |
|---|---|
| **Module id** | `tutorial` (`TutorialModule`) |
| **Assemblies** | `FishMMO.Tutorial`, `.Server`, `.Client`, `.Bot`, `.Editor` (the scene), `.Content.Editor` (the data, the checks), `.Tests` |
| **Depends on** | The core, Abilities, AbilityCrafting, NPCs, Commerce, Factions and Wildlife (a prologue's enemies and chasers may be animals); the database's `ICharacterTutorialService` |
| **Depended on by** | None |
| **Remove together with** | Nothing; characters then start at their starting location with no weapon and no first ability |

## Folders

```
Assets/FishMMO/Modules/Tutorial/
├── Runtime/          TutorialTemplate, TutorialStep, TutorialStage (the scene's places), TutorialBroadcasts, TutorialProgress
├── Server/           TutorialSystem (+ .Steps, .World, .Choice), TutorialRules, TutorialCreation, TutorialPersistence, TutorialHarmRelation
├── Client/           UITKTutorial (instructions, cards, films), UITKTutorialWindow (ability choice, field guide), TutorialClient
├── Bot/              TutorialBot: a test client that plays a tutorial from start to finish (-botTutorial)
├── Editor/HarrowsEnd/, LanternBoughs/, BlackQuarry/   the Human, Elf and Orc scenes' builders
├── Editor/Content/   TutorialPrologue (the lessons, the same for all), one file of words for each race, TutorialContent (writes the assets), Dashboard entries, TutorialCheck
├── Templates/        the tutorials, their enemies, loot and shopkeepers
└── Tests/
```

## How it works

- **A tutorial is data**: a `TutorialTemplate` is a race's scene, weapon, starting abilities and an ordered list of
  `TutorialStep`s. A step has one goal (`TutorialGoal`), a text, a later hint, and optionally a place, an enemy or a window.
  `[Jump]` in a text is drawn as the key the player has bound.
- **The server judges** every goal that hands something out or changes the character, from the character's own state (worn
  item, known effect, hotkey bar, place). A window opened or a card read is the client's word, which gains nothing.
- **Checkpoints:** a player who dies or comes back goes on from the last one. In the first part a fall puts them back on
  the last ledge they stood on.
- **Nobody is stuck:** missing coins are lent once for each thing to buy; an enemy's last blow is spared, it backs off and
  the player is healed; an item is not handed out twice.
- **A race without a scene** (`SceneName` empty) sends its new characters straight to the starting location, where they
  pick the same starting ability and get the same weapon as a player who skips.

## One scene, every player alone

What belongs to one player (their body, enemies, the weapon on the ground) is listed in `PrivateObjects` before it is
spawned. The world's interest condition withholds it from everybody else, `PrivateObjectHarmRelation` keeps two players'
things from harming or noticing each other, and `Interactable.CanInteract` refuses the use of another player's. Shopkeepers
and the crafter belong to nobody and serve everybody. The chasers of the first part are drawn by each player's own client.

## Core seams it uses

| Seam | What the module does |
|---|---|
| `CharacterCreationContributor` | `TutorialCreation` records the choice and starts the character in the tutorial's scene. |
| `PrivateObjects` | Whose each object is. |
| `[assembly: HarmRelation]` | `TutorialHarmRelation` (order 20): enemies never land the last blow. |
| `RuntimeNpcSpawner.TrySpawn` (`beforeSpawn`) | Enemies are made private before anybody can observe them. |
| `BindPointRespawn.FirstRedirector` | A death in the tutorial goes back to the checkpoint. |
| `WorldCameraHold` | The films take the camera. |
| `SceneServer_Systems`, `ClientWorldGUI_Panels` labels | `TutorialSystem.asset`; `UITutorial.prefab`, `UITutorialWindow.prefab`. |
| `CharacterMenuEntries` | Field Guide, Leave Tutorial, Starting Ability. |
| `BotErrands` | `TutorialBot`. |

Progress is one row a character in `character_tutorial` (state, step, what was handed out, tips seen).

## Making another race's tutorial

1. Build a scene with a `TutorialStage` at its root: the markers, ledges, way and film cameras. It must be listed in the
   world scene details with a respawn position named `Start`.
2. Add the race's words, enemies and chasers as a `TutorialPrologue` beside the others in `Editor/Content` and to `TutorialContent.Prologues`,
   then run **Build Tutorial Content** on the Tutorial Tools page.
3. Run **Check Tutorials** on the Tutorial Tools page.
4. Let a bot play it: `-botTutorial -botWorld full -botRace <race>`. Exit code 0 means it arrived at the starting location
   with the weapon worn and a starting ability; 6 means it was stuck, and the log names the step.

## License

This project is subject to the FishMMO project license.
