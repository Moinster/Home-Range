"""Gives a course a look of its own: a flag, tee markers, turf, sand, a tree and a bench. Needs only Python 3.

    python make_look.py "<the folder of your course>"

It fills the "look" folder of that course. Open the course again in Home Range to see it. Everything is drawn
by this script, so it also shows what a picture or model has to be like. See docs/courses/own-look.md."""
import json, math, os, random, struct, sys, zlib


def png(path, width, height, pixel):
    """Writes a picture. pixel(x, y) gives red, green, blue, alpha from 0 to 255, from the top left."""
    rows = b"".join(b"\0" + bytes(max(0, min(255, int(v))) for x in range(width) for v in pixel(x, y)) for y in range(height))
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows, 6)) + chunk(b"IEND", b"")
    if path:
        with open(path, "wb") as f:
            f.write(data)
    return data


def seamless(size, cells, seed):
    """Soft noise from 0 to 1 that repeats without a seam."""
    rng = random.Random(seed)
    grid = [[rng.random() for _ in range(cells)] for _ in range(cells)]
    smooth = lambda t: t * t * (3 - 2 * t)

    def at(x, y):
        u, v = x * cells / size, y * cells / size
        i, j = int(u), int(v)
        a, b = smooth(u - i), smooth(v - j)
        g = lambda p, q: grid[q % cells][p % cells]
        return (g(i, j) * (1 - a) + g(i + 1, j) * a) * (1 - b) + (g(i, j + 1) * (1 - a) + g(i + 1, j + 1) * a) * b
    return at


def ground(path, color, contrast, seed, size=256):
    """A picture for the ground: one color with fine and coarse grain."""
    fine, middle, coarse = seamless(size, 128, seed), seamless(size, 40, seed + 1), seamless(size, 9, seed + 2)

    def pixel(x, y):
        k = 1 + contrast * (.55 * fine(x, y) + .3 * middle(x, y) + .15 * coarse(x, y) - .5) * 2
        return (color[0] * k, color[1] * k, color[2] * k, 255)
    png(path, size, size, pixel)


