# Home Range

A golf range and course simulator for Windows, made with Unity. Hit real shots with your launch monitor, practice on the range, or play a round alone, with friends in the same room, or over the internet.

![A flyover of hole 1 at Granite Lake](docs/pictures/granite-lake-flyover.webp)

*Hole 1 at Granite Lake on a misty morning. The full videos are on the [Releases page](../../releases).*

I started with a simple web page, to see if I could build my own range software. I could, and it grew into the full simulator you see here. It has been a fun passion project, especially building the courses, and everything I made is open and free for you to use, change and share. Now it's time to work on my swing.

**Launch monitors:** the Garmin R10 works natively, by Bluetooth, with no other program. Any other launch monitor works if it has a connector for GSPro; GSPro itself isn't needed. You can also [run two at once](#two-launch-monitors-at-once).

[What's new](#whats-new) · [How it started](#how-it-started) · [Courses](#courses) · [What it does](#what-it-does) · [Play with others](#play-with-others) · [Your phone](#your-phone-as-a-yardage-book) · [Quick start](#quick-start) · [What it runs on](#what-it-runs-on) · [Get more courses](#get-more-courses) · [Known issues](#known-issues) · [Ways to help](#ways-to-help) · [Build it yourself](#build-it-yourself) · [Licenses](#credits-and-licenses)

## What's new

**1.1.1, January 2027**

- **Granite Lake has new versions of its trees and plants**, with four levels of detail. The trees have their own wind, and the ones near play have relief on their bark. The course runs about twice as fast on my PC on Medium and High. The holes haven't changed.

**1.1, January 2027**

- **Trees** sway as a whole in the wind, with stiff trunks and loose tips, and have relief on their bark. They fade from one level of detail to the next instead of popping.
- **Grass and plants:** tall grass no longer ends in a visible line, and short grass thins out gradually. Bushes, flowers and ferns bend in the same gusts as the grass, and plants of one kind differ a little in color.
- **No more bright dots** on grass and sand in low sun.
- **Bluer skies:** sunny days have fewer clouds, and a new **Clouds** setting goes from none to many.
- **Trees that come with a course** get all of this too: up to four levels of detail, wind and bark relief. [Tree files](docs/courses/tree-files.md) explains how to make them.
- **Courses in Scotland:** **Add a course** now works there too, with ground heights from laser surveys.
- **A library for course builders**, to use the same trees, buildings and objects in more than one course. It starts empty. [More about the library](docs/courses/library.md).

## How it started

My first version ran in a browser: a flat green range, cone-shaped trees, and the numbers from the launch monitor.

![The first range, in a browser](docs/pictures/web-range.png)

| Two launch monitors compared on one shot | Analytics |
|---|---|
| ![Both launch monitors side by side](docs/pictures/web-both-devices.png) | ![Bag and gapping](docs/pictures/web-analytics.png) |

I carried the wedge matrix, driving game, target game, analytics and sessions over to Unity. Then I added real terrain, trees, water, weather, putting, full courses and rounds with friends.

## Courses

| Course | Holes | What it is |
|---|---|---|
| **Granite Lake** | 3, par 12 | A mountain lake in fall color, with a lodge and granite cliffs. The showcase course |
| **Coast to Coast** | 18, par 72 | A fantasy course: holes modeled on famous ones around the United States, all on one island |
| **Summit Falls** | 9, par 27 | A made-up par 3 course in the mountains, with waterfalls and island greens. Every hole is under 150 yards |
| **Woodward Oaks** | 18, par 71 | A made-up Michigan parkland course in the style of Donald Ross |
| **Lantern Point** | 18, par 71 | A made-up course on the Pacific coast, from sand dunes through pine forest to the cliffs |

| Coast to Coast | Summit Falls |
|---|---|
| ![Coast to Coast](docs/pictures/coast-to-coast.jpg) | ![Summit Falls](docs/pictures/summit-falls.jpg) |
| **Woodward Oaks** | **Lantern Point** |
| ![Woodward Oaks](docs/pictures/woodward-oaks.jpg) | ![Lantern Point](docs/pictures/lantern-point.jpg) |

![A tee shot on hole 1 at Woodward Oaks](docs/pictures/woodward-oaks-tee-shot.webp)

*A demo drive off the first tee at Woodward Oaks.*

### Granite Lake

Granite Lake is a full custom build. I put the land, trees, rocks, lodge, dock, ground textures, tee markers and flag together for this one course, to see how far a course can go.

| The lodge at sunset | Hole 3 at sunset |
|---|---|
| ![The lodge](docs/pictures/granite-lake-lodge.jpg) | ![Hole 3](docs/pictures/granite-lake-3.jpg) |

It has so much detail that I can't play it on Ultra on my own PC. I made the pictures and videos of it on Ultra, one frame at a time. To play it, use F1 or F2 if your PC slows down; the [speed table](#what-it-runs-on) shows what to expect.

## What it does

- Driving range with a wedge matrix, a driving game, a target game, analytics and saved sessions
- Rounds with putting, wind, weather, lies and slopes, penalties and drops
- Rounds with others, at one PC or over the internet
- A sky that moves as you play: the sun crosses it, clouds drift and throw shadows, and mist lies over the water in the morning
- Water and windows that mirror the course, dew on the greens and glints in the sand
- Graphics from Low to Ultra, picked for your PC, with tree and grass distance you can set yourself
- A free camera to fly around the range or a course
- Your own bag, with numbers for every club
- A [phone page](#your-phone-as-a-yardage-book) to aim, pick clubs, read greens and keep the scorecard
- A course builder, also open to an AI agent of your choice on the same PC (off until you turn it on)

## Play with others

Playing together works both ways: at one PC, and between PCs over your home network or the internet.

| Taking turns at one PC | Joining a friend's game online |
|---|---|
| ![Players taking turns at one PC](docs/pictures/play-local.jpg) | ![Joining a game that a friend hosts](docs/pictures/play-online.jpg) |

- **At one PC:** choose a course and press **Add a player** for everyone who plays. The game says whose turn it is, and you all share the launch monitor.
- **Online:** one player sets **Online** to **Host a game** and tees off. The others press **Join a game**. PCs connect straight to each other, with no account and no server in between. Take turns, or play all at once and watch each other's shots.
- **Courses:** if a player doesn't have the host's course, they can download it from the host. The host can turn that off.
- **Over the internet**, TCP port 9210 has to be open in the host's router. The game can ask the router for it. The connection isn't encrypted, so don't use a game password that you use elsewhere.

Everyone in an online round needs the same version of the game. [More about playing with others](docs/guide.md#playing-with-others).

## Your phone as a yardage book

While you play, your phone can show the hole from above. There is no app to install: it's a web page that comes from the game.

| Drag to aim | Read the green | Scorecard | Last shot |
|---|---|---|---|
| ![Aiming a tee shot on the phone](docs/pictures/phone-aim.png) | ![Slopes and the putting read on the phone](docs/pictures/phone-green.png) | ![The scorecard on the phone](docs/pictures/phone-scorecard.png) | ![The numbers of the last shot on the phone](docs/pictures/phone-last-shot.png) |

- **Aim:** drag the circle or tap the map, and the aim in the game turns with it. You see how far it is to your aim and from there to the pin, and what the shot plays like with the wind and the slope.
- **Clubs:** each club shows how far you hit it, from your own shots once it has three. The one that fits the shot has a yellow frame. Tap a club to use it.
- **Greens:** arrows show which way the green falls, from pale for gentle to red for steep. The read gives a line and a pace, and **Use the read** turns your aim to it.
- **Map:** switch between the hole and the green, zoom in with two fingers, and on real courses switch between a drawn map and an aerial photo.
- **The rest:** replay a shot, take one back, take a drop or pick up without walking to the PC.

To use it, open **Menu > Phone companion**, turn it **On** and scan the code. The phone has to be on the same Wi-Fi as the PC. [More about the phone page](docs/guide.md#phone-companion).

## Quick start

1. **Download** `Home-Range-app.zip` from the [Releases page](../../releases).
2. **Unzip it** into a folder of your own, not inside the zip window. Then run `Home Range.exe`.
3. **Windows may say it protected your PC from an unknown app.** That is because the program isn't signed. If you got it from the Releases page here, press **More info**, then **Run anyway**.
4. **Connect your launch monitor:**
   - **Garmin R10:** turn it on. If it is paired with the PC, Home Range connects by itself. If not, pair it in Windows once, or press **Connect R10** in **Golf settings**. Close the Garmin Golf app on your phone first.
   - **Any other:** close GSPro, then start the program that connects your launch monitor to GSPro, with GSPro chosen as the simulator. The game calls this the **LM connector**, remembers it, and starts it by itself from then on.
5. **Pick the driving range or a course and hit a shot.** No launch monitor at hand? Press Space for a demo shot.

Your options, pins and added courses are kept in `%USERPROFILE%\AppData\LocalLow\Home Range\Home Range`, so a new version of the game keeps them.

### Two launch monitors at once

Connect the R10 by Bluetooth and a second launch monitor through its GSPro connector. Home Range joins both readings of a swing into one shot and shows them side by side. By default the ball numbers come from the connector and the club numbers from the R10, and you can change that in **Golf settings**.

## What it runs on

You need Windows 10 or 11, 64 bit, and a graphics card that supports DirectX 11.

**Launch monitors I have used with real shots:** a Garmin R10 by Bluetooth, and a SkyTrak through [Rela](https://docs.rela.golf/). Others should work through their GSPro connector, but I haven't tried them. If you do, please tell me how it went.

**Speed.** Frames per second, slowest to fastest of four views on each course:

| Course | Low (F1) | Medium (F2) | High (F3) | Ultra (F4) |
|---|---|---|---|---|
| Granite Lake | 99 to 209 | 80 to 189 | 59 to 161 | 46 to 98 |
| Coast to Coast | 446 to 687 | 291 to 403 | 226 to 270 | 69 to 89 |
| Summit Falls | 465 to 807 | 243 to 374 | 146 to 277 | 64 to 134 |
| Woodward Oaks | 535 to 707 | 393 to 470 | 270 to 303 | 97 to 113 |
| Lantern Point | 396 to 873 | 292 to 492 | 167 to 398 | 51 to 201 |

I measured these with version 1.1 (Granite Lake with 1.1.1) on my desktop PC with an NVIDIA RTX 3070 at 1920x1080, with the camera standing still. I haven't measured other graphics cards.

Quality is picked for your PC and can be changed with F1 to F4. F4 is [Ultra](docs/guide.md#ultra-graphics), for a strong graphics card: fuller trees, plants on the floor of the woods, richer light and water. The game never picks it by itself.

## Get more courses

### Real courses in the United States and Scotland

1. On the start screen, choose **Courses**, then **Add a course**.
2. Type the course's name and town, press **Search**, and choose it.
3. Check the holes and the scorecard, and press **Build the course**.

The game gets the holes from [OpenStreetMap](https://www.openstreetmap.org) and the ground heights from public government data. In the United States it also gets a photo; for Scotland there is no free one, so you see a drawn map instead. The course's holes have to be drawn on OpenStreetMap. If they aren't, anyone can add them. [More about real courses](docs/courses/README.md#add-a-real-course).

### Bring your own AI agent and build the course of your dreams

Home Range has a local MCP server, so an AI agent that supports MCP, such as Claude Code, can build courses with you.

1. In the game, open **Menu > AI course builder** and turn it **On**.
2. Copy the command or address it shows into your agent.
3. Say what you want: *"Make a new 3-hole course called Quarry Links. Hole 2 should be a par 3 of about 150 yards over a pond."*

The agent draws the holes, shapes the ground, plants trees, builds the course and looks at the result. The server only listens on your own PC and is off until you turn it on. [More about agents](docs/courses/ai-agent.md).

### By hand

Every course you add or make can be opened in [Blender or Unity](docs/courses/blender-and-unity.md) and brought back, with [your own flags, tee markers, grass, trees and objects](docs/courses/own-look.md). If you model trees, read [Tree files](docs/courses/tree-files.md). The [course guides](docs/courses/README.md) cover all of it, also how to [share a course](docs/courses/sharing.md).

## Known issues

- **Real courses can look odd in places**, such as bumpy ground, missing trees or a bunker that is a little off. It depends on the public data for that course. You can fix it in Blender or Unity, or ask your AI agent to do it through the MCP server.
- **Text and pictures on custom flags can show up backwards.** I plan to fix this.

## Ways to help

- **Share a course.** [Pack it](docs/courses/sharing.md) and post a link to it in an [issue](../../issues), with a picture. For one that comes with the game, open a pull request.
- **Report a bug.** Open an [issue](../../issues) with what you did, what happened, your graphics card and your launch monitor. A screenshot helps.
- **Add a feature.** Fork the project, make the change and open a pull request. For something big, open an issue first so I can talk it over with you. [How it works](docs/technical.md) explains the code.
- **Try your launch monitor** and tell me if it works.

## Build it yourself

You need Unity 6000.4.3f1 with Windows build support, and the .NET SDK for the R10 helper. Then run:

```powershell
tools\build.ps1
```

If Unity isn't found, pass its place with `-Unity <path to Unity.exe>`.

**The sounds are the one thing that is not in this repository.** I made most of them with ElevenLabs, whose terms allow them inside the game but not as separate files. The game on the Releases page has sound; one you build yourself is silent.

[How it works](docs/technical.md) describes the code and the art scripts.

## Credits and licenses

Home Range is free to use, change and share under the [MIT license](LICENSE). That covers the code, the models and textures I made for it, and the made-up courses. A few things in it come from others and keep their own terms: the sounds in the released game, the map-based data of Coast to Coast, and some code and art. [CREDITS.md](CREDITS.md) lists them.

**Not affiliated.** Home Range is not made by, connected to or endorsed by Garmin, SkyTrak, GSPro, Rela, any other launch monitor maker, or any real golf course. Names belong to their owners and only say what works together, or which hole a design is modeled on.
