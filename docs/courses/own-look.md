# Give a course its own look

A course can bring its own flags, tee markers, grass, sand, trees and objects. They go in a folder called `look` inside the course's folder, so they travel along when you share the course. A course without that folder looks the way it always did.

![A tree of a designer's own, on their own sand](pictures/own-look-tree.jpg)

The look of the ground never changes how a ball bounces or rolls. That comes from the kind of ground and the green speed and firmness settings. Trees, objects, flagsticks and tee markers do change it: balls hit them.

## Start

1. On the **Courses** page, press **Design** next to your course, then **Open the look folder**. The game makes the folder, with a short text file that lists the names below.
2. Put your files in it.
3. Press **Check the look**. It says what it found and what is wrong.
4. Play the course. It doesn't have to be built again.

Trees, buildings and objects that more than one course can use are better kept in the [library](library.md). **Add from the library** copies them here.

To see a finished example, run [example/make_look.py](example/make_look.py) on a copy of one of your courses. It needs Python 3 and nothing else, and it replaces files of the same name in the look folder. In PowerShell, from this folder:

```powershell
python example\make_look.py "$env:USERPROFILE\AppData\LocalLow\Home Range\Home Range\courses\own-example-links"
```

## Files with fixed names

These work without any settings.

| File | What it does |
|---|---|
| `flag.png` | Your picture on every flag. See-through parts are cut away, so a pennant or a swallow tail works. |
| `flagstick.glb` | Your own flagstick |
| `marker.glb` | Your own tee markers |
| `marker-Back.glb` | Tee markers for one set of tees, here Back |
| `fairway.png` | Your own ground, one picture for each kind |
| `fairway_bumps.png` | Its normal map, if you have one (OpenGL style) |

Pictures can be `.png` or `.jpg`, up to 4096 pixels wide or high. The words on a flag read the right way from both sides.

Kinds of ground: `rough`, `fairway`, `green`, `sand`, `woodland` (the ground under trees), `fringe`, `tee`, `semi` (the first cut), `native` (tall grass), `path`, `beach` and `lawn`.

- A picture of the ground has to repeat without a seam. Take the light and shadows out of it, and leave out anything that stands out, or you will see it repeat.
- If you give only fairway, rough and green, the game mixes the fringe, tee and first cut from them.
- Mowing stripes are added by the game. Don't draw them.
- A player can still pick another grass in the menu. Your sand, paths, beach and woodland stay.

## look.json: colors, sizes and places

Everything else goes in `look.json`. All of it is optional.

```json
{
  "flag":   {"color": "#1f4fa8", "pole": "#ffffff", "width": 0.62, "height": 0.42, "top": 2.35},
  "tees":   {"Back": {"color": "#101820"}, "Front": {"model": "log.glb"}},
  "ground": {
    "fairway": {"picture": "fairway.png", "size": 1.6, "bladeHeight": 13, "stripes": 0.18},
    "sand":    {"color": "#d8c8a0"}
  },
  "objects": {
    "oak":   {"model": "oak.glb", "at": [[12.5, -80, 1, 90], [20, -75, 1.1, 10]]},
    "bench": {"model": "bench.glb", "at": [[-300, -196]]}
  },
  "trees":  {"conifer": ["oak"]}
}
```

**flag:** `color` colors the cloth, or tints your picture. `width`, `height` and `top` (the height of the top edge) are in metres. With `"cloth": false` there is only the flagstick, for a model that has its own basket or flag.

**tees:** one entry for each set of tees, by its name, or `all`. Give a `color` or a `model`.

**ground:**

| Setting | What it is |
|---|---|
| `picture`, `bumps` | File names, if they are not the fixed ones |
| `color` | The color seen from afar, and of the blades. Without it, the average of the picture is used. With a color and no picture, the game's own picture gets that color. |
| `size` | How many metres the picture covers |
| `bump` | How strong the normal map is, 0 to 3 |
| `bladeHeight`, `bladeWidth` | In millimetres. Only a look: the ball doesn't feel it. |
| `cover` | How much of the ground has blades, 0 to 1 |
| `lean` | How far the blades lean over, 0 to 1.5 |
| `stripes` | For the fairway: how strong the mowing stripes are, 0 to 0.6 |

Colors are written like `#1f4fa8`.

**objects:** each place is `[x, z, size, turn, up]`. x and z are metres east and north of the middle of the land, turn is in degrees, and up is metres above the ground. The last three can be left out.

**trees:** your objects take the place of the game's own trees of that kind, on the whole course. Kinds are `broadleaf`, `conifer`, `shrub` and `cypress`. Name several objects to mix them: `"conifer": ["oak", "maple"]`.

## Place trees and objects in Blender

It is easier to place things by eye. Use [the same steps as for the rest of the course](blender-and-unity.md#the-steps-in-blender) and these names:

| Name | What it is |
|---|---|
| `HR own oak` | A tree or object of your own. The word after `own` is its name. |
| `HR own oak.001` | Another one of the same. Blender makes this name by itself when you copy with Alt+D or Shift+D. |
| `HR flagstick` | Your flagstick, for every hole. It can stand anywhere. |
| `HR marker` or `HR marker Back` | Your tee marker, for all tees or for one set |

- All copies get the shape of the first one. To have two shapes, use two names.
- Put the origin at the foot of the object, and join its parts into one object (Ctrl+J).
- Each one stands on the ground at its spot. If you lift it 25 cm or more, it stays that high.
- They come back when you export the course again. If you delete one and import, it is gone from the course too.

When do you use `HR own`, and when a plain model? Use `HR own` for anything that repeats or that has leaves. The game draws thousands of them, and they can move in the wind. A clubhouse or a bridge can stay [a plain model](blender-and-unity.md#your-own-models).

## What a ball does

- **Solid parts** stop it. That is every part, except leaves. The sound comes from the name of the material, such as `wood`, `stone`, `metal` or `bark`.
- **Leaves** slow it or catch it, like the game's own trees. Leaves are materials with a word such as `leaves`, `needles`, `frond`, `flower`, `hedge` or `grass` in their name, and pictures with cut-out holes. A cut-out picture named `fence`, `net`, `wire` or `metal` stays solid.
- **The cloth of a flag** gives way: the ball loses its speed and drops.
- **A putt** rolls past objects without touching them, and the flag is taken out when you putt.
- A ball that stops in or under something solid is moved to open ground beside it. Branches above head height don't count.

If the game guesses wrong, say it in `look.json`: `"soft": ["my foliage"]` lists the materials a ball falls through, `"hold"` says how well leaves stop a ball (1 for a tree, 4 for a dense bush, 0 for not at all), and `"sway": false` keeps an object still in the wind. `"sway"` can also be a number from 0 to 1: how freely a plant moves compared with what the game would pick.

## Models

- `.glb` files, 1 unit is 1 metre, y is up in the file. Blender turns that the right way by itself.
- The foot is at 0, 0, 0. A flagstick stands in the middle of the hole.
- Color, color picture, metal, roughness, glow and cut-out transparency come across, as for [other models](blender-and-unity.md#your-own-models). Things that move in the wind use only color, color picture and cut-out, and their wood can have a normal map.
- Keep a tree under about 20,000 triangles, and under 5,000 if there are hundreds. A few hundred leaf cards with a picture of a twig look better than single leaves.
- From far away the game shows a picture that it makes of your tree. To use simpler models of your own instead, name the parts of the model with `LOD0`, `LOD1`, `LOD2` and `LOD3` at the end. Two to four levels work, and the last one is the one for far away. Trees and plants fade from one level to the next.

## Trees and plants in the wind

- Trees and plants higher than 2.5 metres sway like the game's own trees: stiff trunk, loose tips. Lower ones bend in the same gusts as the grass. Objects without leaves stand still.
- You don't have to do anything for this. The game works it out from the height and from the distance to the trunk.
- To say it yourself, give the corners of a tree an attribute called `_WIND` with three numbers from 0 to 1: how far the place goes with the wind (0 at the foot of the trunk, 1 at the loosest tips), how much it flutters (leaves only), and how light it is in the crown (1 outside, about 0.5 deep inside). Small plants don't use it.
- Blender only writes it if **Attributes** is ticked under Data, Mesh in the export window.
- `tree` in [example/make_look.py](example/make_look.py) makes a tree with four levels, bark with a normal map, and `_WIND`.
- [Tree files](tree-files.md) has the exact names, values, distances and limits.

These things, a fourth level and normal maps on bark need version 1.1 or later. Older versions leave them out and show the rest.

## Rights

Only use pictures and models that you made or may pass on, and leave out the logos of real clubs. See [Credits and rights](sharing.md#credits-and-rights).
