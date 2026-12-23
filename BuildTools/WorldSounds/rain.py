"""Rain, drop by drop: no recording is used.

Two layers, because the ground is not the same everywhere. The wash is all the rain too far off to tell what it falls on.
The patter is the drops within a few metres striking one kind of ground. The game plays the wash with the patter of whatever
the listener stands on.

Drops come in the sizes real rain has (Marshall and Palmer 1948: heavier rain, bigger drops), fall as fast as drops that size
do, and land at random over the ground round the listener. What each sounds like is its ground's own: a tick and a spray on
stone, a bubble's note in water, a tap on a leaf's skin, a pat on earth. Everything is worked out round a circle of time, so
the loops have no seam.
"""
import numpy as np

RATE = 48000
SIZES = np.array([.7, 1., 1.4, 1.9, 2.5, 3.2, 4.1])     # drops' diameters, mm
VARIANTS = 14                                            # different drops of each size
# The rates the loops are made at, mm/h. The weather's precipitation p is 50 p^2 mm/h.
RATES = {'Light': 3.5, 'Heavy': 30.}

def speed(d):
    """How fast a drop this wide falls, m/s (Atlas and others 1973)."""
    return np.maximum(.5, 9.65 - 10.3 * np.exp(-.6 * d))

def landing(rate):
    """Drops of each size landing on a square metre each second."""
    edges = np.concatenate([[.5], np.sqrt(SIZES[1:] * SIZES[:-1]), [5.]]); out = []
    for lo, hi in zip(edges[:-1], edges[1:]):
        d = np.linspace(lo, hi, 40); out.append(np.trapezoid(8000 * np.exp(-4.1 * rate ** -.21 * d) * speed(d), d))
    return np.array(out)

# ── What a drop sounds like ──────────────────────────────────────────────

def hiss(rng, lo, hi, last, rise=.00008, seconds=None):
    """A burst of noise in a band, dying in this many seconds."""
    n = int((seconds or 7 * last + 4 * rise) * RATE) + 64; m = 2 * n; f = np.fft.rfftfreq(m, 1 / RATE)
    x = np.fft.irfft(np.fft.rfft(rng.normal(size=m)) / np.sqrt(1 + (lo / np.maximum(f, 1)) ** 4) / np.sqrt(1 + (f / hi) ** 4), m)[:n]
    t = np.arange(n) / RATE; x *= np.exp(-t / last) * (1 - np.exp(-t / rise)); return x / np.sqrt((x ** 2).sum())

def ring(rng, hz, last, bend=0.):
    n = int(7 * last * RATE) + 16; t = np.arange(n) / RATE
    x = np.sin(2 * np.pi * hz * (t + bend * t * t / last / 2) + rng.uniform(0, 6.28)) * np.exp(-t / last) * (1 - np.exp(-t / .0001))
    return x / np.sqrt((x ** 2).sum())

def mix(*parts):
    """(seconds in, level, sound) laid over one another."""
    n = max(int(at * RATE) + len(x) for at, _, x in parts); out = np.zeros(n)
    for at, level, x in parts: s = int(at * RATE); out[s:s + len(x)] += level * x
    return out

def spray(rng, d, level, lo=3000, hi=11000):
    """The crown a big drop throws up, coming down in scraps."""
    return [(rng.uniform(.004, .045), level * rng.uniform(.2, 1), hiss(rng, lo, hi, rng.uniform(.0004, .0012))) for _ in range(int(rng.poisson(max(0, d - 1) * 2.2)))]

def stone(rng, d):
    return mix((0, 1, hiss(rng, 1700, 7500, .0011 + .0004 * d)), (0, .45, hiss(rng, 350, 1300, .0025)), (.001, .35, hiss(rng, 3500, 12000, .005)), *spray(rng, d, .3))

