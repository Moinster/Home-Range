# Build your own course

You can build a golf course for Home Range and play it like the ones that come with the game. You don't need Unity, and you don't need to write code. A finished course is a plain folder that you can give to other players.

![A small course made with the example script, seen from above](pictures/example-links-map.jpg)

## Choose a way to start

| You want to | Start here | You need |
|---|---|---|
| Play a real course in the United States or Scotland | [Add a real course](#add-a-real-course) | An internet connection |
| Design a course of your own | [Your first course](#your-first-course) | Blender (free) or Unity |
| Describe changes in words | [Build with an AI agent](ai-agent.md) | An AI agent that supports MCP, such as Claude Code |
| Generate a course from a script | [Course files and scripts](course-files.md) | Python or any other language |

You can mix them. A real course can be changed in Blender, and a course from a script can be changed by an agent.

## The guides

- [Design in Blender or Unity](blender-and-unity.md): move and draw shapes, sculpt the ground, add holes and models
- [Give a course its own look](own-look.md): your own flags, tee markers, grass, sand, trees and objects
- [Tree files](tree-files.md): levels of detail, wind and bark relief for trees you model yourself
- [Share pieces between courses](library.md): one library of trees, plants, buildings and objects for all your courses
- [Build with an AI agent](ai-agent.md): how to connect one, what it can do, and its limits
- [Course files and scripts](course-files.md): what is in a course folder, with a script that makes a small course
- [Design guide](design-guide.md): sizes and advice for holes that play well
- [Share a course](sharing.md): pack it, install it, and give credit

## Your first course

1. On the start screen, choose **Courses**, then **Add a course**.
2. Next to **Build your own from scratch**, press **Start**.
3. Type a name and a place. Choose 1, 3, 9 or 18 holes and 1 or 2 km of land. You can add and remove holes later, but you can't change the size of the land. Choose 2 km for 18 holes.
4. Press **Make the course**.

You now have flat land with plain holes. Each has Back, Middle and Front tees, a green and two bunkers, and the longer holes have a fairway. It is ready to play. To make it yours, press **Design** next to the course and follow [Design in Blender or Unity](blender-and-unity.md).

## Add a real course

1. On the start screen, choose **Courses**, then **Add a course**.
2. Type the course's name and town, press **Search**, then press **Choose** next to the right one.
3. Check the page that opens. It shows the holes it found and what the map is missing. Correct the pars and handicaps, and type the yardages from the real scorecard if you have them. Without them, distances are measured on the map.
4. If the club has more than one course, pick yours under **Which course here**.
5. Press **Build the course**. The first build downloads ground heights and photos and can take several minutes.
6. Press **Choose tees** and play.

What it needs:

- The course is in the United States or Scotland. Ground heights come from the US Geological Survey, or from the Scottish Government's laser surveys, which don't cover all of Scotland.
- Its holes are drawn on [OpenStreetMap](https://www.openstreetmap.org). If they are not, anyone can add them there, and you can try again once the map is updated.
- It is no more than about 3 km across.

Trees are found in the photo, so some will be missing or out of place. For Scotland there is no free photo: trees and gorse are found by laser instead, which is more exact, and the picture of the course is the drawn map. Buildings have the right outline, but their walls and roofs are made up. Bunkers and greens are only as exact as the map.

To change the course later, use **Change** for the scorecard and **Design** for everything else.

## Where your courses are

Press the Windows key and R, paste this, and press Enter:

```
%USERPROFILE%\AppData\LocalLow\Home Range\Home Range\courses
```

Each course has its own folder there. Courses from scratch start with `own-`, and real ones with `my-`. Make a copy of the folder before a big change.

## When something goes wrong

| What you see | What to do |
|---|---|
| The course is not on the Courses page | The folder needs a `course.json`, directly inside it. A folder inside a folder is not found. |
| There is no **Change** or **Design** button | The course came without its design files, so it can only be played. See [Share a course](sharing.md). |
| The search finds nothing | Use the full name and the town. |
| "The map servers were too busy" | The course works, but buildings and roads are missing. Build it again later. |
| Your `.glb` file is not in the list | Save it in the folder that **Show the folder** opens, under a name other than `course.glb`, and press **Look again**. |
| Changes made by an agent don't show | They wait until the course is built. Ask the agent to build it, or press **Change**, then **Build the course**. |
| Your own flag, grass or tree doesn't show | On the Design page, press **Check the look**. |
| An import fails | Read the message. The course is put back as it was. |