class Model:
    """A small writer for .glb files. y is up, one unit is a metre, and 0, 0, 0 is the foot of the thing.
    Set level to 1, 2 or 3 before adding faces to fill the simpler models for farther away."""

    def __init__(self):
        self.parts, self.materials, self.images, self.level = {}, [], [], 0

    def material(self, name, color=(1, 1, 1), picture=None, cut=False, rough=.9, bumps=None):
        m = dict(name=name, doubleSided=True, pbrMetallicRoughness=dict(baseColorFactor=[*color, 1], metallicFactor=0, roughnessFactor=rough))
        if picture:
            self.images.append(picture)
            m["pbrMetallicRoughness"]["baseColorTexture"] = dict(index=len(self.images) - 1)
        if bumps:
            self.images.append(bumps)
            m["normalTexture"] = dict(index=len(self.images) - 1, scale=1)
        if cut:
            m.update(alphaMode="MASK", alphaCutoff=.5)
        self.materials.append(m)
        return len(self.materials) - 1

    def face(self, m, corners, normals=None, uv=((0, 1), (1, 1), (1, 0), (0, 0)), wind=None):
        """Four corners, counter-clockwise when seen from the front. wind: for each corner how far it goes with the wind
        (0 the foot of the trunk, 1 the tips), how much it flutters, and how light it is in the crown, all from 0 to 1."""
        p, n, t, f, w = self.parts.setdefault(self.level, {}).setdefault(m, ([], [], [], [], []))
        a, b, c = corners[:3]
        u, v = [b[i] - a[i] for i in range(3)], [c[i] - a[i] for i in range(3)]
        k = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]
        long = math.sqrt(sum(q * q for q in k)) or 1
        s = len(p)
        p += corners
        n += normals or [[q / long for q in k]] * 4
        t += uv
        w += wind or [(0, 0, 1)] * 4
        self.windy = getattr(self, "windy", False) or wind is not None
        f += [s, s + 1, s + 2, s, s + 2, s + 3]

    def box(self, m, x0, y0, z0, x1, y1, z1):
        c = lambda x, y, z: (x1 if x else x0, y1 if y else y0, z1 if z else z0)
        for q in (((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)), ((1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)), ((1, 0, 1), (1, 0, 0), (1, 1, 0), (1, 1, 1)),
                  ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)), ((0, 1, 1), (1, 1, 1), (1, 1, 0), (0, 1, 0)), ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))):
            self.face(m, [c(*p) for p in q])

    def post(self, m, low, r0, high, r1, sides=10, wind=None):
        """A round post that gets thinner, with a lid. wind: what its lower and its upper end have."""
        ring = lambda y, r, i: (r * math.cos(2 * math.pi * i / sides), y, -r * math.sin(2 * math.pi * i / sides))
        for i in range(sides):
            n = [ring(0, 1, i), ring(0, 1, i + 1)]
            self.face(m, [ring(low, r0, i), ring(low, r0, i + 1), ring(high, r1, i + 1), ring(high, r1, i)], [n[0], n[1], n[1], n[0]],
                      ((i / sides, 1), ((i + 1) / sides, 1), ((i + 1) / sides, 0), (i / sides, 0)), wind and [wind[0], wind[0], wind[1], wind[1]])
            self.face(m, [(0, high, 0), ring(high, r1, i), ring(high, r1, i + 1), (0, high, 0)], wind=wind and [wind[1]] * 4)

    def save(self, path):
        blob, views, access = bytearray(), [], []

        def put(data, target=None):
            while len(blob) % 4:
                blob.append(0)
            views.append(dict(buffer=0, byteOffset=len(blob), byteLength=len(data), **({"target": target} if target else {})))
            blob.extend(data)
            return len(views) - 1

        def numbers(rows, kind, code, target, **more):
            flat = [v for r in rows for v in r] if kind != "SCALAR" else rows
            access.append(dict(bufferView=put(struct.pack(f"<{len(flat)}{code}", *flat), target), componentType=5126 if code == "f" else 5125, count=len(rows), type=kind, **more))
            return len(access) - 1
        name = os.path.splitext(os.path.basename(path))[0]
        meshes = []
        for level, parts in sorted(self.parts.items()):
            prims = []
            for i, (p, n, t, f, w) in sorted(parts.items()):
                box = dict(min=[min(v[k] for v in p) for k in range(3)], max=[max(v[k] for v in p) for k in range(3)])
                data = dict(POSITION=numbers(p, "VEC3", "f", 34962, **box), NORMAL=numbers(n, "VEC3", "f", 34962), TEXCOORD_0=numbers(t, "VEC2", "f", 34962))
                if getattr(self, "windy", False):
                    data["_WIND"] = numbers(w, "VEC3", "f", 34962)
                prims.append(dict(attributes=data, indices=numbers(f, "SCALAR", "I", 34963), material=i))
            meshes.append(dict(name=f"{name}_LOD{level}" if len(self.parts) > 1 else name, primitives=prims))
        images = [dict(bufferView=put(d), mimeType="image/png") for d in self.images]
        while len(blob) % 4:
            blob.append(0)
        doc = dict(asset=dict(version="2.0"), scene=0, scenes=[dict(nodes=list(range(len(meshes))))], nodes=[dict(name=q["name"], mesh=i) for i, q in enumerate(meshes)], meshes=meshes,
                   materials=self.materials, accessors=access, bufferViews=views, buffers=[dict(byteLength=len(blob))])
        if images:
            doc.update(images=images, samplers=[{}], textures=[dict(source=i, sampler=0) for i in range(len(images))])
        text = json.dumps(doc, separators=(",", ":")).encode()
        text += b" " * (-len(text) % 4)
        with open(path, "wb") as f:
            f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(blob)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(blob), b"BIN\0") + blob)


def flag(x, y, w=310, h=210):
    """Navy with a white disc and a swallow tail. Alpha 0 is cut away."""
    if x > w - 60 * (1 - abs(y - h / 2) / (h / 2)):
        return (0, 0, 0, 0)
    d = math.hypot(x - 105, y - h / 2)
    if d < 62:
        return (18, 42, 92, 255) if abs(x - 105) < 9 and d < 48 or abs(y - h / 2) < 9 and d < 48 else (246, 244, 236, 255)
    return (224, 178, 60, 255) if y < 14 or y > h - 15 else (18, 42, 92, 255)


