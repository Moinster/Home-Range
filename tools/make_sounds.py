"""Makes the game's sounds from nothing but maths: python tools/make_sounds.py [names...]
Files go to Assets/Art/Sounds/<event>_<n>.wav. The game picks one of an event's files at random, so any number of them works.
To use a recording instead, put it there under the same name and add the event to KEEP below, with its source in Assets/Art/Sounds/SOURCES.md."""
import os, sys, wave, zlib
import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt, fftconvolve

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Art', 'Sounds')
# events that have better takes (see SOURCES.md): never overwritten
KEEP = set('''strike_driver strike_wood strike_iron strike_wedge strike_chip strike_putt strike_thin strike_fat turf_mown turf_rough turf_deep turf_sand turf_leaves turf_hard
hit_trunk hit_branch hit_leaves hit_path hit_rock hit_wall hit_wood hit_metal hit_glass hit_roof hit_cloth land_green land_mown land_rough land_sand land_leaves splash splash_small cup flagstick
bird_robin bird_chickadee bird_cardinal bird_sparrow bird_dove bird_crow bird_warbler gull crowd_clap crowd_cheer crowd_groan crowd_ooh
loop_surf loop_surf_rocks loop_wind loop_trees loop_rain loop_brook loop_falls loop_crickets loop_crowd'''.split())
rng = np.random.default_rng(1)

# ---- building blocks ----
def T(sec): return np.arange(int(sec * SR)) / SR
def noise(n): return rng.standard_normal(n)
def band(x, lo=None, hi=None, order=2):
    if lo and hi: s = butter(order, [lo, min(hi, SR * .49)], 'band', fs=SR, output='sos')
    elif lo: s = butter(order, lo, 'high', fs=SR, output='sos')
    else: s = butter(order, hi, 'low', fs=SR, output='sos')
    return sosfilt(s, x)
def env(n, attack, decay, curve=1.0):
    t = np.arange(n) / SR; return np.minimum(1, t / max(attack, 1e-5)) * np.exp(-(np.maximum(0, t - attack) / decay) ** curve)
def modes(sec, fs, decays, amps, click=.0006):
    """A struck body: each mode rings at its own pitch and dies at its own speed; the contact time softens the top."""
    t = T(sec); o = np.zeros(len(t))
    for f, d, a in zip(fs, decays, amps): o += a * np.sin(2 * np.pi * f * t + rng.uniform(0, .6)) * np.exp(-t / d)
    k = np.hanning(max(3, int(click * SR))); return np.convolve(o, k / k.sum())[:len(t)]
def burst(sec, lo, hi, attack, decay, curve=1.0): n = int(sec * SR); return band(noise(n), lo, hi) * env(n, attack, decay, curve)
def mix(*parts):
    """(sound, loudness, start in seconds)"""
    n = max(len(p) + int(at * SR) for p, _, at in parts); o = np.zeros(n)
    for p, g, at in parts: i = int(at * SR); q = p / (np.abs(p).max() + 1e-9); o[i:i + len(p)] += q * g
    return o
def crackle(sec, rate, lo, hi, grain=(.001, .006), shape=None):
    """Many tiny ticks: grass, leaves, sand and gravel are all made of them."""
    n = int(sec * SR); o = np.zeros(n + SR // 10); t = 0
    while t < sec:
        dens = 1 if shape is None else max(.02, float(np.interp(t / sec, np.linspace(0, 1, len(shape)), shape)))
        t += rng.exponential(1 / (rate * dens)); i = int(t * SR)
        if i >= n: break
        g = rng.uniform(*grain); m = int(g * 5 * SR); s = noise(m) * np.exp(-np.arange(m) / (g * SR)); o[i:i + m] += s * rng.pareto(2.5) * dens
    return band(o[:n], lo, hi)
def room(x, size=.25, wet=.06):
    """The faint answer of open air and ground, so nothing sounds as if it was made in a box."""
    n = int(size * SR); r = band(noise(n), 250, 3800) * np.exp(-np.arange(n) / (size * .28 * SR)); r /= np.sqrt((r ** 2).sum()); w = fftconvolve(x, r); w[:len(x)] = w[:len(x)] * wet + x; w[len(x):] *= wet; return w
def loop_noise(sec, shape, stereo=True):
    """Noise whose end runs into its beginning without a seam. shape(f) = loudness at each pitch."""
    n = int(sec * SR); f = np.fft.rfftfreq(n, 1 / SR); s = shape(np.maximum(f, 1)); out = []
    for _ in range(2 if stereo else 1): sp = (rng.standard_normal(len(f)) + 1j * rng.standard_normal(len(f))) * s; out.append(np.fft.irfft(sp, n))
    o = np.stack(out, 1); return o / np.sqrt((o ** 2).mean())
def slow(sec, per, lo, hi):
    """A slow wander between lo and hi that also has no seam; per = how many turns in the whole loop."""
    n = int(sec * SR); t = np.arange(n) / n; o = sum(rng.uniform(.4, 1) / (k ** .5) * np.sin(2 * np.pi * (k * t + rng.uniform())) for k in range(1, per + 1)); o = (o - o.min()) / (o.max() - o.min()); return lo + (hi - lo) * o
def bell(f, mid, wide): return np.exp(-(np.log2(f / mid) / wide) ** 2)
def wrap(o, x, i):
    """Adds x at sample i of a loop; what runs over the end comes in at the start."""
    n = len(o); k = (i + np.arange(len(x))) % n; np.add.at(o, k, x)
def pan(x, p): a = (p + 1) * np.pi / 4; return np.stack([x * np.cos(a), x * np.sin(a)], 1)

def save(event, i, x, peak=.89, fade=.02):
    x = np.asarray(x, float); loop = event.startswith('loop_')
    if not loop:
        x = x - x.mean(0); k = int(fade * SR); w = np.linspace(1, 0, k); x[-k:] = (x[-k:].T * w).T
    x = x / np.abs(x).max() * peak; os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, f'{event}_{i}.wav'), 'wb') as w:
        w.setnchannels(1 if x.ndim == 1 else x.shape[1]); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())

