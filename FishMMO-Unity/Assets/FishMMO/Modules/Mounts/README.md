# Mounts module

**Short description:** Mounts (issue #109): the Mount Saddle equipment socket's saddles, the Mount ability that puts a player
on the mount its saddle names, how each mount moves (faster, leaping, climbing, flying), the mount drawn under its rider, the
Dismount effect, and the Stablemaster who sells them at a town's stables.

| | |
|---|---|
| **Module id** | `mounts` (`MountsModule`) |
| **Assemblies** | `FishMMO.Mounts`, `.Editor`, `.Tests` |
| **Depends on** | Buffs (a mount is a buff), Abilities (the Mount ability, the press override), Wildlife (the procedural bodies); the editor assembly also on Commerce, NPCs and World Design |
| **Depended on by** | Nothing |
| **Remove together with** | Nothing: without it the saddle socket stays empty and nobody sells mounts |
| **Added** | Issue #109 |

## How it works

- **A mount is a buff.** `MountBuffTemplate` (one asset per mount) carries the motion (`MountMotion`: ground speed, jump
  height, leap, steepest slope, flight) and the body. Riding = holding the buff; removing it dismounts. It lasts until
  removed (`BaseBuffTemplate.LastsUntilRemoved`: no expiry, saved with the character, so a rider logs back in mounted) and
  ends when its rider acts (`BreaksOnAction`).
- **Nothing on the wire.** The motor (`KCCController`) asks the core seam `ICharacterMount` (this module's `MountController`, a
  part on every player) for the active mount's motion at the start of every input and motor step. It reads the buff set, which
  is reconciled to the owner, so the server and the owner move the rider identically. A flying mount flies whenever it is
  off stable ground, which is motor state too. Observers see the mount through the buff list they already receive.
- **The saddle** (`SaddleTemplate`, socket `ItemSlot.MountSaddle = 10`) names the mount. The **Mount ability**'s
  `MountAction` applies the saddle's mount buff to its caster (predicted, through `ApplyBuffAction`); `CanMountCondition`
  refuses it with no saddle, in combat, swimming or climbing, dead, or indoors/underground. Pressed while mounted it
  dismounts at once instead of casting (`MountPressOverride`, through the Abilities module's `AbilityPressOverrides`).
- **Getting off**: casting anything (BreaksOnAction), pressing Mount again, clicking the buff off, swimming
  or taking hold of a ladder (the motor), the saddle coming off (equipment events), a damaging hit (`ICharacterDamageController.OnDamaged`),
  a roof or a cave overhead (`MountShelter`, checked by the server every 8 ticks), and death (buffs are cleared).
- **Flight costs stamina**: `FlightStaminaPerSecond` each second aloft, twice that sprinting; with none left the
  mount glides (`MountMotion.GlideSinkSpeed`, a share of its speed, no climbing) until it lands.
- **Drawing.** `MountController` builds the mount's procedural body (`WildlifeBodyMesh`, the wildlife material) under the
  rider's mesh root on every client, poses its legs (and a dragon's wings) from how fast the rider really moves, sits the rider
  astride (`CharacterAnimationController.SetRiding`: the `Ride` clip, hips raised to `MountRules.SaddleHeight`) and raises the
  name plate with it.
- **A modelled mount** (the Dragon, the Horse, the Cow, the Llama, the Giant Frog). A mount template with a `Model` (a prefab carrying `MountModel`) is drawn as that model
  instead: `MountFigure` plays its clips by what is seen of its motion (`MountGaits`: idle, walk, trot, gallop, and in the air
  beating, hovering or gliding), at the rate that keeps planted feet planted, leans it to the slope under its feet with the
  saddle kept over the rider, and moves the rider with the saddle bone's stride. The prefab is fetched the first time a client
  sees one ridden; the procedural body stands in until it arrives. The server never loads it.
- **A mount that leaps** (a `MountModel` with a `Leap`, the Giant Frog). Off the ground its jump is one clip, push to touchdown,
  placed by how fast it is seen to rise and fall (`MountGaits.LeapPhase`), so the top of the clip is the top of the jump. Down
  again it settles once where it stands, or is away in its next hop. The owner and everyone watching use the same look at the
  ground (`MountFigure.Watch`); nothing is sent for it.
- **The rider on a modelled mount** (`RiderPose`, over the `Ride` clip, for riders on screen). The hips follow the `Saddle` bone;
  `MountGaits.AskOfRider` says what each gait asks (upright at the walk, posting at the trot, a half seat at the gallop) and the
  spine shares the lean while the head stays up. A model that names `LeftStirrup`/`RightStirrup` and `LeftRein`/`RightRein` also
  gets the feet stood in its stirrups and the fists closed on its reins, whatever the rider's size; one without them leaves the
  legs and hands as the clip has them.

## NPC riders

A town guard on patrol rides a race-fitting mount, gets off to fight and back on after. The same buff, the same drawing:

- **Getting on** is the server brain's (`AIController.MountUp`, rules in `NpcRiding`): the spawn entry's mount
  (`NPCSpawnableSettings.Mount`, copied to `AIController.RideMount`) is applied as a buff through the NPC's buff controller, so
  observers see it in the buff list they already receive. Refused while dead, fighting or still flagged in combat, swimming or
  climbing, or under a roof (a refusal under a roof is remembered for 3 m, so asking again on every patrol step is cheap).
  No saddle: the spawn entry names the mount. `MountUp` is idempotent; `Dismount` removes the buff.
- **Speed**: `AIController.WalkSpeed`/`RunSpeed` multiply by the mount's ground speed factor (`MountSpeedMultiplier`, read
  through `ICharacterMount`). The NavMesh agent's pace is set only at state changes, so whenever an NPC's mount comes or goes,
  by any path, the module re-scales the pace the current state set (`IMountRider.OnMountChanged`).
