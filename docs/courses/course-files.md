# Course files and scripts

This page is for people who want to generate courses with a program, or want to know what is in a course folder. For anything else, [Blender](blender-and-unity.md) is easier.

## A script that makes a course

[example/make_course.py](example/make_course.py) writes a three-hole course with a hill, a pond, tall grass and a belt of trees. It needs Python 3 and nothing else.

![The second hole of the course that the script makes](pictures/example-links-green.jpg)

1. In the game, make a course from scratch named **Example Links**, with 3 holes and 1 km of land. See [Your first course](README.md#your-first-course). This makes the folder `own-example-links`.
2. Run the script with your courses folder. In PowerShell, from this folder:

   ```powershell
   python example\make_course.py "$env:USERPROFILE\AppData\LocalLow\Home Range\Home Range\courses"
   ```

   It replaces the design of `own-example-links`.
3. In the game, press **Change** next to the course, then **Build the course**.

If an AI agent is connected, skip step 1. Run the script and ask the agent to build `own-example-links`.

Step 1 is needed because the Courses page only lists courses that have been built once.

To make your own course, copy the script and change `NAME`, `FOLDER`, `HOLES`, `height` and the shapes in `main`. The folder has to be `own-` and the name in lower case, with a hyphen for each space.

## Places and directions

A place is `[x, z]`: metres east and metres north of the middle of the land. On 1,024 m of land, both go from -512 to 512. Keep your shapes at least 10 m inside that.

## The files you write

A course from scratch is made from three files. The game makes everything else from them.

### draft.json: the name and scorecard

```json
{
  "name": "Example Links",
  "place": "Your own design",
  "scratch": true,
  "size": 1024,
  "lat": 40, "lon": -95,
  "tees": ["Back", "Front"],
  "holes": [
    {"number": 1, "par": 4, "handicap": 2, "yards": {"Back": 399, "Front": 355}}
  ],
  "edits": [],
  "last": 0
}
```

- `size` is the width of the land in metres, 1024 or 2048. It has to match `layout.json`.
- `tees` has 1 to 5 names of up to 14 letters.
- `par` is 3 to 6, and yards are 40 to 800.
- `edits` and `last` belong to the AI agent. Start with an empty list and 0.
- An optional `grass` sets the look: `bent`, `poa`, `bermuda`, `zoysia`, `fescue` or `desert`. Without it, the game goes by the state in `place`.

### layout.json: the shapes and holes

```json
{
  "sets": ["Back", "Front"],
  "size": 1024,
  "areas": [
    {"kind": "bunker", "name": "bunker 1", "rings": [[[41, -116], [46, -109], [36, -109], [41, -116]]]}
  ],
  "holes": [
    {"number": 1, "pin": [20, -110], "corners": [[-110, -170]],
     "tees": {"Back": [-330, -200], "Front": [-290, -196]}}
  ],
  "trees": [[2, -40, -60, 1.0, 0]]
}
```

- `sets` and the hole numbers have to match `draft.json`.
- `kind` is one of `fairway`, `green`, `bunker`, `tee`, `water`, `stream`, `path`, `lawn`, `rough`, `native`, `woodland`, `rock`, `beach` or `sea`.
- The first of `rings` is the outline. Any others are holes in it. Each ring ends at the point where it started.
- Every hole needs a green around its pin and a tee shape under each tee.
- `corners` are the bends between tee and green, in order.
- A tree is `[kind, x, z, size, turn]`. Kinds: 0 `broadleaf_a`, 1 `broadleaf_b`, 2 `conifer`, 3 `shrub`, 4 `cypress`. A normal size is 0.8 to 1.2, and the turn is in degrees.

### relief.gz: the ground

A gzip file with 2049 × 2049 heights. Each is a signed 16-bit whole number, low byte first, in steps of 5 mm, so 200 means 1 metre. The range is about 160 m up or down. Rows go from south to north, and each row goes from west to east. Without this file, the land is flat.

Heights in the game are not counted from the same zero, so compare differences, not the numbers themselves.

## The files the game makes

Don't edit these. The next build replaces them.

| File | What it holds |
|---|---|
| `course.json` | Everything needed to play: holes, tees, trees, buildings, roads, the edge of the course |
| `height.r16` | The final ground, 2049 × 2049 heights |
| `surface.png` | The kind of ground at each spot |
| `map.jpg`, `photo.jpg` | The course from above |
| `shaped.gz`, `built.json`, `changed` | Notes about the last build |
| `models.glb`, `models.json` | Models that came from an import |
| `source\` | Downloads for a real course |
| `exports\`, `exported.json` | What was sent to Blender, so that an import can tell what changed |

## Your own flags, grass and trees

The optional `look` folder holds these. You write it, and a build leaves it alone. [Give a course its own look](own-look.md) explains the files, and [example/make_look.py](example/make_look.py) makes one, including pictures and `.glb` models.

## Garden and wild plants

An optional `plants.json` in the course folder adds flowers, shrubs and special trees:

```json
{"groups": [
  {"kind": "azalea_pink", "at": [[12.5, -80, 1.0, 0.4], [14, -81.5, 0.9, 2.1]]}
]}
```

Each plant is `[x, z, size, turn]`. Here the turn is in radians, not degrees. An optional fifth number makes the plant taller or lower for its width.

Kinds include `azalea_pink`, `azalea_white`, `azalea_red`, `hydrangea`, `bougainvillea`, `hibiscus`, `brittlebush`, `lupine`, `heather`, `fern`, `poppy`, `iceplant`, `cordgrass`, `prairie`, `sunflower`, `agave`, `barrel`, `saguaro`, `willow`, `liveoak`, `eucalyptus`, `dogwood` and `palm`.

If one entry has a mistake, that group can be missing without a message.