MAKE = {}
def sound(count, peak=.89):
    def d(f): MAKE[f.__name__] = (f, count, peak); return f
    return d
def J(v, by=.05): return v * rng.uniform(1 - by, 1 + by)

# ---- the club on the ball ----
@sound(4)
def strike_driver():
    # A hollow titanium head: a hard crack, then a bright ring that is gone in a tenth of a second
    f = [J(x, .015) for x in (3350, 4180, 5240, 6480, 7900)]; ring = modes(.45, f, [.045, .038, .03, .022, .016], [1, .8, .7, .45, .3], .00035)
    body = modes(.3, [J(410), J(820), J(1330)], [.018, .014, .012], [1, .8, .6]); crack = burst(.08, 1500, 11000, .0002, .004)
    return room(mix((crack, 1, 0), (ring, .55, .0002), (body, .6, 0), (burst(.12, 200, 900, .001, .02), .25, 0)), .3, .10)
@sound(4)
def strike_wood():
    f = [J(x, .015) for x in (2350, 3120, 4050, 5300)]; ring = modes(.35, f, [.026, .022, .016, .012], [1, .8, .5, .3], .0005)
    body = modes(.25, [J(360), J(700), J(1120)], [.022, .016, .012], [1, .8, .6]); crack = burst(.07, 1100, 9000, .0003, .0045)
    return room(mix((crack, .9, 0), (ring, .4, .0002), (body, .75, 0)), .28, .09)
@sound(4)
def strike_iron():
    # Forged steel: a short dense click with almost no ring
    f = [J(x, .02) for x in (1750, 2900, 4300, 6100)]; ring = modes(.2, f, [.011, .010, .008, .006], [1, .9, .6, .35], .0006)
    return room(mix((burst(.05, 900, 9000, .0003, .0035), 1, 0), (ring, .65, 0), (modes(.15, [J(230), J(480)], [.02, .014], [1, .7]), .55, .0005)), .22, .08)
@sound(4)
def strike_wedge():
    f = [J(x, .02) for x in (1450, 2450, 3900)]; ring = modes(.18, f, [.010, .008, .006], [1, .7, .4], .0009)
    return room(mix((burst(.05, 700, 7000, .0006, .004), .8, 0), (ring, .6, 0), (modes(.15, [J(210), J(430)], [.022, .015], [1, .6]), .6, .0005), (burst(.12, 2500, 9000, .004, .02), .12, .002)), .2, .07)
@sound(4)
def strike_chip():
    ring = modes(.14, [J(1300, .03), J(2150, .03), J(3400, .03)], [.009, .007, .005], [1, .6, .3], .0014); return room(mix((ring, 1, 0), (burst(.04, 600, 5000, .001, .004), .5, 0), (modes(.1, [J(260)], [.014], [1]), .4, 0)), .15, .05)
@sound(5)
def strike_putt():
    # Two soft knocks of a steel face on a urethane ball
    return room(mix((modes(.14, [J(980, .03), J(1720, .03), J(2650, .03)], [.012, .008, .005], [1, .55, .22], .0016), 1, 0), (modes(.1, [J(330)], [.012], [1], .002), .35, 0), (burst(.02, 1500, 6000, .0005, .002), .2, 0)), .12, .03)
@sound(3)
def strike_thin():
    # Low on the face: a hard, high clack that stings
    return room(mix((burst(.04, 2500, 13000, .0002, .0022), 1, 0), (modes(.25, [J(2700), J(4900), J(7300)], [.028, .02, .012], [1, .8, .5], .0003), .75, 0)), .2, .08)