- **Getting off by itself**: a damaging hit and casting (BreaksOnAction) as for players; death and a full NPC buff pool drop
  the buff; and the part's server check, every 30 ticks while it rides, gets it off when its brain swims or climbs
  (`IMountRider.RidingBlocked`) or a roof is overhead, the roof asked only after it has moved 4 m since the last look.
- **Cost**: `MountController` is a part on every NPC (declared for `NPC` beside the player declaration). On the server it hooks
  the tick only while its NPC rides, armed and disarmed by the module's buff add/remove hooks; on foot it costs nothing per tick.
  On a client it is one allocation-free buff lookup per frame (`MountRules.ActiveMount` asks the set for each loaded mount by ID
  instead of walking the sorted dictionary, whose enumerator allocates). The server strips NPC models; nothing here needs one.
- **Drawing**: the part draws an observed NPC exactly as another player: the body under its mesh root, the rider astride
  through its `CharacterAnimationController`, the legs paced from how fast its drawn figure is seen to move
  (`MountRules.SeenGroundSpeed` on the mesh root, which its network transform moves), the `NameLabels` plate raised.

## The roster (MountContentBuilder: distinct traits, tune freely)

| Mount | Speed | Trait | Saddle price |
|---|---|---|---|
| Cow | +30% | the cheap starter | 50 |
| Llama | +40% | walks slopes up to 75° (60° on foot) | 120 |
| Horse | +70% | jumps 1.3× high | 250 |
| Giant Frog | +20% | jumps 2.5× high and leaps 6 m/s forward | 300 |
| Dragon | +40% | flies at 15 m/s (sprint ×2, capped at 18), 3 stamina/s, glides when spent | 2000 |

## Folders

```
Assets/FishMMO/Modules/Mounts/
├── Runtime/    FishMMO.Mounts          MountsModule (+ the part declaration and the static hooks), MountBuffTemplate,
│                                       SaddleTemplate, MountController, MountModel + MountFigure (a modelled, animated mount),
│                                       MountRules, MountShelter, MountPressOverride,
│                                       ECA/ (MountAction, DismountAction, CanMountCondition)
├── Editor/     FishMMO.Mounts.Editor   MountContentBuilder (Dashboard > Mounts > Build mounts; batch
│                                       -executeMethod FishMMO.Shared.MountContentBuilder.BuildBatch),
│                                       MountModelBuilder (a rigged FBX's import, its prefab, material and Addressables entry) and the
│                                       DragonModel, HorseModel, CowModel, LlamaModel and GiantFrogModel it is given,
│                                       StablemasterService (the Stablemaster among the towns' service NPCs)
├── Prefabs/    a stablemaster.prefab (the general merchant's recipe, the Stablemaster's stock)
├── Templates/  Mounts/, Saddles/, Abilities/Mount, Events/ (Mount Event, Dismount), Premade/Premade Mount, NPCs/Stablemaster
└── Tests/      FishMMO.Mounts.Tests    MountsModuleTests, MountContentTests, MountFigureTests, MountRiderLiftTests, RiderPoseTests,
                                        NpcRidingTests
```

The dragon's mesh and texture are Ungh's (`Assets/Prefabs/Client/Models/Dragon`, licence record in `Licenses/`); its skeleton,
skinning and clips are made by `BuildTools/DragonRig`. The horse was made with Tripo, and its skeleton, saddle and clips are made by `BuildTools/HorseRig`. The cow, the llama and the frog were made with Tripo too; their skeletons, skinning,
saddles, reins and clips are made by `BuildTools/MountRig`.

Core tests: `Tests/UnitTests/Prediction/MountMotionTests.cs` (flight and glide), `KCCGroundSpeedTests` (mount speed cases).

## Core seams it uses

| Seam | What the module does |
|---|---|
| `ICharacterMount` / `MountMotion` (core, `Shared/Core/Entity/Mount`) | `MountController` answers it; the motor reads it; an NPC brain reads the speed and the roof (`IsSheltered`) through it. |
| `IMountRider` (core, `Shared/Core/Entity/Mount`) | An NPC's brain answers it: whether it swims or climbs, and the pace re-scale when its mount changes. |
| `ItemSlot.MountSaddle` (core) | The saddle socket; the character sheet draws it (`slot-saddle`). |
| `CharacterAnimationController.SetRiding` / `CharacterAnimationSet.Ride` (core) | The rider astride. |
| `AbilityPressOverrides` (Abilities) | Mount pressed while mounted dismounts. |
| `BaseBuffTemplate.LastsUntilRemoved` (Buffs) | A mount never runs out and is saved. |
| `PointOfInterestServiceNpcs` (World Design editor) | `StablemasterService` registers the Stablemaster: kept by every friendly site that lays stables, standing before their door, and by every capital. |

## The Stablemaster

Every site that lays a **Stables** building (towns, villages, farmsteads, castles; not hostile sites) gets one Stablemaster
spawner 2.5 m out from its first stable door, taking the site's race; every capital keeps one too (at its stables, or on a
drawn spot when it laid none). It is one of the towns' service NPCs (World Design's `PointOfInterestServiceNpcs`). It sells the five saddles, the **Mount** premade and the
**Dismount** effect (crafted onto any attack at an Ability Crafter). Cut scenes get their Stablemaster at the next re-cut.
