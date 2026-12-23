"""Thunder from the lightning that makes it: no recording is used.

A return stroke heats every metre of a jagged channel at once. Each piece sends out a shock that is soon an N-wave (a sharp
rise, a straight fall through zero, a sharp return), and each is heard after its own distance over the speed of sound. So the
nearest piece cracks first, and kilometres of channel behind it roll in after. Where a stretch lies side on to the listener
its pieces arrive together and it booms; where it points at the listener they arrive one by one and it crackles.

On the way the air takes the highs, turbulence breaks each wave into a flurry, and the ground, hills and cloud send back a
long diffuse tail. The tail is noise shaped in time, not an echo loop, so that nothing in it rings.
"""
import numpy as np

RATE = 48000
SOUND = 340.0
# Shock lengths beside the strike's usual one.
SIZES = np.geomspace(.08, 2.6, 26); STEP = np.log(SIZES[1] / SIZES[0])

def jagged(rng, points, piece, bend):
    """A line through these points bent at every scale down to pieces this long, as leaders are."""
    p = np.asarray(points, float)
    while np.linalg.norm(np.diff(p, axis=0), axis=1).mean() > piece:
        d = np.diff(p, axis=0); size = np.linalg.norm(d, axis=1, keepdims=True)
        shift = rng.normal(size=d.shape); shift -= d * (shift * d).sum(1, keepdims=True) / (size ** 2 + 1e-9)
        q = np.empty((2 * len(p) - 1, 3)); q[::2] = p; q[1::2] = (p[:-1] + p[1:]) / 2 + shift * size * bend; p = q
    return p

def wander(rng, start, heading, climb, length, step=250.0, turn=.35):
    out = [np.array(start, float)]
    for _ in range(max(1, int(length / step))):
        heading += rng.normal() * turn; out.append(out[-1] + step * np.array([np.cos(heading), np.sin(heading), climb + rng.normal() * .2]))
    return out

def channel(rng, away):
    """Lines of (points, strength): the trunk, its branches, and the runs inside the cloud. The listener is at the origin."""
    top = rng.uniform(3200, 4800); foot = np.array([away, 0, 0.]); lean = rng.normal(size=2) * 500
    trunk = jagged(rng, [foot, foot + [lean[0] * .3, lean[1] * .3, top * .35], foot + [*lean, top]], 1.0, .13); lines = [(trunk, 1.)]
    for _ in range(rng.integers(5, 10)):
        at = trunk[int(len(trunk) * rng.uniform(.05, .8))]; run = rng.uniform(150, 900); h = rng.uniform(0, 2 * np.pi); down = rng.uniform(.3, .9)
        end = at + run * np.array([np.cos(h), np.sin(h), -down]); end[2] = max(end[2], 40)
        lines.append((jagged(rng, [at, end], 1.0, .15), rng.uniform(.15, .5)))
    for _ in range(rng.integers(2, 5)):
        lines.append((jagged(rng, wander(rng, trunk[-1], rng.uniform(0, 2 * np.pi), 0, rng.uniform(1500, 5000)), 1.5, .13), rng.uniform(.2, .5)))
    return lines

def smooth(rng, n, every, spread):
    """A slow random walk about zero, this wide, over n points."""
    k = max(2, int(n / every) + 2); return np.interp(np.linspace(0, k - 1, n), np.arange(k), rng.normal(size=k)) * spread

def folded(x, h):
    n = len(x) + len(h); m = 1 << int(np.ceil(np.log2(n))); return np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(h, m), m)[:len(x)]