@sound(3)
def strike_fat():
    # The ground first, the ball a moment later
    return room(mix((modes(.3, [J(72), J(118), J(190)], [.05, .035, .025], [1, .8, .5], .004), 1, 0), (burst(.25, 180, 1500, .003, .035), .55, 0), (crackle(.35, 260, 900, 6000, shape=[1, .6, .2, .05]), .3, .01), (burst(.04, 700, 4500, .001, .004), .28, .014)), .2, .05)

# ---- the ground the club goes through ----
@sound(4)
def turf_mown():
    return mix((modes(.2, [J(95), J(165)], [.028, .02], [1, .6], .004), 1, 0), (burst(.18, 300, 2200, .003, .024), .5, .001), (crackle(.28, 300, 1800, 9000, shape=[1, .5, .15, .03]), .35, .006))
@sound(4)
def turf_rough():
    s = [.5, 1, .55, .25, .1, .03]; return mix((burst(.4, 1400, 7500, .012, .06), .6, 0), (crackle(.45, 700, 1600, 10000, shape=s), .75, 0), (modes(.2, [J(100), J(170)], [.03, .02], [1, .5], .004), .55, .008))
@sound(4)
def turf_deep():
    # Long blades wrap the hosel: a tearing swish that starts before the ball and outlasts it
    n = int(.75 * SR); s = [.25, .9, 1, .6, .35, .18, .07, .02]; tear = band(noise(n), 900, 5200) * np.interp(np.arange(n) / n, np.linspace(0, 1, 8), s) * (1 + .6 * band(noise(n), None, 45) / .03).clip(.1, 2.5)
    return mix((tear, .8, 0), (crackle(.75, 900, 1300, 9000, (.002, .009), s), .8, 0), (modes(.22, [J(88), J(150)], [.035, .025], [1, .5], .005), .5, .03))
@sound(4)
def turf_sand():
    # A thump in heavy sand, then the spray coming down
    s = [1, .8, .5, .5, .4, .25, .12, .04]; return mix((modes(.25, [J(66), J(105), J(160)], [.05, .04, .025], [1, .8, .5], .005), 1, 0), (burst(.4, 350, 3800, .004, .05), .95, 0), (crackle(1.1, 1500, 2500, 13000, (.0005, .002), s), .5, .03))
@sound(3)
def turf_leaves():
    return mix((crackle(.7, 420, 1200, 9000, (.002, .012), [1, .8, .4, .25, .1, .03]), 1, 0), (modes(.2, [J(110)], [.03], [1], .004), .6, .004))
@sound(3)
def turf_hard():
    # A sole that skids over asphalt or rock
    return mix((burst(.05, 1500, 9000, .0003, .004), 1, 0), (burst(.16, 2200, 8000, .004, .03), .5, .002), (modes(.3, [J(2300), J(3700), J(5600)], [.05, .035, .02], [1, .6, .4]), .35, 0))
@sound(3)
def turf_mat():
    return mix((modes(.2, [J(140), J(235)], [.026, .018], [1, .7], .003), 1, 0), (burst(.12, 500, 3500, .002, .015), .45, 0))
@sound(3)
def turf_wet():
    return mix((burst(.25, 700, 5000, .004, .03), 1, 0), (crackle(.35, 200, 900, 4500, (.003, .012), [1, .5, .2, .05]), .6, .01))

# ---- the ball on things ----
@sound(5)
def hit_trunk():
    # Really solid: a golf ball into green wood
    f = J(330, .15); return room(mix((modes(.35, [f, f * 1.62, f * 2.71, f * 4.3], [.032, .022, .014, .008], [1, .8, .55, .35], .0009), 1, 0), (burst(.05, 700, 5500, .0003, .004), .8, 0), (modes(.25, [J(120)], [.03], [1], .003), .5, 0)), .55, .22)
@sound(4)
def hit_branch():
    f = J(760, .2); return room(mix((modes(.2, [f, f * 1.7, f * 2.9], [.016, .011, .007], [1, .6, .35], .0008), 1, 0), (burst(.03, 1200, 6000, .0003, .003), .5, 0), (crackle(.35, 120, 1800, 9000, shape=[1, .5, .2, .05]), .35, .01)), .4, .14)
@sound(5)
def hit_leaves():
    s = [.6, 1, .7, .45, .3, .2, .1, .03]; return room(mix((crackle(.85, 520, 1500, 10500, (.001, .008), s), 1, 0), (burst(.6, 2200, 9000, .02, .11), .4, 0), (crackle(.6, 30, 700, 3000, (.002, .006), [1, .6, .3, .1]), .35, .02)), .3, .06)
