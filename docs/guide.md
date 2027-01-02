# Guide

Starting the game and connecting a launch monitor is in the [README](../README.md).

## Graphics

Keys: 1-5 camera (5 is **Ball**, close behind the ball), 6 free camera, F1-F4 quality (low, medium, high, ultra), F11 full screen, M sound on or off, right mouse drag to look around, wheel to zoom, wheel click to reset.
**Free camera** (the **Free** button, or 6) flies around the course or the range: the mouse looks around, W A S D or the arrows fly where you look, E or Space goes up, Q or Ctrl goes down, Shift is four times as fast, and the wheel sets the speed (4 to 224 mph). The panels are out of the way while you fly. Esc or 6 goes back to the view from before, 1-5 to another one, and a real swing brings you back by itself. Space plays no demo shot while you fly, and the game never opens in this view. You stay above the ground and the water, no higher than 300 m, and inside the course's own land. The code is in `CameraRig.Fly`; `-looks fly` tests it.
Quality is picked for the PC's graphics card and steps down if it can't stay above 40 fps.

## Ultra graphics

**Ultra** (Menu, Options, Graphics, or F4) is for a strong graphics card and for showing a course off. Auto never picks it. Nothing about the ball changes. It adds, on every course:

- Trees: crowns with about twice the leaves, leaves lit one by one with light coming through them, more trees kept in full detail farther out.
- Woods: ferns, low brush and leaf litter on the floor, and real shade under the trees. These plants are only for looks; the ball passes through them.
- Light: small shadows where grass, leaves and sand meet, a little sunlit haze at every hour, light thrown back by sunny turf, farther shadows.
- Grass: denser, curved blades. Water: longer and sharper reflections, light playing on the bed.

Cards with more than 10 GB also get shadows at twice the detail. When a card's memory is full (another program using it, say), Ultra slows to a crawl: close that program or go back to High.

## Tree and grass distance

**Tree detail distance** and **Grass distance** (Menu, Options) say how far out trees keep their modeled shape and how far out grass stands up: Near, Normal, Far or Farthest. Auto goes with the graphics level: Near on Low, Normal on Medium, Far on High. A choice made there is kept at every graphics level. While trees are on Auto and the game falls below 40 fps, it brings them one step nearer before it lowers the graphics level.

- Trees: `AutoQuality.TreeBias` divided by the level's LOD bias goes to `Terrain.treeLODBiasMultiplier`. Each step is about twice as far (a 15 m tree becomes a picture at about 95, 235, 470 and 940 m).
- Past that a tree is one picture that turns toward the viewer (`Face` in `Foliage.shader`, on materials with `_Far` 1), so it is never seen from its thin side.
- Grass: blades reach 16, 38, 62 or 130 m (`GrassField.Reach`), and the tall tufts 35, 70, 110 or 220 m.
- `-trees 0..3` and `-grass 0..3` set them from the command line. `-looks reach` measures what each choice costs on a course.

## My bag

- **My bag** starts empty, and you play with generic clubs. A club you add takes the place of the generic one of its kind; the others stay on the bar until you pick **Only my clubs**.
- It lists every club you own with its average distance, side and number of shots. **Add a club** takes the kind, and if you like the brand, model and loft. Two clubs of the same kind are fine: each has its own button on the bottom bar and its own numbers.
- Click a club to change it, hit with it, or **take it out of the bag**. A club that is out keeps its shots and numbers and can go back in at any time.
- When you add the first club of a kind you hit before, the page asks whether those shots were hit with it. If not, they stay under "Earlier shots with a generic club". **Move all to** on a club's card moves its shots to another club of yours; Sessions does it for one shot.

## Courses, replay and swing

- The app opens on a start screen: driving range or courses. **Courses** lists them all, says which come with the app and which you added, and is where you play, add, change and delete them. Your own courses are deleted from the disk after a question; the built-in ones are only taken off the list and can be brought back. **Menu > Main menu** leads back.
- On a course, pick tees and a starting hole. The ball is played from where it lies, over the real ground. Trees stop shots, and out of bounds costs a stroke. On the green you putt, or have putts counted for you. Turn your aim with the arrow keys, take a shot back with **U**, next hole with **N**.
- **Replay** (or **R**) shows the last shot again.
- The **Swing** tab draws club path, face and the strike point. Some launch monitors send a strike point; the R10 doesn't. The one checked so far is the SkyTrak. Its units and toe/heel direction are not documented, so the tab has a button to switch sides.

## Playing with others

**At one PC.** On the page with the tees, **Add a player** as often as you like. Each player has a name, tees and a hand. The game says whose turn it is: everyone tees off, the best score of the last hole first, and then whoever is farthest from the hole plays. A few seconds after a ball stops, the next player is up; if the next player swings sooner, that swing is theirs. Click a name in the list on the left to give someone the turn. Everyone uses the launch monitor and the bag of this PC. Only the first player's shots count in the statistics; the others are saved with their names.

**Online.** One player hosts and the others connect straight to that PC. There is no server in between, no account, and no fixed limit on players; what the host's PC and upload speed can carry is the limit.

