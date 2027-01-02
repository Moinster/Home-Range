# Tree files for course makers

How to make trees and plants that ship with a course use everything the game can do. They go in the [look folder](own-look.md) of the course. Names and values are taken from the game's code (`Own.cs`, `Glb.cs`).

**Needs version 1.1 or later:** fading between levels, a fourth level, bark normal maps, `_WIND`, and sway as a number. The same file still opens in older versions: they ignore `_WIND` and normal maps, use only the first three levels, switch levels at once, and read any sway number above 0 as "yes".

## 1. Files and names

- One `.glb` (glTF 2.0 binary) per tree, in `<course>/look/`. No Draco or meshopt compression. Pictures inside the file, PNG or JPEG.
- 1 unit = 1 metre, y up in the file (Blender converts from z up). The foot of the trunk is at 0, 0, 0. Apply scale and rotation before exporting.
- List it in `look/look.json`. Each place is `[x, z, size, turn, up]`; the last three can be left out:

```json
{ "objects": { "fir_a": { "model": "fir_a.glb", "at": [[12.5, -80, 1, 90]] } },
  "trees": { "conifer": ["fir_a"] } }
```

- `trees` is optional: it swaps the game's own `broadleaf`, `conifer`, `shrub` or `cypress` trees for yours.

## 2. Levels of detail

Put `_LOD0`, `_LOD1`, `_LOD2`, `_LOD3` in the object names, for example `fir_a_LOD0`. LOD0 is the closest. Upper or lower case doesn't matter, and several objects can share a level. An object without `LOD` in its name counts as level 0.

A level is used until the tree's share of the screen height drops to the value below:

| Levels in the file | 1st ends at | 2nd ends at | 3rd ends at | Last one |
|---|---|---|---|---|
| 4 | 0.55 | 0.28 | 0.12 | stays until 0.004 |
| 3 | 0.34 | 0.12 | | stays until 0.004 |
| 2 | 0.13 | | | stays until 0.004 |
| 1 | 0.13, then a picture the game makes itself (only with leaves and above 2.5 m) | | | stays until 0.004 |

Plants of 2.5 m or lower disappear at 0.008 instead of 0.004. More than four levels: the first three and the last are used.

Calculated switch distances for four levels, with tree detail distance on Far (Auto on High), higher sun. Normal is half as far, Farthest twice as far, and in low sun the switches come nearer, down to 0.6 times:

| Tree height | LOD0 to 1 | LOD1 to 2 | LOD2 to 3 |
|---|---|---|---|
| 9 m | 79 m | 155 m | 362 m |
| 15 m | 132 m | 259 m | 604 m |
| 20 m | 176 m | 345 m | 805 m |

Suggested triangles (advice, not a limit in the code):

| | LOD0 | LOD1 | LOD2 | LOD3 |
|---|---|---|---|---|
| Tree that stands hundreds of times | up to 5,000 | 2,000 | 600 | 4 to 16 |
| A few special trees | up to 20,000 | 6,000 | 1,500 | 4 to 16 |
| Bush or flower | up to 1,500 | 500 | 100 | not needed |

- LOD3 is best as two or three crossed cards with a picture of the whole tree, lit evenly. They don't turn toward the player.
- Keep the outline, height and average color the same in all levels, or the fade will show.
- Trees and plants fade between levels. Objects without leaves, or with `"sway": false`, switch at once.

## 3. Materials

The **name** of a material decides what it is:

| What | Words in the name |
|---|---|
| Leaves (ball falls through, flutter, light through them) | leaf, leaves, needle, frond, foliage, petal, blossom, flower, twig, hedge, grass, moss, ivy. Also any picture with cut-out holes, unless its name has a hard word such as fence, net, wire, metal, wood, bark or stone |
| Wood (moves with the tree) | bark, trunk, branch, bough, stem, stalk, wood, log, cane, root |
| Stands still, even in a plant | fence, wire, net, mesh, metal, iron, steel, glass, sign, rail, grate, chain, stone, rock, pot, brick, concrete, clay, ceramic, plastic |

Don't put "twig" in the name of a wood material: it counts as leaves. Without any leaf material the model is an object, not a plant: no sway, no fade.

- **Used on plants:** base color, base color picture, and alpha cut-out (`MASK`, usually cutoff 0.5). Soft transparency is turned into cut-out.
- **Not used on plants:** roughness, metal, glow. The game sets the shine itself (less for names with needle, fir, pine, spruce, conifer or cypress).
- Use one bark and one or two leaf materials. The same picture in several files is kept in memory once, if the files hold exactly the same bytes.

**Bark normal map:** the normal texture of the wood material.

- OpenGL style (green is up), the glTF and Blender standard.
- It uses the same UVs as the color picture.
- The texture's `scale` (Strength in Blender's Normal Map node) is its strength, 0 to 3, 1 if not given.
- It works only on wood: not on leaves, cut-out materials or "stands still" materials. Tangents aren't needed.
- Suggested size: 512 or 1024 pixels. It has to repeat without a seam. Take light and shadow out of the color picture.

## 4. Wind and crown shading: the `_WIND` attribute

