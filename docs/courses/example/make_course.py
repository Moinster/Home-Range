"""Writes a small three-hole course for Home Range. Needs only Python 3, no other packages.

    python make_course.py "<your courses folder>"

The courses folder is normally
    %USERPROFILE%\\AppData\\LocalLow\\Home Range\\Home Range\\courses

It makes the folder own-example-links there with the three files a course starts from:
draft.json (name and scorecard), layout.json (shapes and holes) and relief.gz (the ground).
Home Range makes everything else when it builds the course. See docs/courses/course-files.md.

Places are [x, z]: metres east and north of the middle of the land."""
import array, gzip, json, math, os, sys

NAME, FOLDER = "Example Links", "own-example-links"
SIZE = 1024                     # width of the land in metres: 1024 or 2048
GRID = 2049                     # height points along each side, always 2049
SETS = ["Back", "Front"]        # sets of tees, longest first

# number: par, handicap, back tee, front tee, corners between tee and green, middle of the green
HOLES = {
    1: dict(par=4, handicap=2, back=(-330, -200), front=(-290, -196), corners=[(-110, -170)], green=(20, -110)),
    2: dict(par=3, handicap=3, back=(60, -60), front=(66, -36), corners=[], green=(100, 90)),
    3: dict(par=5, handicap=1, back=(80, 150), front=(40, 156), corners=[(-150, 190)], green=(-350, 120)),
}


def height(x, z):
    """The ground in metres. Gentle swells, a hill in the north-east and a hollow for the pond beside hole 2."""
    swell = 2.5 * math.sin(x / 95) * math.cos(z / 80)
    hill = 18 * math.exp(-((x - 360) ** 2 + (z - 330) ** 2) / 110 ** 2)
    hollow = -2.5 * math.exp(-((x - 145) ** 2 + (z - 20) ** 2) / 45 ** 2)
    return swell + hill + hollow


def oval(middle, across, along, turn=0.0, points=28):
    """An egg shape. across and along are half its width and length, turn is in radians."""
    ring = []
    for i in range(points):
        a = 2 * math.pi * i / points
        wave = 1 + .07 * math.sin(3 * a)
        x, z = math.cos(a) * across * wave, math.sin(a) * along * wave
        ring.append((middle[0] + x * math.cos(turn) - z * math.sin(turn), middle[1] + x * math.sin(turn) + z * math.cos(turn)))
    return ring


def strip(line, width):
    """A band along a line, such as a fairway."""
    left, right = [], []
    for i, (x, z) in enumerate(line):
        a, b = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
        dx, dz = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dz)
        left.append((x - dz / n * width / 2, z + dx / n * width / 2))
        right.append((x + dz / n * width / 2, z - dx / n * width / 2))
    return left + right[::-1]


def box(middle, towards):
    """A tee box, 8 metres wide and 10 long, that points down the hole."""
    dx, dz = towards[0] - middle[0], towards[1] - middle[1]
    n = math.hypot(dx, dz)
    u, v = (dx / n, dz / n), (-dz / n, dx / n)
    return [(middle[0] + u[0] * a + v[0] * b, middle[1] + u[1] * a + v[1] * b) for a, b in ((-5, -4), (5, -4), (5, 4), (-5, 4))]


def along(line, metres):
    """The spot this many metres along a line."""
    for a, b in zip(line, line[1:]):
        n = math.dist(a, b)
        if metres <= n:
            return (a[0] + (b[0] - a[0]) * metres / n, a[1] + (b[1] - a[1]) * metres / n)
        metres -= n
    return line[-1]


def flat(p):
    return [round(p[0], 2), round(p[1], 2)]


areas = []


def area(kind, name, *rings):
    """The first ring is the outline, any others are holes in it. Every ring ends where it starts."""
    areas.append(dict(kind=kind, name=f"{kind} {name}", rings=[[flat(p) for p in r] + [flat(r[0])] for r in rings]))


def main(courses):
    holes, card = [], []
    for n, h in HOLES.items():
        way = [h["back"], *h["corners"], h["green"]]
        long = sum(math.dist(a, b) for a, b in zip(way, way[1:]))
        area("green", n, oval(h["green"], 13, 15))
        area("tee", n, box(h["back"], way[1]))
        area("tee", f"{n}b", box(h["front"], way[1]))
        area("bunker", 2 * n - 1, oval((h["green"][0] + 21, h["green"][1] - 6), 5, 7))
        area("bunker", 2 * n, oval((h["green"][0] - 20, h["green"][1] + 9), 4, 6))
        if h["par"] > 3:
            start = 110
            steps = int((long - 20 - start) // 12)
            area("fairway", n, strip([along(way, start + i * 12) for i in range(steps + 1)], 34))
        holes.append(dict(number=n, pin=flat(h["green"]), corners=[flat(c) for c in h["corners"]],
                          tees=dict(Back=flat(h["back"]), Front=flat(h["front"]))))
        cut = math.dist(h["back"], way[1]) - math.dist(h["front"], way[1])
        card.append(dict(number=n, par=h["par"], handicap=h["handicap"],
                         yards=dict(Back=round(long / .9144), Front=round((long - cut) / .9144))))
    area("water", 1, oval((145, 20), 22, 34))
    area("native", 1, oval((-60, 40), 90, 45, .3))
    half = SIZE / 2
    square = lambda r: [(-r, -r), (r, -r), (r, r), (-r, r)]
    area("woodland", 1, square(half), square(half - 30))         # a belt of trees around the edge

    folder = os.path.join(courses, FOLDER)
    os.makedirs(folder, exist_ok=True)
    layout = dict(sets=SETS, size=SIZE, areas=areas, holes=holes, trees=[[2, -40, -60, 1.0, 0], [0, -70, -70, .9, 120]])
    draft = dict(name=NAME, place="Your own design", scratch=True, size=SIZE, lat=40, lon=-95, tees=SETS, holes=card, edits=[], last=0)
    with open(os.path.join(folder, "layout.json"), "w") as f:
        json.dump(layout, f)
    with open(os.path.join(folder, "draft.json"), "w") as f:
        json.dump(draft, f, indent=2)
    # Heights in steps of 5 mm, as signed 16-bit numbers. Rows run from south to north, each row from west to east
    step = SIZE / (GRID - 1)
    ground = array.array("h", (max(-32000, min(32000, round(height(i * step - half, k * step - half) / .005)))
                               for k in range(GRID) for i in range(GRID)))
    if sys.byteorder == "big":
        ground.byteswap()
    with gzip.open(os.path.join(folder, "relief.gz"), "wb", 4) as f:
        f.write(ground.tobytes())
    print("Wrote", folder)


if __name__ == "__main__":
    if len(sys.argv) != 2 or not os.path.isdir(sys.argv[1]):
        sys.exit(__doc__)
    main(sys.argv[1])