- Host: choose a course, set **Online** to **Host a game**, then tee off. Or open **Menu, Players and online** in the middle of a round. You can set a password, a port (TCP 9210 unless you change it), and **Take turns** or **Everyone at once**, where each PC goes at its own pace and you see the others' balls fly. Whoever hosts sets the rules, the weather and the pins, and can take someone out of the game. Several players can share each PC.
- Join: **Join a game** on the first page. Games on your home network show up by themselves. For others, type the address the host gives you.
- For players outside your home the port must be open in the host's router. Forward TCP 9210 to the PC, or switch on **Open the port in my router** and the game asks the router (UPnP), and closes it again when you stop. If the provider shares one address between homes, neither works; a VPN between the players does. The address, with a button to copy it, is under **Menu, Players and online**.
- If a player doesn't have the host's course, they can download it straight from the host. With **Players may download the course from you** set to **No**, they are told to get it elsewhere, put it in their courses folder and press **Look again**. It must be the very same version. Only the course's own data files can come over, never programs, and each file is checked.
- Lost connection: the game tries again for three minutes, and the others play on. After a restart, join again with the same name and your card is still there. When the host stops, everyone can finish their round alone.
- The connection isn't encrypted. The password itself is never sent, but don't use one that matters elsewhere.

## Putting

- The putter is picked for you on the green, and the choice is passed on to the launch monitor link. Arrows show the slopes, and the read gives a line and a pace. **Use the read** turns your aim to it.
- **Menu > Putting** has green speed (also under Greens and grass), given putts, the help on the green, and "Count for me".
- Launch monitors can miss very slow putts. Given putts and **Pick up** are there for that.

## Pins and cups

- The course setup page has **Pins**: Standard, Front, Back, or a set of your own. **Edit pins** opens each green from above, where you click or drag the flag. **Menu > Pin positions** does the same during a round.
- Moving a flag in a built-in set makes your own copy, "My pins". Every change is saved at once in `%USERPROFILE%\AppData\LocalLow\Home Range\Home Range\pins\<course>.json`, so a new version of the app keeps them.
- Cups are real holes: `CupMask.shader` marks the opening and `Cup.shader` draws the inside over the terrain (`Pins.cs`, `PinEditor.cs`, `CourseBuilder.Cup`).

## Sound

**Menu > Sound** has a volume for everything together and one each for club, ball, nature, crowd and chimes, with an off switch for all sound, nature, crowd and chimes. **M** turns all sound on or off. Club has its own volume because the real club already makes a sound.

## Weather, wind and time of day

- Pick them on the course setup page or in **Menu > Weather and time of day**: sunrise, morning, afternoon or sunset; sunny, cloudy, overcast, rain or mist; calm to strong wind, from a direction or any.
- Wind moves the ball on courses only. The range has none, so its numbers stay comparable, and the panel on the right always shows the shot without wind. The note after a shot says what the wind did.
- **Clouds** on a sunny day: none, a few (the standard: mostly blue sky), some or many. Cloudy, overcast, rain and mist have their own sky. In an online round the host's choice counts; a game from before 2027 joins fine but draws its own, fuller sky.
- **The sun** moves as you play: in real time, or **Faster**, four times that (the standard), or it **Stands still**. It keeps slowing down toward evening, so it never gets dark. Clouds drift with the wind, and their shadows slide over the course.
- **Morning mist and sun rays** (Menu > Options: Auto, On, Off) lies over water and in hollows at sunrise, thins out through the morning, and comes back a little at sunset. Wind and rain blow it away. A low sun shows between the trees. Auto leaves it out on Low graphics.
- In an online round everyone has the host's sky: the same sun, the same clouds in the same place.
- Rain makes the ground softer and greens one stimp foot slower. `Weather.cs` sets light, sky, fog and rain; `Air.cs` is the wind that the ball, flags, trees and grass share.
- How the sky is made: everything follows from `Match.SkyAge`, the seconds since the round's sky began, and never from the frames of one PC. `Weather.Day` has the light for eight hours of the day and mixes between them. `Clouds.cs` draws one map of clouds twice a second (`Clouds.shader`); the shadows (`Sun.hlsl`) and the thick clouds in the sky (`Sky.shader`) both come from it. A sky shader may have one pass only: Unity draws all of them over the picture. `Mist.cs` maps where mist gathers, and `AirLight.cs` with `Air.shader` draws it at half size. A sunny afternoon with a sun that stands still keeps the photographed sky.
- Check it: `tools/sky.sh name exe course quality "time:minutes:weather:wind,..."` takes pictures; add `-cost 1` for what it costs. `tools/matchtest.sh online` also checks that all games have the same sky.

## Ground and grass

- The ground is one shader (`Ground.shader`) that reads the course's `surface.png` directly, so each cut ends where the ball physics says it does. `GroundMap.cs` holds the colour and blade size of every kind of grass.
- `GrassField.cs` and `Grass.shader` stand real blades around the camera, 62 m out on High, 38 on Medium, 16 on Low.
- "native" is tall grass, taken from the scrub areas in OpenStreetMap.
- "lawn" is mown but no fairway: a ball rolls a little farther than in the rough. Courses made on the Californian coast get Monterey cypresses near the sea, leaning south-east.
- Check looks and speed: `"Build/Home Range.exe" -course <folder> -capture <folder> -looks all` (or `ground`, `weather`, `speed`).

