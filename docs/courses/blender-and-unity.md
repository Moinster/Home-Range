# Design in Blender or Unity

Home Range writes the whole course to one file, `course.glb`. You change it in Blender or Unity, save it under another name, and import it. The game then builds the course again from your file.

This works for courses you added or made yourself. If you don't have one yet, make [your first course](README.md#your-first-course).

## The steps in Blender

1. On the **Courses** page, press **Design** next to your course, then **Export the course**. The file goes to `Documents\Home Range\<course>\`. **Show the folder** opens it.
2. In Blender, start with an empty scene. Delete the cube, the light and the camera.
3. Choose **File > Import > glTF 2.0** and open `course.glb`.
4. Make your changes.
5. Choose **File > Export > glTF 2.0**. Set the format to **glTF Binary (.glb)**, leave compression off, and export everything, not only what is selected.
6. Save it in the same folder under another name, such as `my-changes.glb`.
7. Back in Home Range, press **Look again**, then **Import** next to your file.

The page then lists what changed. Check that list: a shape you didn't mean to change shows up there.

Export again before you start the next round of changes, so that you always work on the newest version.

## Directions and sizes

- 1 unit is 1 metre.
- In Blender, X is east, Y is north and Z is up. The middle of the land is at 0, 0.
- Other parts of these guides write places as `[x, z]`, metres east and north. In Blender those are X and Y.

## What the names mean

Everything that starts with `HR` is the course. Anything else is a model of your own.

| Name | What it is |
|---|---|
| `HR ground` | The land. Sculpt it, but don't move, turn or resize it. |
| `HR bunker 12`, `HR green 3` and so on | A flat shape. Only its outline seen from above counts, not its height. |
| `HR hole 3 pin` | The pin. A hole needs one. |
| `HR hole 3 tee Back` | Where players of that set tee off |
| `HR hole 3 corner 1` | Where the hole bends. A straight hole needs none. |
| `HR tree conifer 1` | One tree. Move, turn or scale it. |
| `HR building ...` | A building from the map, shown as a block. Delete it to remove the building. |
| `HR own oak` | A tree or object of your own, as many copies as you like. See [Give a course its own look](own-look.md#place-trees-and-objects-in-blender). |
| `HR flagstick`, `HR marker` | Your own flagstick and tee markers |
| `HR trees` | The trees that the game placed. Only to look at. |
| `HR export ...` | Links your file to the export. Don't delete it. |

Shapes can be: `fairway`, `green`, `bunker`, `tee`, `water`, `stream`, `path`, `lawn`, `rough`, `native` (tall grass), `woodland` (fills itself with trees), `rock` and `beach`. A course from scratch can also have `sea`.

Single trees can be: `broadleaf_a`, `broadleaf_b`, `conifer`, `shrub` and `cypress`.

The words after the kind are up to you, so `HR bunker left of 7` is fine.

## Common changes

**Move or reshape a bunker, green or fairway.** Move the object, or edit its points. Its height doesn't matter.

**Add a shape.** Copy one of the same kind, or draw a flat mesh and name it, such as `HR bunker new`. New bunkers are dug half a metre deep by themselves.

**Shape the ground.** Select `HR ground` and use Sculpt Mode, or move points with proportional editing. Each point can go up or down by less than 150 metres. Keep points above their old places: the ground can't have caves or overhangs.

**Add a pond.** Lower the ground first, then draw an `HR water` shape inside the hollow. The water takes the level of its lowest bank.

**Add a hole.** Add two empties, `HR hole 4 pin` and `HR hole 4 tee Back`, at least 30 metres apart. The game adds a plain green and tee until you draw your own. Add an empty called `HR hole 4 corner 1` where the hole bends. Holes can be numbered 1 to 36. Afterwards, set the par and handicap with **Change** on the Courses page.

**Remove a hole.** Delete its pin, tees and corners, and the shapes that belong to it.

**Copy a pin or tee.** Rename the copy right away. Blender ends the name of a copy in `.001`, and the import refuses such a pin, tee or corner.

## Your own models

Add a clubhouse, a bridge, a wall or a rock. Give it any name that doesn't start with `HR`.

- Color, color picture, metal, roughness, glow and cut-out transparency come across. Use the Principled BSDF material. Lights, animation and other shaders don't.
- Set **Metallic** to 0 unless the thing is metal.
- Pictures have to be PNG or JPEG, inside the `.glb` file. Blender does that by itself.
- All faces are solid, and balls bounce off them. The sound comes from the name of the model or its material: use words such as `wood`, `stone`, `glass`, `metal`, `roof` or `leaves`.
- A ball that stops on or under a model is moved to open ground beside it. Don't make a tee, green or fairway out of a model.
- Surfaces that lie 2 to 10 cm above the ground flicker or hide the grass badly. Sink them into the ground or raise them more.

| Limit | Value |
|---|---|
| Size of the file | 800 MB |
| Triangles in your own models, all together | 2 million |
| Where they can stand | On the land, or up to 50 m past its edge |

**Take the models off** on the Design page removes all of them at once.

For trees, benches and other things that repeat, and for your own flags, grass and sand, see [Give a course its own look](own-look.md).

## The steps in Unity

You need Unity 2022.3 or newer. This is only an editor for your course. It is not needed to play or to build.

1. On the Design page, press **Export the course** and **Get the Unity kit**.
2. Copy the folder `com.homerange.kit` into the `Packages` folder of your Unity project.
3. In Unity, choose **Home Range > Open a course file** and open `course.glb`.
4. Change the course. **Home Range > Add a shape** makes a new bunker, green or pond. The **Reshape outline** tool in the Scene view's toolbar moves the points of a shape. **Turn the ground into a Terrain** lets you sculpt with Unity's Terrain tools.
5. Choose **Home Range > Save as a course file** and save next to `course.glb` under another name.
6. In Home Range, press **Look again**, then **Import**.

In Unity, X is east, Z is north and Y is up.

## What the game does by itself

You don't have to model these, and changes you make to them can be smoothed out:

- Tees are made level.
- The edges of bunkers, greens and paths are cleaned up, and greens get a fringe and a first cut of rough.
- Trees that the game placed are cleared from the line of tee shots. Trees you place yourself stay.
- A path that crosses water or a deep gap gets a wooden bridge.
- Very steep ground is shown as rock.

## If you change your mind

If an import fails, the course is put back as it was. After an import that worked, a course from a real map can go back to the map with **Undo all shaping**. A course from scratch can't, so keep a copy of its folder.
