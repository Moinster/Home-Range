# Share pieces between courses

The library is one folder with trees, shrubs, flowers, grasses, rocks, buildings, vehicles, course items and sets of ground. Every course can take from it. A course gets its own copy of a piece, in its [look folder](own-look.md), so:

- you can still send the course to other players, and they don't need your library
- changing the library never changes a course by itself

Something that fits only one course doesn't belong here. Keep it in that course.

## Use a piece

On the **Courses** page, press **Design** next to your course, then **Add from the library**.

| Button | What it does |
|---|---|
| **Add** | Copies the piece into the course. A tree of more than 20,000 triangles comes as its lighter copy. |
| **Add light** | Copies the lighter model, for things that stand in many places |
| **Replace trees** | Puts this tree in the place of all the course's own trees of one kind |
| **Take out** | Takes the piece off the course again, with all its places |
| **Update** | Brings in newer versions. Places stay. A model you changed in this course is left alone. |

Tee markers, flagsticks and sets of ground are in use as soon as you add them. Other pieces need a place:

- **In Blender:** [export the course](blender-and-unity.md). Pieces that stand nowhere yet wait in a row south of the land. Copy them to where you want them and import the file. What is still beside the land is left out.
- **With an AI agent:** tell it what should stand where. It uses `list_library` and `use_library`. See [Build with an AI agent](ai-agent.md).
- **By hand:** fill in `at` for the piece in `look.json`.

If you change only the picture on a library model in Blender, give the object a new name. Otherwise the library's own model stays.

## Put a piece in the library

Ask your AI agent to save an object of a course to the library, or make the folder yourself. **Open the library folder** shows where it is. Each piece is a folder inside its group:

```
library/trees/tall-fir/piece.json
library/trees/tall-fir/v1-full.glb
library/trees/tall-fir/v1-light.glb
library/trees/tall-fir/picture.jpg
```

```json
{
  "title": "Tall fir",
  "regions": ["mountain"],
  "version": 1,
  "wide": 6.4, "deep": 6.1, "tall": 21,
  "triangles": 18000, "light_triangles": 6000,
  "from": "Where the model came from",
  "license": "What its license allows",
  "files": { "full": "v1-full.glb", "light": "v1-light.glb" },
  "picture": "picture.jpg"
}
```

- Models follow the same rules as [objects of your own](own-look.md): metres, standing on 0, 0, 0.
- `light`, `picture` and `regions` can be left out. So can `sway`, `soft` and `hold`, which mean the same as in `look.json`.
- `"use": "marker"` or `"use": "flagstick"` makes it a tee marker or a flagstick.
- For a new version, add the new files beside the old ones, name them under `files`, and raise `version`.
- Note the source and the license. They go along to every course that uses the piece, in `Library pieces.txt`.
