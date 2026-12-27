# Design guide

Advice and sizes for holes that look right and play well in Home Range. The sizes are starting points, not rules. Limits that the game enforces are marked **limit**.

## Plan before you draw

1. Decide on one idea for the course: open and windy, tight between trees, or built around water.
2. Sketch all holes on paper to scale. On 1 km of land, nine full holes are already tight. Use 2 km for eighteen.
3. End each hole near the start of the next, and turn the holes to different directions so the wind changes.
4. Mix the lengths. A usual eighteen is par 70 to 72, with four par 3s and three or four par 5s.
5. Leave at least 60 m between the middle lines of holes that run side by side.
6. Keep fairways and greens 60 m or more from the edge of the land. On a course from scratch, out of bounds starts 45 m inside it.

## Length and par

The [USGA's guide to par](https://www.usga.org/handicapping/roh/Content/rules/Appendix%20F%20Establishing%20Par.htm) suggests, for men, up to 260 yards for a par 3 and 240 to 490 for a par 4. Longer holes are par 5. Its lengths for women are shorter.

Put the forward tees far enough ahead to matter. On a par 4, 40 to 60 yards between sets is a good start. Your distances in Blender are in metres: 1 metre is 1.09 yards.

## Sizes that work

| Part | Usual size |
|---|---|
| Fairway | 25 to 45 m wide |
| Start of the fairway | 100 to 150 m from the back tee |
| Green | 400 to 600 m², about 20 to 30 m across (**limit** for the AI agent: 60 to 4,000 m²) |
| Tee | 8 m wide and 10 m long, pointing down the hole |
| Greenside bunker | 5 to 15 m long, 3 to 8 m from the green |
| Path | 2.4 m wide |
| Stream | 3 m wide |

## Give the player a choice

- Put hazards where a good drive lands. For many players that is 180 to 250 yards from the tee, so place fairway bunkers there for each set of tees.
- Make the safe side leave the harder next shot. A bunker on the left of the fairway works best when the green opens from the left.
- Leave a way around. Water or sand across the whole hole on every shot is tiring.
- Vary the greens: one open in front, one behind a bunker, one long and narrow.

## Ground

- Use long, gentle slopes. In a fairway, a rise of 1 m over 20 m already changes the shot.
- Keep greens gentle. Humps over about 0.3 m on a green are hard to putt, and 1 to 3 percent of slope is plenty.
- Raise a green 0.5 to 2 m above the ground around it to make it stand out, and let the sides run out smoothly.
- Leave the ground around a tee fairly level. The game levels the tee itself.
- Lower the ground before you add water.
- Very steep fairway is shown as rock. Cliffs higher than about 3.5 m get rougher rock when the course opens, so keep models at least 1 m away from the face.
- Look from the tee. The player should see the landing area, or at least know where to aim.

## Trees, tall grass and water

- Use `woodland` areas for the edges and for the space between holes, and single trees where one tree matters.
- Keep trees 15 m or more from the line of play. A tree that you place yourself is never cleared, even in front of a tee.
- `native` areas are tall grass. They look good on slopes and in corners that nobody plays from.
- A ball in water, rocks or beach costs a penalty stroke. Leave dry ground beside each one for the drop.
- [Trees of your own](own-look.md) follow the same advice. Their trunks stop a ball and their leaves catch it.
- More trees and larger models need a faster PC. Test on the slowest one you want to support.

## Test it

Play each hole from every set of tees, then check:

- [ ] Each hole is measured to the right length, and the par fits
- [ ] The pin is on the green, with room around it
- [ ] The view from each tee is open
- [ ] A ball hit 20 m off line can be found and played
- [ ] Slopes on the greens let a putt stop
- [ ] No ball gets stuck between models
- [ ] Every handicap number is used once
