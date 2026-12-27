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
    """A small writer for .glb files. y is up, one unit is a metre, and 0, 0, 0 is the foot of the thing."""

    def __init__(self):
        self.parts, self.materials, self.images = [], [], []

    def material(self, name, color=(1, 1, 1), picture=None, cut=False, rough=.9):
        m = dict(name=name, doubleSided=True, pbrMetallicRoughness=dict(baseColorFactor=[*color, 1], metallicFactor=0, roughnessFactor=rough))
        if picture:
            self.images.append(picture)
            m["pbrMetallicRoughness"]["baseColorTexture"] = dict(index=len(self.images) - 1)
        if cut:
            m.update(alphaMode="MASK", alphaCutoff=.5)
        self.materials.append(m)
        self.parts.append(([], [], [], []))
        return len(self.materials) - 1

    def face(self, m, corners, normals=None, uv=((0, 1), (1, 1), (1, 0), (0, 0))):
        """Four corners, counter-clockwise when seen from the front."""
        p, n, t, f = self.parts[m]
        a, b, c = corners[:3]
        u, v = [b[i] - a[i] for i in range(3)], [c[i] - a[i] for i in range(3)]
        k = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]
        long = math.sqrt(sum(q * q for q in k)) or 1
        s = len(p)
        p += corners
        n += normals or [[q / long for q in k]] * 4
        t += uv
        f += [s, s + 1, s + 2, s, s + 2, s + 3]

    def box(self, m, x0, y0, z0, x1, y1, z1):
        c = lambda x, y, z: (x1 if x else x0, y1 if y else y0, z1 if z else z0)
        for q in (((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)), ((1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)), ((1, 0, 1), (1, 0, 0), (1, 1, 0), (1, 1, 1)),
                  ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)), ((0, 1, 1), (1, 1, 1), (1, 1, 0), (0, 1, 0)), ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))):
            self.face(m, [c(*p) for p in q])

    def post(self, m, low, r0, high, r1, sides=10):
        """A round post that gets thinner, with a lid."""
        ring = lambda y, r, i: (r * math.cos(2 * math.pi * i / sides), y, -r * math.sin(2 * math.pi * i / sides))
        for i in range(sides):
            n = [ring(0, 1, i), ring(0, 1, i + 1)]
            self.face(m, [ring(low, r0, i), ring(low, r0, i + 1), ring(high, r1, i + 1), ring(high, r1, i)], [n[0], n[1], n[1], n[0]],
                      ((i / sides, 1), ((i + 1) / sides, 1), ((i + 1) / sides, 0), (i / sides, 0)))
            self.face(m, [(0, high, 0), ring(high, r1, i), ring(high, r1, i + 1), (0, high, 0)])

    def save(self, path):
        blob, views, access, prims = bytearray(), [], [], []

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
        for i, (p, n, t, f) in enumerate(self.parts):
            box = dict(min=[min(v[k] for v in p) for k in range(3)], max=[max(v[k] for v in p) for k in range(3)])
            prims.append(dict(attributes=dict(POSITION=numbers(p, "VEC3", "f", 34962, **box), NORMAL=numbers(n, "VEC3", "f", 34962), TEXCOORD_0=numbers(t, "VEC2", "f", 34962)),
                              indices=numbers(f, "SCALAR", "I", 34963), material=i))
        images = [dict(bufferView=put(d), mimeType="image/png") for d in self.images]
        while len(blob) % 4:
            blob.append(0)
        name = os.path.splitext(os.path.basename(path))[0]
        doc = dict(asset=dict(version="2.0"), scene=0, scenes=[dict(nodes=[0])], nodes=[dict(name=name, mesh=0)], meshes=[dict(name=name, primitives=prims)],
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


def tree(path):
    """A round tree in autumn colors, about 9 metres high: a trunk, a few limbs, and cards with a picture of leaves."""
    rng = random.Random(5)
    spots = [(rng.uniform(14, 114), rng.uniform(14, 114), rng.uniform(9, 15), rng.random()) for _ in range(46)]

    def leaf(x, y):
        for a, b, r, c in spots:
            u, v = x - a, y - b
            if abs(u) / r + (v / r) ** 2 < .8:
                return (205 + 40 * c, 92 + 70 * c, 28 + 14 * c, 255)
        return (200, 100, 30, 0)
    bark = seamless(64, 16, 3)
    m = Model()
    wood = m.material("bark", picture=png(None, 64, 64, lambda x, y: [v * (.6 + .6 * bark(x, y // 4)) for v in (112, 92, 74)] + [255]))
    leaves = m.material("leaves", picture=png(None, 128, 128, leaf), cut=True)
    m.post(wood, 0, .26, 4.5, .17)
    m.post(wood, 4.5, .17, 7.6, .05)
    for _ in range(330):
        a, up, r = rng.uniform(0, 2 * math.pi), rng.uniform(-1, 1), rng.uniform(.45, 1) ** .5
        s = math.sqrt(1 - up * up)
        x, y, z = 3.1 * r * s * math.cos(a), 5.9 + 3 * r * up, 3.1 * r * s * math.sin(a)
        t, tilt, half = rng.uniform(0, math.pi), rng.uniform(-.5, .5), rng.uniform(.55, .85)
        u = (math.cos(t) * half, 0, math.sin(t) * half)
        v = (math.sin(t) * math.sin(tilt) * half, math.cos(tilt) * half, -math.cos(t) * math.sin(tilt) * half)
        out = (x, y - 5.2, z)
        k = math.sqrt(sum(q * q for q in out)) or 1
        # All corners face away from the middle of the crown: that lights the leaves as one round shape
        m.face(leaves, [tuple((x, y, z)[i] + p * u[i] + q * v[i] for i in range(3)) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [tuple(q / k for q in out)] * 4)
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