@sound(4)
def hit_path():
    # Asphalt: the high clack everyone turns round for
    f = J(3650, .06); return room(mix((burst(.03, 1800, 12000, .0001, .0018), .9, 0), (modes(.12, [f, f * 1.43, f * 2.05], [.008, .006, .004], [1, .6, .35], .0003), 1, 0), (modes(.1, [J(900)], [.008], [1]), .4, 0)), .4, .12)
@sound(4)
def hit_rock():
    f = J(2500, .12); return room(mix((burst(.03, 1200, 10000, .0001, .0024), 1, 0), (modes(.18, [f, f * 1.31, f * 1.94, f * 2.8], [.014, .011, .008, .005], [1, .8, .5, .35], .0003), .85, 0), (crackle(.35, 45, 1800, 9000, (.001, .003), [.2, 1, .4, .1]), .22, .03)), .5, .18)
@sound(4)
def hit_wall():
    # Mortared stone, like a sea wall: the click of rock with a heavy mass behind it
    f = J(1750, .1); return room(mix((burst(.04, 900, 8000, .0002, .003), 1, 0), (modes(.16, [f, f * 1.5, f * 2.3], [.011, .008, .005], [1, .7, .4], .0004), .8, 0), (modes(.2, [J(240), J(410)], [.022, .015], [1, .7], .001), .7, 0)), .6, .2)
@sound(4)
def hit_wood():
    # Planks over air: bridges, decks, sidings
    f = J(270, .1); return room(mix((modes(.4, [f, f * 1.9, f * 3.1, f * 4.6], [.05, .032, .02, .01], [1, .75, .45, .25], .0009), 1, 0), (burst(.04, 900, 5000, .0003, .0035), .55, 0)), .35, .12)
@sound(3)
def hit_metal():
    f = J(1150, .1); return room(mix((modes(1.1, [f, f * 1.58, f * 2.41, f * 3.27, f * 4.6], [.22, .17, .12, .08, .05], [1, .8, .7, .4, .3], .0004), 1, 0), (burst(.03, 2000, 10000, .0002, .002), .8, 0)), .4, .1)
@sound(3)
def hit_glass():
    f = J(2900, .08); return room(mix((modes(.35, [f, f * 1.42, f * 2.2], [.05, .035, .02], [1, .7, .4], .0003), .8, 0), (modes(.2, [J(420)], [.03], [1]), .9, 0), (burst(.02, 2500, 12000, .0001, .0015), .6, 0)), .3, .1)
@sound(3)
def hit_cloth(): return mix((modes(.25, [J(130), J(210)], [.035, .025], [1, .6], .006), 1, 0), (burst(.2, 300, 2200, .004, .03), .6, 0))
@sound(3)
def hit_roof(): return room(mix((modes(.3, [J(310), J(560), J(930)], [.03, .02, .013], [1, .8, .5], .0009), 1, 0), (burst(.05, 1000, 6500, .0003, .004), .7, 0)), .4, .12)

# ---- the ball coming down ----
@sound(4)
def land_green(): return mix((modes(.22, [J(112), J(185)], [.03, .02], [1, .5], .005), 1, 0), (burst(.09, 250, 1500, .002, .012), .35, 0))
@sound(4)
def land_mown(): return mix((modes(.2, [J(135), J(225)], [.024, .017], [1, .6], .004), 1, 0), (burst(.12, 400, 3000, .002, .014), .4, 0), (crackle(.12, 200, 2000, 8000, shape=[1, .3, .05]), .15, .002))
@sound(4)
def land_rough(): return mix((burst(.25, 1100, 6500, .005, .035), .7, 0), (crackle(.3, 480, 1600, 9000, shape=[1, .6, .2, .05]), .7, 0), (modes(.18, [J(125)], [.025], [1], .005), .7, .004))
@sound(4)
def land_sand(): return mix((modes(.2, [J(92), J(150)], [.032, .02], [1, .5], .006), 1, 0), (burst(.22, 500, 4500, .003, .03), .7, 0), (crackle(.4, 900, 3000, 12000, (.0005, .002), [1, .5, .3, .1, .02]), .25, .02))
@sound(3)
def land_leaves(): return mix((crackle(.4, 380, 1200, 9000, (.002, .01), [1, .5, .2, .05]), 1, 0), (modes(.18, [J(120)], [.026], [1], .005), .6, 0))
def bubble(sec, f0, f1, d): t = T(sec); f = f0 + (f1 - f0) * (t / sec) ** .7; return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / d) * np.minimum(1, t / .002)
@sound(4)
def splash():
    drops = [(bubble(.09, J(700, .4), J(1500, .4), .018), rng.uniform(.05, .22), rng.uniform(.22, 1.1)) for _ in range(16)]
    return room(mix((burst(.9, 600, 8500, .006, .14, .8), 1, .01), (bubble(.16, J(210), J(560), .045), .95, .035), (bubble(.12, J(330), J(840), .03), .5, .11), (burst(.05, 900, 6000, .0005, .006), .5, 0), *drops), .35, .08)
