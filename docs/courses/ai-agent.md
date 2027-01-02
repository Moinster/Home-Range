# Build with an AI agent

Home Range can let an AI agent on your PC add and change courses. You describe what you want, and the agent draws it, builds it and looks at the result. It works with agents that support MCP (Model Context Protocol) over HTTP, such as Claude Code.

## Connect it

1. In the game, open **Menu > AI course builder** and turn it **On**.
2. Copy one of the texts shown there: the address, the command for Claude Code, or the text for a `.mcp.json` file.
3. Add it to your agent. For Claude Code, paste the command into a terminal, then start Claude Code.
4. Keep the game open while the agent works.

The address holds a private key. Don't post it or put it in a shared repository.

## What to ask

Be concrete about the hole, the side and the distance.

> Make a new 3-hole course called Quarry Links on 1 km of land. Hole 2 should be a par 3 of about 150 yards over a pond.

> On hole 4, add two fairway bunkers on the right, 230 to 260 yards from the back tee. Build it and show me.

> Raise a 2 metre mound behind the green on hole 7 and plant six conifers on it.

> Export the course so I can work on it in Blender.

## What it can do

| Task | Tools |
|---|---|
| Find and add a real course | `find_course`, `add_course` |
| Start from scratch | `new_course` |
| Read a course | `list_courses`, `get_course`, `get_shapes`, `probe`, `look` |
| Change the scorecard or grass | `set_scorecard` |
| Draw | `draw_area`, `draw_line`, `move_pin`, `plant_trees`, `clear_trees`, `draw_building`, `clear_buildings` |
| Shape the ground | `shape_ground` |
| Use the shared [library](library.md) | `list_library`, `use_library`, `remove_library_piece`, `update_library_pieces`, `save_to_library` |
| Take a change back | `undo_edit` |
| Build and open | `build_course`, `build_status`, `open_course` |
| Work with Blender | `export_course`, `import_models`, `remove_models` |

Changes wait until the course is built. `look` shows the last build, so the agent has to build before it can see its work.

## Limits

| What | Limit |
|---|---|
| Changes on one course | 500 |
| Points in one change | 400 (6 to 15 are plenty, because corners are rounded) |
| Distance from the edge of the land | At least 10 m |
| Green | 60 to 4,000 m² |
| Tee | 12 to 3,000 m² |
| Path | 1 to 30 m wide |
| Pin | At least 2 m from the edge of the green |
| Raise or lower the ground | Up to 15 m in one change |
| Building | 2 to 60 m high |

- The agent can't add or remove holes with the drawing tools. Ask for the right number at the start, or [add one in Blender](blender-and-unity.md#common-changes).
- The tools don't make pictures or models, but they can use what is in the [library](library.md). An agent that can write files can fill the [look folder](own-look.md) of a course, which `export_course` names.
- It can't delete a course or change the ones that come with the game.
- A path drawn over water replaces the water under it. Ask the agent to draw the water again after the path.

## Is it safe?

The game only listens to programs on your own PC, and only to those that have the key. It is off until you turn it on. Finding and adding a real course uses the internet, just as **Add a course** does. What you type to your agent goes to the company that runs it.
