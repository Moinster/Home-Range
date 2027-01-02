# How it works

The "web app" in this text is an earlier version of Home Range that ran in a browser. It isn't part of this repository, and the game doesn't need it.

## Change it

Everything is rebuilt from files, so nothing has to be clicked together in the editor:

| Step | Command |
|---|---|
| Ground, leaf and sky textures | `python tools/make_textures.py` |
| Trees (Blender) | `blender --background --python tools/make_trees.py` |
| Only the cypress | `python tools/make_cypress.py`, then `blender --background --factory-startup --python tools/make_trees.py -- cypress` |
| Garden and wild plants | `blender --background --factory-startup --python tools/make_plants.py -- <names>` (no names: all; `barks` for the bark pictures; `preview <png> <names>` only draws them), then `tools\build.ps1` |
| Poly Haven art in place of the script-made kind | `python tools/get_polyhaven.py`, then `blender --background --factory-startup --python tools/make_cards.py`, then `python tools/use_polyhaven.py`, then the trees step again |
| The range's terrain, greens and trees | `python tools/make_range_course.py` |
| Materials, scene and .exe | `tools\build.ps1` |
| Pictures and speed check | `bash tools/check.sh` |
| Every screen | `"Build/Home Range.exe" -capture <folder> -features 1 -export <folder> -data <scratch folder> -shotport <port> -golfport <port>` (the game's own link), or with `-source 127.0.0.1:<port>` for a scratch copy of the web app (it edits and deletes, so it refuses port 3000), then look for `[feature]` in the log |
| A whole round, start screen, replay | `"Build/Home Range.exe" -capture <folder> -coursetest 1`, with `-data` or `-source` as above, then look for `[course]` in the log |
| Every sound | `"Build/Home Range.exe" -capture <folder> -course <folder> -sounds 1 -settings <scratch>/options.json`, then look for `[sound]` in the log; recordings land in the folder |
| A pretend R10 | `node tools/r10/fake_r10.mjs <web app folder> <port> [shots] [seconds between]`, then add `-fakeR10 <port>` to a run. `-keep <folder>` and `-webport <port>` keep an ordinary run away from the real files and port 3000 |
| Playing with others | `tools/matchtest.sh local`, `online`, `restart`, `noshare` or `together`: one or three copies of the built game play a round on this PC, only with each other. `UI=2` in front tests large text |
| Menu check | `"Build/Home Range.exe" -capture <folder> -menu 1 -settings <scratch file>`, then look for `[menu]` in the log |

`make_textures.py` overwrites the Poly Haven versions, so run the Poly Haven row again after it.
The sky, rough, woodland floor, leaves, grass tufts and firs come from Poly Haven (CC0). The mown grass, sand and tree shapes are script-made.

## How it fits together

- `Assets/Scripts/Shots`: `IShotSource` is the only contact with launch monitors. `OwnSource` is the game's own link and lives as long as the game: `Listeners.cs` has the two network receivers (GSPro Open Connect on port 921, E6 Connect on 2483), `Helpers.cs` the R10 helper and starting the LM connector, `ShotMaker.cs` turns messages into shots and joins two readings the way the web app does, `ShotFiles.cs` keeps the files. `HomeRangeSource` listens to the web app when that runs.
- The saved files call every LM connector shot "SkyTrak", so older shots and the web app still match. `Named.Device` turns that into "LM connector" on screen.
- `tools/r10`: the Bluetooth helper for the R10, a small .NET Framework program that talks to the game in lines of JSON. `build.ps1` there makes `StreamingAssets/R10/HomeRangeR10.exe`; `tools/build.ps1` runs it.
- `IRangeStore` (same folder) is everything saved: shots, sessions, settings. `Stats.cs` and `Tips.cs` match the web app's numbers and wording exactly.
- `Assets/Scripts/App`: `Practice` is the practice modes without any drawing, `Hud` the range screen, and each page has its own file.
- `App/Match.cs` is who plays, whose turn it is and on which hole; it outlives the course, and `RangeMatch.cs` moves the game from one golfer to the next. `App/Online.cs` is a game between PCs: each PC works out its own players' shots and sends the finished flight, the host passes it on and decides the turn. `Assets/Scripts/Net` has the parts without any game in them: `Wire.cs` the messages and connections, `CoursePack.cs` a course sent from one PC to another, `Router.cs` UPnP. Change `Wire.Version` when the messages change, so that old and new copies say so instead of misunderstanding each other.
- `Assets/Scripts/Flight`: ball flight, identical to the web app's.
- `Assets/Scripts/Course`: a course is a folder with `course.json`, `height.r16` (the RAW heightmap LiDAR tools export for Unity) and `surface.png`. The range is the first one. `-course <folder>` loads another. Folders with `"kind": "course"` and holes show up on the start screen by themselves.
- Every `Shot` has a `PlayerId`: `local` for shots at this PC, the golfer's id for shots that came in online.

## The ball and the bag

- `Assets/Editor/BallMaker.cs` makes the ball: 336 dimples cut into the mesh, one fine and one lighter version. `tools/make_ball.py` draws the print (`Assets/Art/Ball/ball_print.png`). `App/BallView.cs` picks the version by the ball's size on screen, and turns the ball with its backspin (slowed down so the eye can follow) or its roll. Looks only: the flight doesn't use it.
- `Shots/Clubs.cs` has the kinds of clubs (`Club`, with codes such as `DR`) and the player's own (`OwnClub`, `MyBag`). A shot keeps its kind in `club`, as the web app writes it, and the club itself in `clubId`. A shot without `clubId` belongs to the club whose id is the code.
- `settings.json` in the data folder holds the player's clubs in `clubs`, the kinds of generic club in `generic`, `onlyMine` to hide those, and still keeps `bag` as codes for the web app. The wedge matrix's clubs are in `matrixClubs`.
- The page is `App/BagPage.cs`. The "Every screen" check above covers it, and an ordinary `-capture` run takes the ball and bag pictures.

## Designing courses in Blender or Unity

Courses you added yourself have a **Design** button on the Courses page. AI agents have `export_course`, `import_models`, `remove_models` and `new_course`. **Add a course, Build your own** starts one from plain holes on flat land.

- Export writes `Documents/Home Range/<course>/course.glb` and `How to change this course.txt`. Every name in the file starts with `HR `: the ground, flat outlines (bunker, green, fairway, tee, path, water and so on), pins, tees and corners of each hole, buildings as blocks, and trees. In Blender x is east, y north, z up, 1 unit = 1 metre.
- Change, copy or delete the outlines, sculpt `HR ground`, move pins and tees, add models. Export everything as glTF Binary (.glb, no compression) into the same folder, then Import. The course is built again at once. If that fails, everything goes back to how it was.
- **Undo all shaping** takes a course from the map back to the map. Courses from scratch have no map to go back to.
- The course folder keeps `layout.json` (outlines, holes, single trees), `relief.gz` (how far the designer moved the ground), `models.glb` and `models.json`. `exports/` holds what was sent out, so that only real changes come back.
- Rock near the sea gets its rough stone on top of the sculpted ground, so heights there can be off by a few decimetres.
- The `look` folder of a course (`Own.cs`) holds a designer's own flag, tee markers, ground pictures, trees and objects; `docs/courses/own-look.md` explains it and `docs/courses/example/make_look.py` makes one. Check it with `-course <folder> -looks own`. Plants in it get up to four levels that fade, wind from the `_WIND` attribute or worked out by `Own.Gives`, and relief on wood; the log has one `[own]` line for each model.
- The shared library (`Library.cs`) lies beside the courses folder: `library/<group>/<piece>/piece.json` with full and light models. A course gets copies in its `look` folder, and `look/library.json` there remembers piece, version and hash. `docs/courses/library.md` explains it. `-looks library` tests it: it writes, so use a scratch folder with `-settings <scratch>/options.json`, and `courses` and `library` beside it.
- Colour, colour picture, metal, roughness, glow and cut-out transparency of models come across. Balls bounce off every face; a ball that stops on or under a model is put on open ground beside it.
- **Unity kit**: `Assets/StreamingAssets/UnityKit/com.homerange.kit`, copied out by "Get the Unity kit". The build copies `Glb.cs` into it, so both sides read files with the same code.
- Code: `Making/Exchange.cs` (out and in), `Making/Layout.cs` (what a designer changed), `Making/Contour.cs` (outlines to meshes and back), `Course/Glb.cs`, `Course/Models.cs`. `-exchange <folder>` replaces the Documents folder.

## Which model each tree gets
- A course only says broadleaf, conifer, shrub or cypress and where it stands. `Course/Forest.cs` picks the model when a course opens, so every course gets the variety without a rebuild: 4 maples, 3 oaks, 3 birches, 4 pines, 3 spruces, 3 firs, 4 cypresses, 3 bushes. What grows nearby decides the mix (cypresses: coast; azaleas or palms: south; mostly conifers: mountain; otherwise Midwest). Neighbors never get the same shape if it can be helped, and each tree has a slightly different green (`_Vary` in `Foliage.shader`).
- Plants from `plants.json` vary the same way: palm (4 and 2 fan palms), willow, live oak, eucalyptus, dogwood, saguaro. A model named `<kind>_<number>` joins its family by itself after `tools\build.ps1`; its leaf picture is `<kind>_leaves.png`.
- No model is drawn larger than the tree it stands for; by the line of a tee shot the limit is stricter. `-looks trees` checks that, the neighbors, tee shots and 400 shots at trees.
- `make_plants.py` makes them; the cypresses come from `make_trees.py`, the extra firs from `make_cards.py -- firs`, and their far pictures need the bleed step in `use_polyhaven.py`.
- Trees have four levels: all leaves with full wood, the same leaves flat with lighter wood, the small model, and a picture that turns to the viewer (palms leave out the second). `ProjectBuilder.Steps` holds the switches and `Group` makes each level fade into the next, dot by dot (`LOD_FADE_CROSSFADE` in every pass of `Foliage` and `Bark`).
- Wind: `Shaders/Wind.hlsl` moves wood (`Bark.shader`) and leaves (`Foliage.shader`) with one function. The second UV of a tree, written by `tools/treebend.py`, says how far each place gives (x = 1 + give, y = flutter). A model without it moves by height; for a designer's own trees `Own.cs` works it out or reads `_WIND` from the file.
- After a change to shapes only, `-- models <names>` behind `make_plants.py`, `make_trees.py` or `make_cards.py` makes the models again and leaves every picture alone; `make_plants.py -- relief` makes the relief of the barks. `ProjectBuilder.Kept` pins the measures of the first firs and cypresses, because the size of planted trees and ball hits follow from them.
- `-executeMethod TreeReport.Run -out <file.csv>` in Unity counts the triangles of every level; `python tools/spots.py <course folder>` picks camera spots near trees.

## Garden and wild plants
- 23 kinds in `Assets/Art/Plants` (azaleas, hydrangea, hibiscus, palm, willow and so on): modeled leaves and flowers are photographed into leaf pictures, which sit on modeled stems. Three levels of detail each (trees four, see below), drawn through the terrain like the trees.
- A course places them in `plants.json` beside `models.glb`: `{"groups":[{"piece":"azalea 23","kind":"azalea_pink","at":[[x, z, size, turn, how tall, height], ...]}]}`. The height is only for plants in planters. The piece with that name in `models.glb` is then not shown, and its plants go when the piece is taken out. Older versions of the game don't read the file and show the pieces.
- A group without a `piece` always stands, also on a course without models.
- `eighteen_1` and `eighteen_2` are the two cypresses in the fairway of the 18th on Coast to Coast, modeled by `make_plants.py`. The game shows no other tree within 13 m of them.
- `Course/Plants.cs` reads them and holds the shape of each kind for the ball. `-looks plants` shoots at every kind, `-looks spots -spots "name,x,z,back,turn,up,aim;..."` takes pictures with the speed.

## Roads, neighbourhoods and bridges
- Roads, sidewalks, driveways, parking lots, pools, courts and the use of the land come from OpenStreetMap (a third question to Overpass, kept as `source/roads.osm`). A course that was built before gets them the next time it is built. When the servers are busy, the course is built without them and asks again next time.
- `Making/Roads.cs` does it all: it lays the ground level under roads and paths, turns the land around houses into yards (woods stay where the map or the photo shows trees standing close), adds a driveway to houses that have none on the map, and stores `roads`, `lots` and `bridges` in course.json. `Course/Streets.cs` lays them on the ground as thin sheets and `Shaders/Road.shader` paints lanes, lines and curbs. Widths come from the number of lanes when the map has no width.
- Road bridges stand on the map (`bridge=yes`). Roads that lead up to them are banked. Roads never run over greens, tees, bunkers or water. Tunnels are left out.
- A cart path or footpath gets a wooden bridge by itself where it would dive at least 0.8 m into a gap, or through water, and climb out again within 70 m. That also counts for paths drawn by the AI agent or a designer. `Course/Bridges.cs` builds decks, rails and posts; balls land on them and roll, and a ball that stops on a bridge is moved to the ground at its end.
- `-looks roads` tests and photographs all of it.

## Tee boxes

When a course opens, `Course/Tees.cs` makes every tee box level, in steps where the ground falls more than about 70 cm along it, and runs the ground out to its old height within 9 m. Balls and markers that stood too close to the side of the box move in, up to a few metres. Tees get the same clean edges as bunkers and paths and are mown along the box. The files of the course are not changed, so sculpting a tee in Blender does not tilt it in the game. A shot from a tee gets no lie or slope. Test: `-looks tees`; `-looks roughtees` shows the ground as it was measured.


## Out of bounds, penalties and drops

- `Course/CourseEdge.cs` decides what is out of bounds: everything outside the course's outline from OpenStreetMap (`boundary` in course.json). `boundaryFrom` says where that came from: `map`, `holes` (a guess around the holes, when the map has no outline) or `own` (a course from scratch: the edge of its land). A ball is out only when all of it is out. On the coast, the sea, its rocks and beaches and a strip of 40 m up to them belong to the course. White stakes stand every 25 m, and the top view and the phone show the line.
- `App/Relief.cs` offers the choices of the Rules of Golf: out of bounds (18.2: hit again, one stroke; Model Local Rule E-5: drop on the fairway, two strokes), penalty areas (17: where it went in, back on the line, hit again, as it lies; water, rocks and beaches all count as red), unplayable balls (19, **Take a drop**, with the bunker's own choices) and a free drop beside a path or road (16.1). The ball always lies at the picked choice, so a swing can come at any time. A club-length is 46 inches. When nothing within two club-lengths can be played, such as on a cliff, the drop goes to the nearest place that can, no nearer the hole.
- **Menu > Penalties and drops**: out of bounds on or off, the two-stroke drop, stakes, what happens after a penalty (choose, always drop, always hit again), and whether penalty strokes count.
- Test: `-looks rules` tries about a thousand shots on every hole and holds each choice against the rules.

## Grasses, green speed and firmness

- **Menu > Greens and grass** has green speed (stimp 7 to 14), fairway firmness (soft, normal, firm, very firm) and the grass on the course that is open. Firmness changes how far balls run on tees, fairway and first cut. Rain takes one foot off the greens and softens the ground on top of the choice. The range has its own Ground setting.
- Six grasses (`Course/Grasses.cs`): bent, poa, bermuda, zoysia, fescue, desert. They change the look only. The player's pick comes first, then `grass` in course.json (an AI agent sets it with `set_scorecard`), then the state the course is in.
- `python tools/make_turf.py` draws the textures in `Assets/Art/Ground/turf_*`; run a full build afterwards. `-looks turf` checks and photographs all of them.
- From a high tee, `CameraRig.Lift` raises the view until the tee's edge no longer hides the pin (6 m at most). `-looks tour` logs it for every hole.
- When paths come back from Blender or Unity, their beds and bridges follow the new shapes (`Making/Spine.cs` finds the middle lines).

## Edges of the cuts

`Course/Edges.cs` turns the squares of the surface map into smooth outlines. Bunkers, paths and tees lie on top; under them the cuts of grass lie inside each other (green, fringe, fairway, first cut), so no gap can open between two of them. `GroundMap.At` (what the ball plays off) and `Ground.hlsl` (`KindAt`, what is drawn) read the same distances. Rough, tall grass and woods keep their natural, uneven edges; shores are smooth too (see Water). Tests: `-looks edges` and `-looks fringe`.

## Sounds

- The takes are in `Assets/Art/Sounds` as `<name>_<number>.wav`. Another take with the next number is used by itself after `tools\build.ps1` without `-SkipSetup`. `SOURCES.md` there says where each came from.
- **Never share the folder `Assets/Art/Sounds` or put it in a public repository.** ElevenLabs lets its sounds be used inside the game, not handed on as separate files. `.gitignore` leaves the folder out. Without it the game still builds and plays, only silent, and the Sound page says so. The built game may be shared with the sounds in it.
- `Assets/Scripts/App/Sounds.cs`: when a shot starts, `Read` goes along its finished path and puts every sound at its point on it, so replays sound the same way. `Strike` picks the club and what the lie adds, `Lands` the ground, `Hits` turns the material and name of a model piece into a sound. A model that sounds wrong needs its word in the `Stuff` list there; anything unknown sounds like a wall.
- `CourseShot.Hits` lists what a ball met. It is only for the sounds and changes nothing about the flight.
- `Assets/Scripts/App/Ambience.cs`: wind, trees, rain, sea, streams, waterfalls, birds, crickets and crowd, all read from the built course, so new courses need nothing. A piece named `Waterfall` or `Lake fountain` is heard, and a model with the material `fans` is a crowd.
- Runs with `-capture` stay silent; `-hear 1` lets them be heard.

## Water

- When a course opens, `Course/Shores.cs` turns the water squares into a smooth shoreline (`_GShore`), digs a bed below it, slopes the banks down to it and makes one flat sheet of water per pond (creeks keep their fall). It takes about a second. Course files are not changed. Greens, tees, bunkers, rock, paths and roads keep their height; other ground within a few metres of water may be lowered, so a model standing on a bank can end up a little above it.
- `Shaders/Ground.shader` draws the bed, damp ground along the water, and stone where a bank is too steep for grass.
- `Course/WaterMotion.cs` and `Shaders/Waves.compute` move the water: wave tiles worked out from the wind every frame (a JONSWAP wave spectrum turned into slopes by a Fourier transform; two tiles for ponds, two more for the sea) and a small patch of simulated water that carries rings from where a ball falls in. Nothing runs while no water is in view.
- `Shaders/Water.shader` draws it: the sky (a picture taken by `Weather.Mirror` when the weather changes), trees and banks mirrored from the screen, the bed showing through where it is shallow, sparks of sun, rain rings, foam on the sea. Things outside the picture can't be mirrored; the sky stands in for them. Low quality leaves out the mirrored trees and the bent view of the bed.
- `-looks shore` checks the beds, banks and rings and takes pictures of shores in calm, wind, low sun and rain.

## Coast and cliffs

- `Course/Coast.cs` works out, for courses with a sea, how far every spot lies from the shore, how gentle or rocky the shore is and how open the sea (`_GCoast`). `Shaders/Coast.hlsl` turns that into waves with one clock, so the breakers (`Water.shader`), the foam and wet sand (`Ground.shader`) and the spray on rocks (`SeaSpray.shader`) agree. Grass within reach of the waves on a gentle beach counts as beach.
- The setting "Waves and spray on the coast" (Auto, Off, Simple, Full; `-coast 0/1/2`) is shown on courses with a sea. Simple leaves out rolling water and spray. Auto is Simple on Low graphics and Full otherwise. Rolling water is only drawn near the camera.
- `Course/Cliffs.cs` works on every course with steep ground at least 3.5 m high. When a course opens it evens out the lip along the cliff, cuts ribs and gullies into the face (never within 2 m of anything built or mown), and makes the map `_GCliff`: how much a spot is rock, metres up to the lip and down to the foot, and how close the sea is. Course files are not changed. Rough within about 1 to 4 m of the lip becomes tall dry grass, also for the ball's lie.
- Gullies stay 1 m or more away from where a course's own models touch the ground (`Cliffs.Stands`); only the evening-out of the lip still applies there. Models hang from the height of the middle of the course as the file has it, also when that spot is carved or lies under water. `-loosemodels` carves under models too, to compare; the log says how much the ground under models changed.
- `Stone` and `RockAt` in `Shaders/Ground.hlsl` draw rock from a cube of noise, so no face shows streaks: upright ribs on walls, warm near the lip, grey toward the foot.
- `-looks coast` checks the shore map and takes pictures of beaches and rocks. `-oldcliffs` leaves the cliffs uncarved, to compare.

## Lies and slopes

- On a course, the ground under the ball changes the shot after the launch monitor has read it. The measured numbers are never changed: `CourseRound.Hit` gives the changed copy to the flight only. **Menu > Rough, sand and slopes**: off, mild (half) or realistic. The tee and the range change nothing.
- `Course/Lies.cs` holds all sizes: speed loss by ground and club loft, spin, launch, flyers (ball sitting up in dry light rough, 5 iron to gap wedge), buried balls in sand, rain, and slopes. How a ball sits depends only on where it lies, so it is known before the shot. The sizes are chosen to be plausible, not measured.
- `App/Impacts.cs` and `Shaders/Spray.shader` draw sand, turf, blades, water, leaves and divots.
- Test: `-looks lies` (on a coast course it also hits a ball into the sea).

## Edges of bunkers and paths

- The course map is made of squares of 25 cm (1 km courses) or 50 cm (2 km courses). `Course/Edges.cs` traces the outline of all sand and paths when a course opens, smooths it by at most .65 of a square each way, and stores the distance to it. The shaders draw a sharp line from that (`EdgeAt` in `Ground.hlsl`), and `GroundMap.At` uses the same line for the ball, so what you see is what you play. Course files don't change, so courses need no rebuild.
- `_GId` holds the ground without bunkers and paths near their edges (`Edges.Under`). Specks of a few squares are left out.
- Test: `-looks edges`.

## Ultra graphics

How it is made: `_Ultra` is 1 while it is on, and the extra parts of `Foliage`, `Grass`, `Ground` and `Water` stand behind it (`Shaders/Ultra.hlsl` has what they share). `UltraLight` draws the small shadows, only for the player's camera. `Lush` swaps the crowns and plants the woods. `AutoQuality.Showcase` turns it all on and off, and `ProjectBuilder` makes the fourth pipeline. `-capture <folder> -course <folder> -looks ultra` takes the same pictures on High and Ultra and times both; `-parts 1` also times Ultra with one part off at a time. `tools/build.ps1 -SameArt` builds without importing the art again.
### Mirrors, dew and glints
- **Mirror in the water** (Menu, Options): ponds and the sea mirror everything around them, even what is off the screen. Auto turns it on only with Ultra. The course is drawn a second time by an eye below the water (`WaterMirror`, `MirrorPicture`, `Mirror.shader`). A mirror is flat, so it lies at the height of the water that fills most of the view; other water keeps the reflections it finds on the screen, and with no water in sight nothing extra is drawn.
- Windows mirror the course. `WindowLight` takes one picture all around at each building (at most 16, buildings close together share one) when a course opens and when the weather or the hour changes. Low has only sky and grass in the glass. In a course's own models every material with a roughness of .2 or less mirrors this way.
- Greens are damp: a sheen of sky, a path of light toward a low sun, and drops that glitter. Most at sunrise and in rain, little in the afternoon (`_GDew`). Sand has grains that flash, and leaves have a wax shine (`_Gloss` on a leaf material).
- No orbs: one very bright pixel is spread by the glow of the camera (bloom) into a ball of light. `Glint` in `Ground.hlsl` caps a drop or grain, `Glints` fades them out before they are smaller than a pixel, and the grass reads its color with `centroid`, because a far blade is thinner than a pixel and its color ran wild past the tip. Keep that word when you add a value to `V` in `Grass.shader`.
`tools/shine.sh` takes pictures of all this. `-looks mirror -spots ...` times the mirror off and on in turns and checks the choice in the menu; `-mirror 0` or `1` sets it by hand.
