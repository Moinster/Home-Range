# Credits and licenses

Home Range is under the [MIT license](LICENSE), except for what is listed here with other terms.

## Map data
- Coast to Coast: outlines are based on map data **© OpenStreetMap contributors**, available under the [Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/). The course data in `Assets/StreamingAssets/Courses/coast-to-coast` (`course.json` and `surface.png`) is therefore offered under the same license. See [openstreetmap.org/copyright](https://www.openstreetmap.org/copyright).
- Coast to Coast: ground heights are based on data from the **U.S. Geological Survey** (3D Elevation Program), which is in the public domain.
- Summit Falls, Woodward Oaks and Lantern Point are made up and use no map data.
- Granite Lake is made up. The shape of its far peaks is based on elevation data from the U.S. Geological Survey, by way of the [Terrain Tiles](https://registry.opendata.aws/terrain-tiles/) on AWS.
- **Add a course** in the game loads OpenStreetMap, USGS and USDA data when you ask it to. For a course in Scotland it loads lidar surveys, **© Crown copyright Scottish Government**, under the [Open Government Licence v3.0](https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/). The same terms apply to courses made that way.

## Art
- Sky, rough, woodland floor, leaves, grass tufts and firs are from [Poly Haven](https://polyhaven.com) (CC0, public domain).
- Granite Lake: the aspens were made for this project, with leaf and bark textures from [ambientCG](https://ambientcg.com) and [Poly Haven](https://polyhaven.com). The firs, young trees, plants and rocks are Poly Haven models, reshaped and made lighter for the game. All of these sources are CC0 (public domain). The [full list](Assets/StreamingAssets/Courses/granite-lake/look/CREDITS.txt) names each model and its authors.
- All other models and textures were made for this project, most of them with the scripts in `tools`.

## Sounds
- Most sounds in the released game were made with [ElevenLabs](https://elevenlabs.io) sound effects; a few were computed. ElevenLabs' terms allow them inside a game but not as separate files or a sound library. Please don't take them out of the game to share them.

## Code from others
- The Garmin R10 link and the Garmin Golf app receiver are based on [gsp-r10-adapter](https://github.com/mholow/gsp-r10-adapter) (MIT, © 2022 mholow) and [GarminR10-BLE-Connector](https://github.com/jasonlandreth/GarminR10-BLE-Connector) (Apache 2.0, © 2026 Jason Landreth). Their notices are in `Assets/StreamingAssets/R10/THIRD-PARTY-NOTICES.txt`; the Apache license is in `licenses/Apache-2.0.txt`.
- Unity's packages (Universal Render Pipeline, UI, Newtonsoft Json for Unity) are loaded by Unity and are under the Unity Companion License. Json.NET is © James Newton-King, MIT: `licenses/Newtonsoft-Json.txt`.

## Trademarks
Garmin, Approach, SkyTrak, GSPro and the names of golf courses are trademarks or names of their owners. This project is not connected to or endorsed by any of them.
