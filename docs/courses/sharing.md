# Share a course

A course is a folder of data. It holds no programs, so sharing one means sharing that folder.

## Pack it

1. Build the course and play it once.
2. Open your [courses folder](README.md#where-your-courses-are) and make a copy of the course's folder somewhere else.
3. In the copy, delete `exports`, `exported.json`, and `before`, `next` and `trying` if they are there.
4. Decide if others may change it:
   - **Yes:** keep everything else.
   - **Only play it:** also delete `draft.json`, `layout.json`, `relief.gz`, `shaped.gz`, `built.json`, `changed` and `source`.
5. If there is a `look` folder, check that you may pass on every picture and model in it.
6. Add a text file with your name, a line about the course, and the [credits](#credits-and-rights).
7. Zip the folder itself, not only the files in it.

To play, a course needs at least `course.json`, `height.r16`, `surface.png`, `map.jpg` and `photo.jpg`. If it has them, include `models.glb`, `models.json`, `plants.json` and the `look` folder too.

Pin positions that you saved in the game are kept somewhere else and don't go along.

## Let players download it from you

When you host an online game, players who don't have your course can download it straight from your PC. Only what is needed to play goes along: `course.json`, `height.r16`, `surface.png`, the pictures, `models.glb`, `models.json`, `plants.json`, text files and the `look` folder. Your working files stay with you. To keep a course to yourself, set **Players may download the course from you** to **No** when you host. Players then need the very same version from somewhere else.

A downloaded course shows who it came from on the **Courses** page and can be deleted there.

## Install one

1. Unzip it.
2. Copy the course's folder into your [courses folder](README.md#where-your-courses-are), so that `course.json` is directly inside `courses\<course>\`.
3. Open the **Courses** page again. If the course isn't there, restart the game.

If you already have a folder with that name, rename one of them first, or yours is replaced. Only install courses from people you trust, as with any download.

## Credits and rights

This is practical advice, not legal advice.

**Courses from the map.** The game uses OpenStreetMap for outlines, and ground heights and photos from the US Geological Survey. Keep the credit that is in `course.json`, and add this to your text file:

> Map data © OpenStreetMap contributors, available under the Open Database License. Ground heights and photos: US Geological Survey.

For a course in Scotland, the second sentence is: Ground height: lidar surveys for Scotland, © Crown copyright Scottish Government, Open Government Licence v3.0.

The [OpenStreetMap copyright page](https://www.openstreetmap.org/copyright) explains what the license asks for when you share data made from the map.

**Names and logos.** The names and logos of real courses often belong to their owners. For a course you publish, use a name of your own and say "inspired by" in the description. Leave out logos.

**Models, pictures and textures.** Only use what you made or what its license lets you pass on, and name the source. Don't copy courses, models or textures out of other golf games.

**Aerial pictures.** Don't put screenshots of Google Maps, Google Earth or similar services into a course.

**Your own work.** Say what others may do with your course, for example with a [Creative Commons license](https://creativecommons.org/share-your-work/).