def shaped(x, gain):
    """Through a filter given as gain(frequency), without delay."""
    m = 1 << int(np.ceil(np.log2(len(x) + RATE // 4))); return np.fft.irfft(np.fft.rfft(x, m) * gain(np.fft.rfftfreq(m, 1 / RATE)), m)[:len(x)]

def n_wave(seconds):
    n = int(seconds * RATE); return np.linspace(1, -1, n) / np.sqrt(n)

def blast(seconds):
    """The push of the whole channel letting go at once: a jump, and a long hollow after it. This is the boom."""
    t = np.arange(int(9 * seconds * RATE)) / RATE; x = (1 - t / seconds) * np.exp(-t / seconds) * (1 - np.exp(-t / .0004)); return x / np.sqrt((x ** 2).sum())

def boom(rng, train, seconds, last):
    """The blast of each stretch of trunk as it arrives, the first and nearest far the strongest. Driven a little hard, as air
    that near a strike is, which also lets speakers too small for the lowest notes say that they are there."""
    n = len(train); t = np.arange(n) / RATE; x = folded(train * np.exp(-t / last), blast(seconds)); x += .6 * folded(train * np.exp(-t / (.45 * last)), blast(seconds * .5))
    x = shaped(x, lambda f: 1 / np.sqrt(1 + (f / 420) ** 4)); x /= np.abs(x).max(); return np.tanh(2.2 * x)

def air(metres, damp):
    """What this much air leaves of each frequency."""
    return lambda f: 10 ** (-(damp * metres / 1000 * (np.maximum(f, 1) / 1000) ** 1.15) / 20)

def flurry(rng, metres):
    """One wave through turbulent air: itself, and a burst of late scraps, longer and thicker the further it came."""
    seconds = .004 + .012 * (metres / 1000) ** .9; n = int(seconds * 5 * RATE); t = np.arange(n) / RATE
    h = rng.normal(size=n) * np.exp(-t / seconds); h /= np.sqrt((h ** 2).sum()); share = min(.92, .35 + .16 * metres / 1000)
    h *= np.sqrt(share); h[0] += np.sqrt(1 - share); return h

def land(rng, seconds):
    """What the ground, hills and cloud send back of one instant: dense noise, lows lasting longest, in uneven swells."""
    n = int(seconds * RATE); t = np.arange(n) / RATE; out = np.zeros(n)
    for lo, hi, last, gain in ((20, 160, 1.5, 1.), (160, 500, .9, .8), (500, 1500, .5, .5), (1500, 5000, .25, .25)):
        band = shaped(rng.normal(size=n), lambda f: 1 / np.sqrt(1 + (lo / np.maximum(f, 1)) ** 6) / np.sqrt(1 + (f / hi) ** 6))
        band /= np.sqrt((band ** 2).mean()); out += band * gain * np.exp(-t / last)
    swell = np.exp(smooth(rng, n, .22 * RATE, .55)); start = 1 - np.exp(-t / .06)
    out *= swell * start; return out / np.sqrt((out ** 2).sum())

def strike(seed, away, seconds, damp, wet, wave, deep, last):
    """One clap heard this far from the strike. It starts with its first sound."""
    rng = np.random.default_rng(seed); n = int(seconds * RATE); lines = channel(rng, away)
    first = min(np.linalg.norm(p, axis=1).min() for p, _ in lines); edges = first * np.geomspace(1, 1 + 9000 / first, 15)
    dry = np.zeros(n); trains = {}; push = np.zeros(n + 2)
    for number, (p, strength) in enumerate(lines):
        d = np.linalg.norm(np.diff(p, axis=0), axis=1); m = (p[1:] + p[:-1]) / 2; k = len(m)
        loud = strength * np.exp(smooth(rng, k, 700, .55) + smooth(rng, k, 160, .55) + smooth(rng, k, 14, .45))
        # No two pieces carry the same energy, so no two shocks are the same length. Alike, they would all cancel at the
        # same pitches, and the thunder would sound hollow.
        size = np.clip(np.rint(np.log(SIZES[-1] / np.exp(smooth(rng, k, 25, .3) + rng.normal(size=k) * .7 - .45)) / STEP), 0, len(SIZES) - 1)
        late = smooth(rng, k, 90, .0025) * np.sqrt(away / 1000)
        for bounce, up in ((1., 1.6), (.45, -1.6)):
            r = np.linalg.norm(m - [0, 0, up], axis=1); t = ((r - first) / SOUND + late + .01) * RATE
            ok = (t >= 0) & (t < n); at = t[ok].astype(int); part = t[ok] - at; a = (bounce * loud * d / r)[ok]; b = np.clip(np.searchsorted(edges, r[ok]) - 1, 0, len(edges) - 1)
            if number == 0: push += np.bincount(at, a, n + 2)
            key = b * len(SIZES) + (len(SIZES) - 1 - size[ok].astype(int))
            for j in np.unique(key):
                s = key == j; trains[j] = trains.get(j, 0) + np.bincount(at[s], a[s] * (1 - part[s]), n + 2) + np.bincount(at[s] + 1, a[s] * part[s], n + 2)
    for j, r in enumerate(edges):
        x = np.zeros(n)
        for i, size in enumerate(SIZES):
            if j * len(SIZES) + i in trains: x += np.convolve(trains[j * len(SIZES) + i], n_wave(wave * size * (r / 1000 + .4) ** .12))[:n]
        if x.any(): dry += shaped(folded(x, flurry(rng, r)), air(r, damp))
    # The boom under it, as strong beside the loudest of the crackle as `deep` says. Strokes that follow down the same channel
    # are left out: tens of milliseconds behind, they are heard as an echo.
    low = boom(rng, push[:n], .0065 * (away / 1000 + .5) ** .2, last); w = int(.15 * RATE)
    loud = lambda x: np.sqrt(np.convolve(x ** 2, np.ones(w) / w, 'valid')[::480].max())
    whole = dry / loud(dry) + deep * low / loud(low)
    back = folded(whole, land(rng, 7)); back *= wet * np.sqrt((whole ** 2).sum() / (back ** 2).sum())
    return shaped(whole + back, lambda f: 1 / np.sqrt(1 + (24 / np.maximum(f, .1)) ** 8))

def settle(x, ratio, ms=60):
    """Brings the roll up under the crack, as an ear or a recorder does: slow levelling, not clipping."""
    w = int(ms * RATE / 1000); e = np.sqrt(folded(x ** 2, np.exp(-np.arange(6 * w) / w) / w).clip(0) + 1e-20)
    return x * (e / e.max() + .02) ** (1 / ratio - 1)

# How much of a clap stands over 600 Hz. Physics alone puts nearly all of it in notes the ear hardly hears and most speakers
# cannot play: as tall as any sound on paper, and quieter than the rain to listen to.
HEARD = {'Near': .45, 'Middle': .35, 'Far': .27}

def packed(x, kind):
    """Made ready to be played loud. The lowest notes make room for the crack and the tearing, by as much as this clap needs; and
    what is far behind the crack is let down, or it would come up with everything else and be heard as an echo."""
    t = np.arange(len(x)) / RATE; x = x * 10 ** (np.interp(t, [1.5, 3.5], [0, -3]) / 20)
    top = {'Near': 3000, 'Middle': 2500, 'Far': 1500}[kind]; rise = np.log2(top / 150)
    lean = lambda k: lambda f: 10 ** ((np.interp(f, [35, 60], [-5, 0]) + k * np.interp(np.log2(np.maximum(f, 1)), np.log2([150, top, 2 * top, 16000]), [0, rise, rise, rise - 1.5])) / 20)
    p = np.abs(np.fft.rfft(x)) ** 2; f = np.fft.rfftfreq(len(x), 1 / RATE); k = 0.
    while k < 5.5 and (q := p * lean(k)(f) ** 2)[f > 600].sum() < HEARD[kind] * q.sum(): k += .1
    return shaped(x, lean(k))

# Seed, metres off, the shock's length. Several of each kind, so that a storm does not repeat itself.
NEAR = [(11, 170, .0032), (12, 300, .0038), (13, 430, .0042), (14, 640, .0036), (15, 950, .0045)]
MIDDLE = [(21, 1600, .0045), (22, 2000, .0040), (23, 2400, .0050), (24, 2900, .0043), (25, 3500, .0048), (26, 4200, .0052)]
FAR = [(31, 5200, .0055), (32, 5700, .0046), (33, 6200, .0052), (34, 6800, .0048), (35, 7400, .0050), (36, 8000, .0054)]

def clap(kind, i):
    seed, away, wave = {'Near': NEAR, 'Middle': MIDDLE, 'Far': FAR}[kind][i]
    seconds, damp, wet, ratio, deep, last = {'Near': (12, 3.0, .10, 1.12, 2.3, 1.0), 'Middle': (14, 2.1, .22, 1.2, 1.1, 1.1), 'Far': (16, 1.1, .40, 1.2, .8, 2.2)}[kind]
    x = settle(strike(seed, away, seconds, damp, wet, wave, deep, last), ratio)
    # A strike holds: a second of body behind the crack, then away. Without it a clap is a click, however hard.
    peak = np.convolve(x ** 2, np.ones(4800), 'same').argmax() / RATE; body, hold = {'Near': (8, 1.1), 'Middle': (5, 1.4), 'Far': (2, 1.8)}[kind]
    if kind == 'Near': peak = min(peak, .1)
    t = np.arange(len(x)) / RATE - peak; x *= 10 ** (np.interp(t, [-.5, .08, .2, hold, 2.4 * hold, 6 * hold], [0, 0, body, body, 0, -9]) / 20)
    # And speaks up in the middle, where ears and small speakers are.
    lift = {'Near': 4, 'Middle': 3, 'Far': 2}[kind]; return shaped(x, lambda f: 10 ** (np.interp(np.log2(np.maximum(f, 1)), np.log2([90, 350, 4000, 9000]), [0, lift, lift, 0]) / 20))