@sound(4)
def splash_small():
    drops = [(bubble(.07, J(900, .4), J(1900, .3), .014), rng.uniform(.08, .3), rng.uniform(.1, .5)) for _ in range(7)]
    return mix((burst(.35, 900, 8000, .003, .05), .8, 0), (bubble(.12, J(420), J(1050), .03), 1, .012), *drops)

# ---- the hole ----
def knock(f, d=.012): return mix((modes(.12, [f, f * 1.83, f * 2.9], [d, d * .7, d * .4], [1, .6, .3], .0009), 1, 0), (burst(.02, 1500, 7000, .0003, .002), .3, 0))
@sound(5)
def cup():
    # Down into a plastic cup sunk in earth: the drop on the floor, then a few quick knocks on the wall while it settles
    f = J(640, .06); t, g, p = 0, 1.0, []
    for i in range(int(rng.integers(5, 8))):
        p.append((knock(J(f if i % 2 == 0 else f * 1.35, .04), .02), g, t)); t += rng.uniform(.052, .085) * (.86 ** i) + .012; g *= rng.uniform(.5, .72)
    p.append((modes(.25, [J(185)], [.05], [1], .002), .55, 0)); x = mix(*p); t = T(.012); tube = np.zeros(int(.02 * SR)); tube[0] = 1; tube[int(.0011 * SR)] = .45; tube[int(.0024 * SR)] = .25; return np.convolve(x, tube)
@sound(3)
def lip():
    return mix((knock(J(820, .06), .014), 1, 0), (knock(J(980, .06), .01), .4, .05), (burst(.12, 500, 2500, .02, .03), .08, .03))
@sound(3)
def flagstick():
    # Fibreglass pole: a dull clack and a shiver
    n = int(.8 * SR); t = T(.8); f = J(410, .06); r = modes(.8, [f, f * 2.76, f * 5.4], [.09, .06, .03], [1, .8, .45], .0006) * (1 + .5 * np.sin(2 * np.pi * 23 * t)); return room(mix((r, 1, 0), (burst(.03, 1200, 7000, .0002, .003), .7, 0), (knock(J(900), .01), .4, .07), (knock(J(950), .01), .25, .125)), .2, .06)

# ---- the voices of the game ----
def tone(f, sec, d, soft=.004): t = T(sec); return (np.sin(2 * np.pi * f * t) + .28 * np.sin(2 * np.pi * 2.0 * f * t) * np.exp(-t / (d * .5)) + .12 * np.sin(2 * np.pi * 3.01 * f * t) * np.exp(-t / (d * .25))) * np.exp(-t / d) * np.minimum(1, t / soft)
@sound(1, .6)
def chime_birdie(): return room(mix((tone(659.3, 1.2, .3), .7, 0), (tone(880, 1.4, .42), .8, .13)), .7, .18)
@sound(1, .6)
def chime_eagle(): return room(mix((tone(659.3, 1.2, .3), .6, 0), (tone(880, 1.2, .3), .7, .12), (tone(1108.7, 1.2, .35), .7, .24), (tone(1318.5, 1.7, .5), .75, .36)), .8, .2)
@sound(1, .6)
def chime_best(): return room(mix((tone(523.3, 1.2, .3), .6, 0), (tone(784, 1.2, .3), .7, .14), (tone(1046.5, 1.6, .5), .8, .28)), .8, .2)

# ---- nature that goes on: these files are loops ----
@sound(1, .7)
def loop_wind():
    s = 24; low = loop_noise(s, lambda f: f ** -.9 * (f > 45) * bell(f, 190, 1.7)); hi = loop_noise(s, lambda f: bell(f, 620, .8)); return low * slow(s, 9, .35, 1)[:, None] + hi * (slow(s, 9, 0, 1) ** 2)[:, None] * .22
@sound(1, .7)
def loop_trees():
    s = 22; a = loop_noise(s, lambda f: bell(f, 3300, 1.25)); b = loop_noise(s, lambda f: bell(f, 1300, 1)); g = slow(s, 8, .12, 1); return a * (g ** 1.6)[:, None] + b * (slow(s, 8, .1, .7) * g)[:, None] * .6
@sound(1, .7)
def loop_rain():
    s = 16; n = s * SR; o = loop_noise(s, lambda f: bell(f, 4200, 1.7)) * .5
    for _ in range(2600): g = rng.uniform(.0006, .0035); m = int(g * 6 * SR); wrap(o, pan(band(noise(m), 1200, None) * np.exp(-np.arange(m) / (g * SR)) * min(6, rng.pareto(2.2)) * 1.1, rng.uniform(-1, 1)), int(rng.integers(n)))
    return np.clip(o, -6, 6)