This is **not** a vertex color channel. Vertex colors and extra UV sets are ignored, so files that already use them for something else don't start to move oddly. It is a mesh attribute of its own, named exactly `_WIND`, with three numbers for each vertex (glTF `VEC3`, float):

| Number | Meaning | Values |
|---|---|---|
| x | How far this place goes with the wind | 0 at the foot of the trunk, about 0.5 at the top of a trunk, up to 1 at the loosest tips |
| y | Flutter, leaves only (wood is always 0) | 0 on the edge that hangs on the twig, up to 1 on the free edge. 0.35 everywhere is fine |
| z | Light in the crown | 1 outside and on top, about 0.5 deep inside. 1 for wood |

- Values are clamped to 0 to 1. `VEC2` works too (x and y only; the game then works out the light). With `VEC4` the fourth number is ignored.
- **Leaves must have the same x as the wood they hang on**, or they come off their twigs in strong wind. The same goes for all levels.
- Keep x at 0 at the foot. If it averages more than 0.15 there, the game reports "the foot of the trunk moves in the wind".
- Only for plants higher than 2.5 m. Lower ones bend with the grass, by height, and ignore `_WIND`.

Without `_WIND` the game uses this for every vertex, with y the height, d = max(0, distance from the trunk line - 0.3), and top the height of the tree, in metres:

```
x = (0.5 * tanh(0.094 * y * y / top) + 0.5 * tanh(0.27 * d)) * smoothstep(y / (0.25 * top))
flutter = 0.35 for leaves, 0 for wood
```

That is good enough for most upright trees. Add `_WIND` for leaning or many-stemmed trees, or long boughs close to the ground.

**In Blender** (tested in 5.3). Run this for each level, with all transforms applied. Here z is up:

```python
import math
def set_wind(ob, top):                       # top = height of the whole tree, in metres
    me = ob.data
    a = me.attributes.get("_WIND") or me.attributes.new("_WIND", "FLOAT_VECTOR", "POINT")
    leafy = set()
    for p in me.polygons:
        if "leaves" in me.materials[p.material_index].name:
            leafy.update(p.vertices)
    for v in me.vertices:
        x, y, z = v.co
        d = max(0, math.hypot(x, y) - .3)
        s = min(1, max(0, z / (.25 * top))); s = s * s * (3 - 2 * s)
        go = (.5 * math.tanh(.094 * z * z / top) + .5 * math.tanh(.27 * d)) * s
        a.data[v.index].vector = (min(1, go), .35 if v.index in leafy else 0, 1)
```

Export with **Attributes** ticked (Data, Mesh), or in a script:

```python
bpy.ops.export_scene.gltf(filepath="fir_a.glb", export_format="GLB", export_attributes=True)
```

The vector is written as it is: Blender doesn't swap its axes.

## 5. Leaf cards and normals

- A few hundred cards with a picture of a twig look better than single leaves. Trim the cards to the picture: empty see-through area costs speed.
- Cards are seen from both sides. Don't double them.
- Point the normals of all leaf corners away from the middle of the crown, not straight out of the card. That lights the crown as one round shape. Keep them when exporting (Normals ticked).
- Let the leaf color run on under the see-through parts of the picture, or pale edges show from afar.
- The game adds small color differences between trees of a kind. Don't make copies just for that.

## 6. Small plants (2.5 m and lower)

They bend in the gusts that run through the grass. How far depends on words in its name in `look.json` and in its material names:

- grass, fescue, reed, rush, sedge, wheat, marram, prairie: 0.8
- bush, shrub, hedge, gorse, heather, azalea, juniper, boxwood, laurel, rhodo, hydrangea, brush, or a material named bark, trunk, branch, bough or wood: 0.1. Call a flower's stalk "stem"
- anything else: 0.55 at 0.4 m high, down to 0.15 at 1.8 m

`"sway": 0.5` in `look.json` halves that, `"sway": false` stops it. For a tree without `_WIND` the number works in the same way; a tree with `_WIND` follows the file, and only `false` or 0 stops it.

## 7. Limits

- 2,000,000 triangles in one file.
- A warning appears when one kind has more than 30 million triangles in all places together (and stands more than 20 times).
- The library gives a course the light copy of a tree of more than 20,000 triangles, if the piece has one.

## 8. If something is missing

| Missing | What happens |
|---|---|
| Levels | The game makes a far picture itself (above 2.5 m, with leaves) |
| `_WIND` | The formula above |
| Bark normal map | Smooth bark, as before |
| Normals | Flat ones from the faces. Crowns then look like separate cards |
| Leaf material | The model is a still object |

Old files need no change. They already get fades and the stiff trunk.

## 9. Check the result

1. Design page, **Check the look**: it must report nothing wrong.
2. Open the course and look in the log for one line per model:
   `[own] fir_a: 4800 triangles up close, 4800/1900/600/8 by level, fades, wind from the file, bark relief`
   - "wind worked out" means `_WIND` was not found. Usually Attributes was not ticked.
   - "no fades, stands still" means no leaf material was found.
   - No "bark relief" means the normal map was not found, or the material isn't wood.
3. In strong wind: the foot stands still, and leaves stay on their twigs.
4. Walk toward a tree from 400 m: size and color must not change when it fades.

A complete example is `tree()` in [example/make_look.py](example/make_look.py).