def bumps(size, high, strength):
    """A normal map (OpenGL style) from a picture of heights: high(x, y) from 0 to 1."""
    def pixel(x, y):
        dx, dy = [(high((x + a) % size, (y + b) % size) - high((x - a) % size, (y - b) % size)) * strength for a, b in ((1, 0), (0, 1))]
        k = math.sqrt(dx * dx + dy * dy + 1)
        return ((.5 - .5 * dx / k) * 255, (.5 + .5 * dy / k) * 255, (.5 + .5 / k) * 255, 255)
    return png(None, size, size, pixel)


def tree(path):
    """A round tree in autumn colors, about 9 metres high: a trunk, a few limbs, and cards with a picture of leaves. Four levels:
    fewer and larger cards each time, and two crossed pictures for far away."""
    rng = random.Random(5)
    spots = [(rng.uniform(14, 114), rng.uniform(14, 114), rng.uniform(9, 15), rng.random()) for _ in range(46)]

    def leaf(x, y):
        for a, b, r, c in spots:
            u, v = x - a, y - b
            if abs(u) / r + (v / r) ** 2 < .8:
                return (205 + 40 * c, 92 + 70 * c, 28 + 14 * c, 255)
        return (200, 100, 30, 0)
    grain = seamless(64, 16, 3)
    bark = lambda x, y: grain(x, y // 4)
    crown = [(64 + 48 * r * math.cos(a), 62 + 52 * r * math.sin(a), rng.uniform(6, 11), rng.random()) for r, a in ((rng.random() ** .5, rng.uniform(0, 2 * math.pi)) for _ in range(150))]

    def far(x, y):
        # 128 by 192 dots for 7.6 by 9.4 metres
        for a, b, r, c in crown:
            if (x - a) ** 2 + (y - b) ** 2 < r * r:
                return [v * (1.02 - .0035 * y) for v in (205 + 40 * c, 92 + 70 * c, 28 + 14 * c)] + [255]
        return (112, 92, 74, 255) if abs(x - 64) < 4 and y > 60 else (200, 100, 30, 0)
    m = Model()
    wood = m.material("bark", picture=png(None, 64, 64, lambda x, y: [v * (.6 + .6 * bark(x, y)) for v in (112, 92, 74)] + [255]), bumps=bumps(64, bark, 1.5))
    leaves = m.material("leaves", picture=png(None, 128, 128, leaf), cut=True)
    picture = m.material("leaves far", picture=png(None, 128, 192, far), cut=True)
    # The trunk is stiff: it hardly moves below and a little at the top. Leaves go with the wood at their height, and farther the more they stand out.
    trunk = lambda y: .5 * math.tanh(2 * 6.7e-4 * y * y / .2)
    go = lambda x, y, z: min(1, trunk(y) + .5 * math.tanh(.27 * math.hypot(x, z)))
    cards = []
    for _ in range(330):
        a, up, r = rng.uniform(0, 2 * math.pi), rng.uniform(-1, 1), rng.uniform(.45, 1) ** .5
        cards.append((a, up, r, rng.uniform(0, math.pi), rng.uniform(-.5, .5), rng.uniform(.55, .85)))
    for level, (sides, every, grow) in enumerate(((10, 1, 1), (6, 3, 1.5), (4, 9, 2.3))):
        m.level = level
        m.post(wood, 0, .26, 4.5, .17, sides, ((0, 0, 1), (trunk(4.5), 0, 1)))
        m.post(wood, 4.5, .17, 7.6, .05, sides, ((trunk(4.5), 0, 1), (trunk(7.6), 0, .6)))
        for a, up, r, t, tilt, half in cards[::every]:
            s = math.sqrt(1 - up * up)
            x, y, z = 3.1 * r * s * math.cos(a), 5.9 + 3 * r * up, 3.1 * r * s * math.sin(a)
            half *= grow
            u = (math.cos(t) * half, 0, math.sin(t) * half)
            v = (math.sin(t) * math.sin(tilt) * half, math.cos(tilt) * half, -math.cos(t) * math.sin(tilt) * half)
            out = (x, y - 5.2, z)
            k = math.sqrt(sum(q * q for q in out)) or 1
            # The lower edge hangs on the twig, the upper edge flutters. Cards deep in the crown are darker.
            w = [(go(x, y, z), f, .5 + .5 * r) for f in (0, 0, 1, 1)]
            # All corners face away from the middle of the crown: that lights the leaves as one round shape
            m.face(leaves, [tuple((x, y, z)[i] + p * u[i] + q * v[i] for i in range(3)) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [tuple(q / k for q in out)] * 4, wind=w)
    m.level = 3
    for a in (0, math.pi / 2):
        x, z = 3.8 * math.cos(a), 3.8 * math.sin(a)
        m.face(picture, [(-x, 0, -z), (x, 0, z), (x, 9.4, z), (-x, 9.4, -z)], [(0, .6, .8), (0, .6, .8), (0, 1, 0), (0, 1, 0)], wind=[(0, 0, .7), (0, 0, .7), (.6, 0, 1), (.6, 0, 1)])
    m.save(path)


def bench(path):
    m = Model()
    wood, iron = m.material("wood", (.42, .24, .12)), m.material("iron", (.05, .05, .05), rough=.5)
    for i in range(3):
        m.box(wood, -.8, .42, -.22 + i * .15, .8, .46, -.1 + i * .15)
    for i in range(3):
        m.box(wood, -.8, .54 + i * .14, .22, .8, .65 + i * .14, .26)
    for x in (-.7, .64):
        m.box(iron, x, 0, -.2, x + .06, .42, -.14)
        m.box(iron, x, 0, .2, x + .06, .94, .22)
    m.save(path)


def marker(path):
    """A short log, painted white at the end."""
    m = Model()
    m.post(m.material("wood", (.36, .22, .12)), 0, .07, .16, .07, 14)
    m.post(m.material("wood white", (.9, .9, .86)), .16, .07, .19, .06, 14)
    m.save(path)


def main(course):
    with open(os.path.join(course, "course.json")) as f:
        holes = json.load(f)["holes"]
    look = os.path.join(course, "look")
    os.makedirs(look, exist_ok=True)
    j = lambda name: os.path.join(look, name)
    png(j("flag.png"), 310, 210, flag)
    ground(j("fairway.png"), (70, 118, 44), .5, 11)
    ground(j("sand.png"), (214, 142, 98), .22, 23)
    tree(j("maple.glb"))
    bench(j("bench.glb"))
    marker(j("marker.glb"))
    trees, benches = [], []
    rng = random.Random(1)
    for h in holes:
        tee, to = next(iter(h["tees"].values())), (h.get("corners") or [h["pin"]])[0]
        n = math.dist(tee, to)
        a, s = ((to[0] - tee[0]) / n, (to[1] - tee[1]) / n), ((to[1] - tee[1]) / n, -(to[0] - tee[0]) / n)
        spot = lambda ahead, side: (round(tee[0] + a[0] * ahead + s[0] * side, 2), round(tee[1] + a[1] * ahead + s[1] * side, 2))
        for i in range(4):
            trees.append([*spot(30 + 22 * i, 32 if i % 2 else -32), round(rng.uniform(.85, 1.2), 2), rng.randrange(360)])
        benches.append([*spot(-1, 8), 1, round(math.degrees(math.atan2(a[0], a[1])) % 360)])
    text = dict(flag=dict(pole="#f4f4f0", width=.62, height=.42), tees=dict(Back=dict(color="#101820")),
                ground=dict(fairway=dict(size=1.6, stripes=.18), sand=dict(size=2)),
                objects=dict(maple=dict(model="maple.glb", at=trees), bench=dict(model="bench.glb", at=benches)))
    with open(j("look.json"), "w") as f:
        json.dump(text, f, indent=1)
    print("Wrote", look)


if __name__ == "__main__":
    if len(sys.argv) != 2 or not os.path.isfile(os.path.join(sys.argv[1], "course.json")):
        sys.exit(__doc__)
    main(sys.argv[1])
