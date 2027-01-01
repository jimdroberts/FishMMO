# Character models

Everything here is loaded by the client only. The buttons named below are in the FishMMO Dashboard under
**Core > Maintenance > Characters**. All of them can be run again at any time: what exists is updated in place.

| Folder | Holds |
|---|---|
| `HumanoidMale`, `HumanoidFemale` | The two bodies every playable race shares: skeleton, animations, body and human head. |
| `Races/<Race>` | A race's own heads and skin on those bodies. |
| `Armor/<Set>` | Armor sets, one model per slot, worn by every body. |
| Others | Mounts and wildlife. |

## Adding an armor set

1. Fit each piece to the male body in Blender: one mesh per piece, skinned to that body's own skeleton, exported as tall as the
   body (1.8 m) with the same bone names. One set fits everyone, by shape keys on each piece:

   | Shape key | The piece's shape on |
   |---|---|
   | `Female` | the female body, as seen on the male skeleton |
   | `Thin`, `Heavy`, `Muscular` | the male body with the shape key of the same name at 1 |

   A piece without one of them is worn as it was made.
2. Make a folder `Armor/<Set>` and put the files in it, named like this:

   ```
   <Set>/<Set>_BaseColor.jpg              the picture every piece is drawn with
   <Set>/<Set>_<Slot>.png                 each item's icon, 128 x 128 (optional)
   <Set>/<Set>_<Slot>.fbx
   ```

   The slots are `Head`, `Chest`, `Shoulders`, `Hands`, `Legs` and `Feet`. A set may leave some out.
3. Press **Import Armor Sets**.

The first run writes `<Set>/<Set>.asset`. It names the item each piece belongs to and says what the piece does to the body:

- **Item Name**: the item that is drawn with this piece. An item that does not exist yet is made; one that does keeps its price
  and attributes.
- **Hidden Regions**: the parts of the body the piece covers completely. They are not drawn while it is worn, so skin cannot
  show through.
- **Worn Shapes**: shapes the wearer's head takes, such as `EarsTucked` under a hood.

Change those and press the button again. A piece on the wrong skeleton or at the wrong size is refused, and the log says why.

## Adding a race's head

1. Fit the head to the body's neck in Blender: one mesh, skinned to the bodies' skeleton, at the bodies' size. Long ears need a
   shape key named `EarsTucked`.
2. Make a folder `Races/<Race>`, named exactly like the race's template, with `<Race>Male_Head.fbx` and
   `<Race>Male_Head_BaseColor.jpg`, and the same for `Female`. A gender without files wears the human head. A
   `<Race>Male_Head_SkinMask.png`, white where the picture shows skin, keeps eyes and tusks from being tinted with the skin.
3. Press **Build Humanoid Models**. It makes the race's bodies and gives them to the race.
4. Set **Base Color** on `<Race>Male_Body.mat` until the body matches the head's neck. It is not touched again. It
   tints only what the body's own `_SkinMask.png` marks as skin.

NPCs of a race use the same bodies, so they get the head too.

## How a surface takes the light

A picture says what colour a model is. How rough each part is, where it is metal, and its fine relief (pores, weave, creases) are
worked out from that picture when the model is imported, so a new model needs nothing more. They end up in one texture beside
the picture, `<Name>.surface`. The file is only a line of text. Select it to see its settings in the Inspector:

- **Kind**: what most of the model is made of: skin, fur, scales, cloth, leather, wood, metal. The importer guesses it from the
  folder and the name.
- **Find Metal**, **Find Leather**: bare grey in the picture is metal, dark brown is leather.
- **Areas**: parts made of something else, by where they are in the picture, by their colour, or by where they are on the model
  (an eye).
- **Relief**, **Grain**, **Smoother**: how strong the relief from the picture is, how strong the material's own grain is, and how
  shiny all of it is.

Press Apply to see the change. To use a map made by hand, put it beside the picture under one of these names. It replaces that part and
leaves the rest: `<Name>_Normal.png` (OpenGL, green up), `<Name>_Roughness.png` or `<Name>_Smoothness.png`, `<Name>_Metallic.png`,
`<Name>_Occlusion.png`.

The importers do this for each model they import. **Refresh Model Surfaces** does it for every model at once, without importing
them again. Paint no light or shadow into a picture: only its fine detail becomes relief, but painted light stays in the colour.

## What a new character wears

The **Starting Equipment** list on the race's template. Character creation and the character list show it.