@sound(1, .8)
def loop_surf():
    # Breakers on a gentle beach: each builds, falls and runs up the sand hissing
    s = 40; n = s * SR; o = loop_noise(s, lambda f: f ** -.7 * (f > 40) * bell(f, 260, 2)) * .22; at = 0
    while at < s - 3:
        L = rng.uniform(6, 8.5); m = int(L * SR); t = np.arange(m) / m; k = rng.uniform(.6, 1.15); p = rng.uniform(-.5, .5); roar = band(noise(m), 90, 1300) * np.exp(-((t - .33) / .12) ** 2); hiss = band(noise(m), 1300, 8500) * np.exp(-((t - .5) / .19) ** 2) * (t > .02); w = roar / roar.std() * .8 + hiss / hiss.std() * .5; w *= np.minimum(1, np.minimum(t, 1 - t) * 12); wrap(o, pan(w * k * .8, p), int(at * SR)); at += rng.uniform(5.2, 7.6)
    return o
@sound(1, .8)
def loop_surf_rocks():
    s = 36; o = loop_noise(s, lambda f: f ** -.8 * (f > 35) * bell(f, 200, 2.1)) * .35; at = 0
    while at < s - 3:
        L = rng.uniform(4, 6); m = int(L * SR); t = np.arange(m) / SR; k = rng.uniform(.5, 1.25); boom = band(noise(m), 45, 260) * env(m, .07, .55); smash = band(noise(m), 250, 6500) * env(m, .16, .8); drip = crackle(L, 160, 1200, 7000, (.002, .008), [0, .3, 1, .7, .3, .1])[:m]; w = boom / boom.std() * .55 + smash / smash.std() * .5 + drip / drip.std() * .16; w[-SR // 4:] *= np.linspace(1, 0, SR // 4); wrap(o, pan(w * k * .8, rng.uniform(-.7, .7)), int(at * SR)); at += rng.uniform(3.6, 6.8)
    return o
@sound(1, .7)
def loop_brook():
    s = 18; n = s * SR; o = loop_noise(s, lambda f: bell(f, 900, 1.6)) * .22
    for _ in range(1500): f = rng.lognormal(np.log(750), .5); d = rng.uniform(.012, .05); wrap(o, pan(bubble(d * 4, f, f * rng.uniform(1.15, 1.9), d) * min(3, rng.pareto(2.4)) * .9, rng.uniform(-.8, .8)), int(rng.integers(n)))
    return o
@sound(1, .8)
def loop_falls(): s = 18; return loop_noise(s, lambda f: bell(f, 620, 2.1)) * slow(s, 16, .82, 1)[:, None] + loop_noise(s, lambda f: bell(f, 3600, 1.3)) * slow(s, 24, .25, .5)[:, None]
@sound(1, .5)
def loop_crickets():
    s = 20; n = s * SR; o = loop_noise(s, lambda f: bell(f, 4700, .35)) * .03
    for _ in range(7):
        f = rng.uniform(4100, 5100); per = s / round(s / rng.uniform(.55, 1.1)); p = rng.uniform(-1, 1); far = rng.uniform(.15, 1); off = rng.uniform(0, per)
        for k in range(int(round(s / per))):
            if rng.random() < .06: continue
            for j in range(3): m = int(.021 * SR); t = np.arange(m) / SR; wrap(o, pan(np.sin(2 * np.pi * f * t) * np.sin(np.pi * np.arange(m) / m) ** .7 * far * J(1, .1), p), int((k * per + off + j * .036) * SR))
    return o
@sound(1, .6)
def loop_roll():
    s = 6; o = loop_noise(s, lambda f: bell(f, 420, 1.4), False) * slow(s, 40, .5, 1)[:, None] + loop_noise(s, lambda f: bell(f, 2600, 1), False) * slow(s, 60, .05, .35)[:, None]; return o[:, 0]
@sound(1, .6)
def loop_roll_hard(): s = 5; o = loop_noise(s, lambda f: bell(f, 1500, 1), False) * slow(s, 90, .3, 1)[:, None]; return o[:, 0]

# ---- birds ----
def whistle(pts, amp=None, vib=0, rate=0, harm=.06):
    """pts = (seconds, pitch): a clean whistle that glides through them"""
    ts, fs = zip(*pts); t = T(ts[-1]); f = np.interp(t, ts, fs) * (1 + vib * np.sin(2 * np.pi * rate * t)); ph = 2 * np.pi * np.cumsum(f) / SR; a = np.interp(t, *amp) if amp else np.sin(np.pi * np.linspace(0, 1, len(t))) ** .5; return (np.sin(ph) + harm * np.sin(2 * ph)) * a
def song(notes, wet=.2): return room(mix(*notes), .7, wet)
@sound(4, .7)
def bird_robin():
    p, t = [], 0
    for _ in range(int(rng.integers(4, 7))): a, b, c = rng.uniform(2000, 3100, 3); d = rng.uniform(.14, .26); p.append((whistle([(0, a), (d * .5, b), (d, c)], vib=.02, rate=rng.uniform(15, 35)), rng.uniform(.6, 1), t)); t += d + rng.uniform(.06, .22)
    return song(p)
@sound(3, .7)
def bird_chickadee(): f = J(3950, .04); return song([(whistle([(0, f), (.36, f * .985)]), 1, 0), (whistle([(0, f * .86), (.17, f * .85)]), .85, .43), (whistle([(0, f * .855), (.24, f * .84)]), .85, .64)])
@sound(3, .7)
def bird_cardinal():
    p, t = [], 0
    for _ in range(int(rng.integers(3, 6))): p.append((whistle([(0, J(4300)), (.12, 2700), (.3, J(1900))]), 1, t)); t += .4
    for _ in range(int(rng.integers(3, 8))): p.append((whistle([(0, 1900), (.07, J(3300)), (.11, 2500)]), .8, t)); t += .15
    return song(p)
@sound(4, .7)
def bird_sparrow():
    p, t = [], 0
    for _ in range(int(rng.integers(3, 8))): f = rng.uniform(3600, 5200); p.append((whistle([(0, f), (.03, f * 1.25), (.075, f * .85)], harm=.15), rng.uniform(.6, 1), t)); t += rng.uniform(.13, .3)
    return song(p)
@sound(3, .7)
def bird_warbler():
    p, t, f = [], 0, rng.uniform(4200, 5200)
    for i in range(int(rng.integers(9, 16))): p.append((whistle([(0, f), (.035, f * 1.18), (.07, f * .95)]), .5 + .04 * i, t)); t += .088; f *= 1.012
    return song(p)
@sound(2, .7)
def bird_dove():
    f = J(520, .05); return song([(whistle([(0, f * .95), (.12, f), (.28, f * 1.38), (.45, f * 1.05), (.62, f)], harm=.02), 1, 0)] + [(whistle([(0, f), (.12, f * 1.03), (.5, f * .97)], harm=.02), .85, .95 + i * .68) for i in range(3)])
def rasp(f0, f1, sec, forms, rough, vib=0):
    """A voice with a throat: a buzzing source through a few resonances. Crows, gulls and people."""
    t = T(sec); f = np.interp(t / sec, np.linspace(0, 1, len(f0)) if f1 is None else [0, 1], f0 if f1 is None else [f0, f1]) * (1 + vib * np.sin(2 * np.pi * 6 * t)) * (1 + rough * band(noise(len(t)), None, 90) / .06); ph = np.cumsum(f) / SR; src = 2 * (ph % 1) - 1 + .15 * noise(len(t)); o = np.zeros(len(t))
    for c, w, g in forms: o += g * sosfilt(butter(2, [c - w / 2, c + w / 2], 'band', fs=SR, output='sos'), src)
    return o
@sound(3, .7)
def bird_crow(): c = [(1250, 500, 1), (1900, 600, .8), (3100, 900, .3)]; return song([(rasp([J(520), 560, 430], None, .27, c, .012) * np.sin(np.pi * np.linspace(0, 1, int(.27 * SR))) ** .4, rng.uniform(.7, 1), i * J(.52)) for i in range(int(rng.integers(2, 5)))], .25)
@sound(5, .7)
def gull():
    c = [(1500, 700, 1), (2700, 900, .7), (4100, 1200, .3)]; p, t = [], 0
    if rng.random() < .6: L = rng.uniform(.6, .95); p.append((rasp([780, J(1180), 1080, 760], None, L, c, .004, .01) * np.sin(np.pi * np.linspace(0, 1, int(L * SR))) ** .45, 1, 0)); t = L + .12
    for i in range(int(rng.integers(2, 7))): L = rng.uniform(.19, .28); p.append((rasp([800, J(1120), 820], None, L, c, .004) * np.sin(np.pi * np.linspace(0, 1, int(L * SR))) ** .5, .85 * .93 ** i, t)); t += L + .06
    return song(p, .3)

# ---- people ----
VOWELS = {'a': [(740, 130, 1), (1180, 150, .6), (2600, 250, .25)], 'o': [(480, 110, 1), (850, 130, .5), (2500, 250, .12)], 'e': [(550, 110, 1), (1800, 200, .5), (2550, 250, .3)], 'u': [(340, 90, 1), (820, 130, .35), (2300, 250, .06)]}
def person(): w = rng.random() < .45; return rng.uniform(175, 250) if w else rng.uniform(95, 150), rng.uniform(1.12, 1.2) if w else rng.uniform(.93, 1.05)
def voice(curve, sec, v, k, rough=.006): return rasp([curve[0] * 1, *curve[1:]], None, sec, [(c * k, w, g) for c, w, g in VOWELS[v]], rough, .006)
def crowd(sec, people, make, spread):
    n = int((sec + spread) * SR) + SR // 2; o = np.zeros((n, 2))
    for _ in range(people): x, at = make(); x = x / (np.abs(x).max() + 1e-9) * rng.uniform(.25, 1); i = int(at * SR); x = x[:n - i]; o[i:i + len(x)] += pan(x, rng.uniform(-1, 1))
    return o
def hall(x, wet=.25): return np.stack([room(x[:, c], .9, wet) for c in range(2)], 1)
def claps(sec, people, shape):
    n = int(sec * SR); o = np.zeros((n + SR // 4, 2)); ts = np.linspace(0, 1, len(shape))
    for _ in range(people):
        per = rng.uniform(.17, .30); f = rng.uniform(850, 2100); p = rng.uniform(-1, 1); g = rng.uniform(.2, 1); t = rng.uniform(0, .5); q = rng.random(); m = int(.03 * SR); c = band(noise(m), f * .6, f * 1.9) * np.exp(-np.arange(m) / (.0045 * SR))
        while t < sec * .98:
            if np.interp(t / sec, ts, shape) > q: i = int(t * SR); o[i:i + m] += pan(c * g * J(1, .25), p)
            t += per * rng.uniform(.9, 1.1)
    return o
@sound(3, .75)
def crowd_clap(): return hall(claps(4.2, 130, [.75, 1, .9, .6, .3, .1, .02]), .3)
@sound(3, .85)
def crowd_cheer():
    def one(): f, k = person(); L = rng.uniform(1, 2.3); v = rng.choice(['e', 'a']); x = voice([f * 1.5, f * rng.uniform(1.9, 2.5), f * 2, f * 1.5], L, v, k, .01); return x * np.interp(np.linspace(0, 1, len(x)), [0, .08, .6, 1], [0, 1, .7, 0]), abs(rng.normal(0, .22))
    v = crowd(2.4, 110, one, 1.2); c = claps(5.2, 190, [.3, .9, 1, .9, .6, .3, .1, .02]); n = max(len(v), len(c)); o = np.zeros((n, 2)); o[:len(v)] += v / v.std() * .8; o[:len(c)] += c / c.std() * .75; return hall(o, .3)
@sound(3, .75)
def crowd_groan():
    def one(): f, k = person(); L = rng.uniform(.9, 1.7); x = voice([f * 1.35, f * 1.45, f * 1.05, f * .85], L, 'o', k); return x * np.interp(np.linspace(0, 1, len(x)), [0, .12, .5, 1], [0, 1, .7, 0]), abs(rng.normal(0, .13))
    return hall(crowd(1.8, 90, one, .8), .35)
@sound(2, .7)
def crowd_ooh():
    def one(): f, k = person(); L = rng.uniform(.7, 1.3); x = voice([f * 1.1, f * 1.5, f * 1.3], L, 'u', k); return x * np.interp(np.linspace(0, 1, len(x)), [0, .25, .6, 1], [0, 1, .8, 0]), abs(rng.normal(0, .12))
    return hall(crowd(1.4, 80, one, .8), .35)
@sound(1, .6)
def loop_crowd():
    s = 24; n = s * SR; o = loop_noise(s, lambda f: bell(f, 480, 1)) * .05
    for _ in range(60):
        f, k = person(); p = rng.uniform(-1, 1); g = rng.uniform(.1, 1) ** 1.5; t = rng.uniform(0, 3)
        while t < s:
            for _ in range(int(rng.integers(4, 14))):
                L = rng.uniform(.09, .24); a = f * rng.uniform(.88, 1.25); x = voice([a, a * rng.uniform(.9, 1.1)], L, rng.choice(list('aoeu')), k); x = x / (np.abs(x).max() + 1e-9) * np.sin(np.pi * np.linspace(0, 1, len(x))) ** .6; wrap(o, pan(x * g, p), int(t * SR)); t += L * rng.uniform(.95, 1.3)
            t += rng.exponential(2.2)
    return o

if __name__ == '__main__':
    want = sys.argv[1:] or list(MAKE)
    for name in want:
        f, count, peak = MAKE[name]
        if name in KEEP: print(name, 'kept: a recording'); continue
        for i in range(count): rng = np.random.default_rng(zlib.crc32(f'{name}{i}'.encode())); save(name, i + 1, f(), peak)
        print(name, count, flush=True)