## Add a course

- **Add a course** on the start screen: type a name and town, choose the course, check its holes and scorecard, and build. No Unity editor and no other program is needed. It works for courses in the United States and Scotland whose holes are drawn on OpenStreetMap; the check page lists what the map is missing and what was filled in.
- Without typed yardages, tees use distances measured on the map. With them, each tee goes where its yardage fits best. **Change course** on the tees page opens the scorecard again; **Delete course** removes it.
- Courses are kept per player, next to the options file in `courses/`, not in the app folder. Each is a plain folder in the same format as the built-in ones, plus `draft.json` (what was typed) and `source/` (the downloads, so a change needs no new download).
- Water from the map is a hazard: one penalty stroke, and a drop on the last land the ball crossed.
- On the coast (OpenStreetMap coastline) the sea lies flat at the level in the height data and goes on to the horizon, waves break where it meets the land, steep ground beside it is rock and low bare ground is beach. Sea, rocks and beach all cost one penalty stroke and a drop.
- Buildings and piers come from OpenStreetMap too (a second question to Overpass, kept as `source/buildings.osm`). The map only knows outlines and sometimes heights, so walls, windows and roofs are made up. Those that stand on a green, a tee or a fairway are left out. Balls bounce off them. A course made before this gets its buildings the next time it is built. Code: `Making/Houses.cs`, `Course/Town.cs`, `Shaders/Building.shader`.
- A scorecard that is on the map (`dist:blue=444 yd`) is filled in. Hilly and coastal courses keep the real ground beyond their fence.
- The photo comes in pieces, three at a time. When the detailed photo server gives up, the survey's simpler base map photo is used.
- Scotland (`Making/Scotland.cs`): ground and surface heights (0.5 m) come from the Scottish Public Sector LiDAR files, newest survey first. They are huge files in the cloud; only the blocks under the course are read (about 170 MB for the Old Course). What stands on the ground, minus the ground, gives trees and gorse, so none are made up. There is no open aerial photo of Scotland, so `photo.jpg` is the drawn map. `tools/fake_scotland.py <port>` is a stand-in server with an invented links course. Pot bunkers keep their full depth there.
- A green that two holes share gets a pin for each of them. When the hole's line on the map starts at least 15 yards in front of the scorecard's back tee and another mapped tee fits clearly better, that one is used.
- A path bridge that the map says is made of stone, such as the Swilcan Bridge, is drawn as a stone arch (`kind` "stone" in course.json; older versions of the game draw it in wood).
- Data: search by Nominatim, map by Overpass (both OpenStreetMap), ground height by USGS 3DEP, photo by USGS NAIP. They are only asked when a button is pressed, one call at a time, and only get what was typed and the place on the map. `Making/Fetch.cs` holds the addresses.
- Code: `Assets/Scripts/Making` (`Sources.cs` reads the files, `CourseMaker.cs` makes the course off the main thread, `Raster.cs` is the picture maths) and `App/Studio.cs` (the pages).

## AI course builder

- **Menu > AI course builder > On** opens a local MCP server, so an AI agent on this PC can add courses and edit the ones you added. It is off until you turn it on, and the app has to stay open while the agent works.
- Connect Claude Code with one of the buttons there: the address, a `claude mcp add` command, or the text for a `.mcp.json` file in the folder Claude Code works in. Then ask, for example: "Add two fairway bunkers on hole 4 of my course and show me".
- The agent can find and add a course, read its holes, look from above (map or photo, with a grid), change the scorecard, draw bunkers, fairways, greens, tees, rough, water, lawns, paths, trees and buildings, move pins, shape the ground, take any edit back, build, and open the course on screen.
- It can't delete courses, and it can't change the ones that come with the app. Add the same course to get your own copy to edit.
- Edits are a list in `draft.json`, on top of the map, so a course can always be built again without them.
- Safety: it listens on 127.0.0.1 only (port 3031, `-agent <port>`), refuses anything sent by a web page, and needs the key in its address. Searching, adding and the first build use the same public map servers as **Add a course**.
- Code: `App/Agent.cs` (the server; MCP 2026-07-28 and the older versions with a handshake), `App/AgentTools.cs` (the tools), `Making/Edits.cs` (what an edit does).

## Phone companion

- **Menu > Phone companion > On**, then scan the code. The phone has to be on the same Wi-Fi, and Windows may ask to allow the app on private networks. It is off until you turn it on.
- The page shows the hole from above with distances, sets the aim and club, reads greens, and has the scorecard and last shot. It needs no internet.
- The app serves it on port 3030 (`-phone <port>`). Everything except the empty page needs the key in the link.
- The page is `Assets/StreamingAssets/Companion/index.html`. Its pictures, `photo.jpg` and `map.jpg`, are made by the course importer.