def water(rng, d):
    parts = [(0, .55, hiss(rng, 1500, 8000, .0009)), *spray(rng, d, .25)]
    # Small drops trap one tiny bubble nearly every time, up at fourteen kilohertz; big ones a larger, lower one, late.
    if d < 1.2: parts.append((.002, .5, ring(rng, rng.uniform(11500, 15500), .0008)))
    elif d > 1.8 and rng.random() < .7:
        hz = float(np.clip(np.exp(rng.normal(np.log(3400 - 450 * (d - 2)), .42)), 900, 9000))
        parts.append((rng.uniform(.008, .03), rng.uniform(.5, 1.1), ring(rng, hz, 9 / hz, rng.uniform(0, .12))))
        if rng.random() < .3: parts.append((rng.uniform(.03, .06), .4, ring(rng, hz * rng.uniform(1.2, 2), 7 / hz)))
    else: parts.append((0, .4, hiss(rng, 700, 3500, .002)))
    return mix(*parts)

def grass(rng, d):
    # Blades give: soft, and the drop shakes down through more than one.
    return mix((0, 1, hiss(rng, 900, 4500, .0028, .0004)), *[(rng.uniform(.004, .035), rng.uniform(.2, .55), hiss(rng, 1500, 6000, .0018, .0003)) for _ in range(rng.integers(1, 4))])

def leaves(rng, d):
    hz = rng.uniform(420, 1500)
    return mix((0, 1, ring(rng, hz, 2.2 / hz)), (0, .8, hiss(rng, 900, 5500, .0016)), (0, .35, ring(rng, hz * rng.uniform(1.9, 2.8), 1.6 / hz)), *spray(rng, d, .3, 1800, 7000))

def dirt(rng, d): return mix((0, 1, hiss(rng, 220, 1500, .0032, .0002)), (0, .35, hiss(rng, 1500, 5000, .0012)))

def mud(rng, d):
    parts = [(0, 1, hiss(rng, 180, 1100, .0045, .0003)), (.0015, .5, hiss(rng, 1200, 4200, .0028, .0004))]
    if d > 1.8 and rng.random() < .3: hz = rng.uniform(650, 1700); parts.append((rng.uniform(.006, .02), .7, ring(rng, hz, 4 / hz, .2)))
    return mix(*parts)

def sand(rng, d): return mix((0, 1, hiss(rng, 700, 3800, .0024, .0005)), (0, .3, hiss(rng, 200, 700, .003, .0004)))

def gravel(rng, d):
    return mix((0, 1, hiss(rng, 1300, 7000, .0009)), *[(rng.uniform(0, .003), rng.uniform(.3, .7), ring(rng, rng.uniform(1900, 7200), rng.uniform(.0006, .0018))) for _ in range(3)],
               (0, .4, hiss(rng, 350, 1200, .0025)), *spray(rng, d, .25))

def wood(rng, d):
    base = rng.uniform(230, 520)
    return mix((0, 1, ring(rng, base, .008)), (0, .7, ring(rng, base * rng.uniform(2.3, 3.1), .0045)), (0, .4, ring(rng, base * rng.uniform(4.8, 6.6), .0022)),
               (0, .8, hiss(rng, 900, 5000, .0011)), *spray(rng, d, .25))

def snow(rng, d): return mix((0, 1, hiss(rng, 250, 1700, .004, .0012)), (0, .25, hiss(rng, 1500, 4500, .002, .0008)))

def ice(rng, d):
    return mix((0, 1, hiss(rng, 2300, 9500, .0008)), *[(0, rng.uniform(.25, .6), ring(rng, rng.uniform(2600, 8200), rng.uniform(.0015, .0045))) for _ in range(3)], (0, .35, hiss(rng, 400, 1300, .002)), *spray(rng, d, .25))

SHEETS = [np.sort(np.random.default_rng(900 + i).uniform(380, 6800, 11)) for i in range(5)]
def metal(rng, d):
    sheet = SHEETS[rng.integers(len(SHEETS))]
    return mix((0, .9, hiss(rng, 1200, 8000, .0009)), *[(0, rng.uniform(.1, .5) * (900 / hz) ** .25, ring(rng, hz * rng.uniform(.995, 1.005), rng.uniform(16, 42) / hz)) for hz in sheet], *spray(rng, d, .2))

# Each ground, and how loud rain on it is beside the others (its loop's level).
GROUNDS = {'Grass': (grass, .060), 'Leaves': (leaves, .095), 'Dirt': (dirt, .055), 'Mud': (mud, .065), 'Sand': (sand, .045), 'Gravel': (gravel, .080), 'Stone': (stone, .080),
           'Wood': (wood, .090), 'Snow': (snow, .026), 'Ice': (ice, .080), 'Water': (water, .085), 'Metal': (metal, .105)}

# ── Rain ─────────────────────────────────────────────────────────────────

def fallen(rng, voices, seconds, rate, near, far, dull=0., variants=VARIANTS, most=2600, least=0.):
    """A loop of drops landing between these distances, metres. `voices` are the grounds they land on, and each one's share."""
    n = int(round(seconds * RATE)); out = np.zeros(n // 2 + 1, complex); f = np.fft.rfftfreq(n, 1 / RATE); area = np.pi * (far ** 2 - near ** 2); per = landing(rate)
    for voice, share in voices:
        for size, falling in zip(SIZES, per):
            if size < least: continue
            # Past a few thousand a second more drops are only more noise: as many are laid as that, and each made louder.
            real = falling * area * seconds * share; laid = min(real, most * seconds)
            for _ in range(variants):
                k = rng.poisson(laid / variants)
                if not k: continue
                r = np.sqrt(rng.uniform(near ** 2, far ** 2, k)); at = rng.uniform(0, n, k); i = at.astype(int); part = at - i
                # A drop's push goes as its mass and its speed; no two land quite alike.
                a = (size / 2) ** 3 * speed(size) / 7 / np.sqrt(r * r + 1.7 ** 2) * np.exp(rng.normal(size=k) * .5) * rng.choice([-1, 1], k) * np.sqrt(real / laid)
                train = np.bincount(i, a * (1 - part), n) + np.bincount((i + 1) % n, a * part, n)
                h = voice(rng, size); out += np.fft.rfft(train) * np.fft.rfft(h, n)
    if dull: out *= 10 ** (-dull * (f / 1000) ** 1.1 / 20)
    return np.fft.irfft(out, n)

def eased(x, most):
    """The few drops that land right by the ear, brought down to the rest: in a loop they would be known again."""
    r = np.sqrt((x ** 2).mean()); return np.tanh(x / (most * r)) * most * r

def leveled(x, rms): return x * rms / np.sqrt((x ** 2).mean())

def patter(ground, kind):
    """Rain at this rate on one ground, near enough to hear what it falls on."""
    voice, rms = GROUNDS[ground]; rng = np.random.default_rng([ord(c) for c in ground + kind])
    # In a downpour the fine drops are only a hiss, which the wash already has: here, the ones that are heard one by one.
    seconds, reach, most, least = {'Light': (14, 2.6, 8., 0), 'Heavy': (10, 2.2, 7., 1.8)}[kind]
    return leveled(eased(fallen(rng, [(voice, 1.)], seconds, RATES[kind], .5, reach, least=least), most), rms)

MIXED = [(grass, .3), (dirt, .2), (stone, .2), (leaves, .15), (water, .15)]

def wash(kind):
    """All the rain further off, on every ground at once, the air between taking its edge."""
    rng = np.random.default_rng([ord(c) for c in 'wash' + kind]); seconds = {'Light': 30, 'Heavy': 31}[kind]; rate = RATES[kind]
    x = fallen(rng, MIXED, seconds, rate, 4., 16., .35, 6, 900); far = fallen(rng, MIXED, seconds, rate, 16., 90., 1.0, 3, 900)
    return leveled(eased(leveled(x, 1) + leveled(far, .8), 6.), {'Light': .055, 'Heavy': .12}[kind])

def roof():
    """Under a roof of boards: the drops overhead through the wood, the room round them, and the rain outside."""
    rng = np.random.default_rng(77); n = 29 * RATE; x = fallen(rng, [(wood, .8), (dirt, .2)], 29, 12., .8, 4., 1.3, 10)
    t = np.arange(int(.5 * RATE)) / RATE; room = rng.normal(size=len(t)) * np.exp(-t / .07); room *= .5 / np.sqrt((room ** 2).sum()); room[0] += 1
    f = np.fft.rfftfreq(n, 1 / RATE); x = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(room, n), n)
    out = np.fft.irfft(np.fft.rfft(fallen(rng, MIXED, 29, 12., 6., 60., 1.0, 3, 900)) / np.sqrt(1 + (f / 1100) ** 4), n)
    return leveled(eased(leveled(x, 1) + leveled(out, .3), 6.), .1)
