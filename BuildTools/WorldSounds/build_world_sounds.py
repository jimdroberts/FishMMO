#!/usr/bin/env python3
"""Makes the world's sound files: the footsteps, the rain, the waterfalls and the thunder.

The thunder and the rain are worked out from what makes them (thunder.py, rain.py), with no recording in them. The steps, the
swimming and the waterfalls are FishMMO's own mixes: no recording is shipped as it was found, each sound is cut, cleaned of
its background, re-pitched, equalised and layered from several, all of them CC0 or in the public domain (sources.json lists
each one with its page, its licence and what was taken from it).

    build_world_sounds.py --cache DIR --fetch            download the sources
    build_world_sounds.py --cache DIR --out DIR [NAME..] make the sounds (all, or those named)

Needs numpy and ffmpeg. Every choice comes from a seed kept with the sound's name, so the same sources give the same
sounds. The layout of the files is what RecordedSounds.cs reads: keep the constants below in step with it.
"""
import argparse, glob, hashlib, json, os, re, subprocess, sys, urllib.request, zlib
from concurrent.futures import ProcessPoolExecutor
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import master, rain as simulated_rain, thunder as simulated_thunder

RATE = 48000
# A strip: takes laid end to end in slots, each take starting LEAD into its slot. The first half are walking (or the
# lighter) takes, the second half running (or the heavier).
LEAD = 0.05
STEP_SLOT, STEP_TAKES = 0.8, 16
# A loop: exactly periodic over its length, written with this much of itself again on each side, so any window of that
# length joins up whatever padding an encoder adds.
MARGIN = 0.25
CACHE = ''

# ── Reading ──────────────────────────────────────────────────────────────

def load(path, start=None, length=None, ch=1):
    c = ['ffmpeg', '-v', 'error', '-nostdin']
    if start is not None: c += ['-ss', str(start)]
    if length is not None: c += ['-t', str(length)]
    c += ['-i', path, '-f', 'f32le', '-ac', str(ch), '-ar', str(RATE), '-']
    d = np.frombuffer(subprocess.run(c, capture_output=True, check=True).stdout, dtype=np.float32).astype(np.float64)
    return d if ch == 1 else d.reshape(-1, ch)

def files(pattern):
    found = sorted(glob.glob(os.path.join(CACHE, pattern), recursive=True))
    if not found: raise SystemExit('no source matches ' + pattern)
    return found

def takes(*patterns):
    return [trim(load(p)) for g in patterns for p in files(g)]

# ── Shaping ──────────────────────────────────────────────────────────────

def level(x, ms=5):
    w = int(RATE * ms / 1000); m = max(1, len(x) // w)
    x = np.pad(x, (0, max(0, m * w - len(x))))
    return np.sqrt((x[:m * w].reshape(m, w) ** 2).mean(1) + 1e-20)

def fade(x, a=0.002, b=0.02):
    x = x.copy(); n = min(len(x), int(a * RATE)); m = min(len(x), int(b * RATE))
    if n: x[:n] *= np.linspace(0, 1, n)
    if m: x[-m:] *= np.cos(np.linspace(0, np.pi / 2, m)) ** 2
    return x

def loudest(x, ms=50):
    e = level(x, ms / 4) ** 2
    k = np.convolve(e, np.ones(4) / 4, 'valid') if len(e) >= 4 else e
    return np.sqrt(k.max())

def trim(x, floor_db=-30):
    """From where the take first rises within floor_db of its peak to where it last falls below it, at a level of one."""
    e = level(x); on = np.where(e > e.max() * 10 ** (floor_db / 20))[0]; w = int(RATE * .005)
    x = x[max(0, on[0] - 1) * w:min(len(e), on[-1] + 4) * w]
    return fade(x / (loudest(x) + 1e-12))

def spectrum(x, curve):
    """Applies a gain curve: {hz: db}, straight lines between on a log scale, held at the ends."""
    n = 1 << int(np.ceil(np.log2(len(x) + RATE // 10)))
    f = np.maximum(np.fft.rfftfreq(n, 1 / RATE), 1.0); k = sorted(curve)
    g = np.interp(np.log2(f), np.log2(k), [curve[h] for h in k])
    return np.fft.irfft(np.fft.rfft(x, n) * 10 ** (g / 20), n)[:len(x)]

def low(hz, slope=12): return {hz: 0, hz * 2: -slope, hz * 4: -2.5 * slope, hz * 8: -4 * slope}
def high(hz, slope=12): return {hz / 8: -4 * slope, hz / 4: -2.5 * slope, hz / 2: -slope, hz: 0}

def pitch(x, factor):
    """Played at this speed (above one is higher and shorter)."""
    n = max(2, int(len(x) / factor))
    if factor > 1: x = spectrum(x, low(0.45 * RATE / factor, 24))
    return np.interp(np.arange(n) * factor, np.arange(len(x)), x)

def add(into, x, at, gain=1.0):
    a = int(at * RATE); n = min(len(x), len(into) - a)
    if n > 0: into[a:a + n] += x[:n] * gain

BANDS = np.array([63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000.])
def octaves(x):
    n = 1 << 14; w = np.hanning(n); P = 0
    if len(x) < n: x = np.pad(x, (0, n - len(x)))
    for s in range(0, len(x) - n + 1, n // 2): P = P + np.abs(np.fft.rfft(x[s:s + n] * w)) ** 2
    f = np.fft.rfftfreq(n, 1 / RATE)
    p = np.array([P[(f >= b / 2 ** .5) & (f < b * 2 ** .5)].sum() for b in BANDS])
    return 10 * np.log10(p / p.sum() + 1e-9)

def toward(x, target, most=14):
    """Brings a recording's balance toward a target (dB an octave), by at most this many dB: the sound's own movement is kept."""
    g = np.clip(np.array(target) - octaves(x), -most, most)
    return spectrum(x, dict(zip(BANDS, g - g.max())))

def clean(x, quiet, over=2.0, floor=0.06):
    """Takes the steady background out (the rain under a thunderclap), learnt from a quiet stretch."""
    n, h = 4096, 1024; w = np.hanning(n)
    def frames(y):
        y = np.pad(y, (n, n)); return np.array([np.fft.rfft(y[s:s + n] * w) for s in range(0, len(y) - n, h)])
    noise = (np.abs(frames(quiet)[4:-4]) ** 2).mean(0)
    noise = np.convolve(noise, np.ones(5) / 5, 'same')
    X = frames(x); P = np.abs(X) ** 2
    k = np.ones(5) / 5
    S = np.apply_along_axis(lambda c: np.convolve(c, k, 'same'), 0, P)
    S = np.apply_along_axis(lambda c: np.convolve(c, np.ones(3) / 3, 'same'), 1, S)
    G = np.maximum(np.sqrt(np.maximum(0, 1 - over * noise / (S + 1e-20))), floor)
    y = np.zeros(len(x) + 2 * n)
    for i, F in enumerate(X * G): y[i * h:i * h + n] += np.fft.irfft(F, n) * w
    return y[n:n + len(x)] / 1.5

def at_level(x, wanted, ms=50):
    """To this loudness, or lower where its peaks would need more than about 3 dB of rounding off."""
    return soft(x * min(wanted / loudest(x, ms), 1.35 / np.abs(x).max()))

def soft(x, ceiling=0.95):
    """Rounds off peaks over the ceiling instead of clipping them."""
    knee = 0.7 * ceiling; a = np.abs(x); over = a > knee
    y = x.copy(); y[over] = np.sign(x[over]) * (knee + (ceiling - knee) * np.tanh((a[over] - knee) / (ceiling - knee)))
    return y

# ── Footsteps ────────────────────────────────────────────────────────────

def crackles():
    """The loudest third of a second of each handful of dry leaves: one foot's worth."""
    out = []
    for p in files('rustle/x/rustle/*.flac'):
        x = spectrum(load(p), high(150)); e = level(x, 20) ** 2; n = min(len(e), 17)
        at = int(np.convolve(e, np.ones(n), 'valid').argmax()); out.append(trim(x[max(0, at - 1) * 960:(at + n + 2) * 960], -26))
    return out

def grounds():
    fan, kdd, sfx = 'fantozzi/x/**/flac/*', 'kdd/x/', 'sfx100/x/**/sfx100v2_'
    knock = lambda: takes('krpg/x/OGG/footstep0[0-9].ogg')
    grit = lambda: takes(fan + 'Stone*.flac')
    grass = lambda: takes(fan + 'Sand*.flac')
    thud = {60: -8, 90: 0, 350: 0, 900: -18, 3000: -40}
    # texture, how it is equalised, the weight under it, how much of that (walking, running), a second texture and how much
    return {
        'Grass': (grass() + crackles()[::3], {120: -16, 400: -6, 1500: 0, 5000: -2, 10000: -9, 16000: -18}, knock(), (.16, .42), crackles(), .25),
        'Leaves': (crackles() + takes(kdd + 'leaves0?.ogg'), {120: -10, 500: -2, 6000: 0, 12000: -6}, knock(), (.14, .36), grass(), .35),
        'Dirt': (knock() + takes(sfx + 'footstep_0[12].ogg'), {80: -3, 2500: 0, 6000: -5, 14000: -14}, knock(), (.35, .7), spectra(grit(), low(5000)), .30),
        'Mud': (takes(*['mud/x/**/mud_%02d.ogg' % i for i in (2, 5, 6, 7, 8, 10, 12, 13, 14, 16, 19, 20, 23, 25)], kdd + 'mud02.ogg'),
                {80: -4, 2500: 0, 6000: -6, 14000: -16}, knock(), (.25, .5), takes(sfx + 'footstep_wet_0?.ogg'), .35),
        'Sand': (grass(), {120: -14, 500: -6, 1500: -1, 3500: 0, 6000: -5, 12000: -16}, knock(), (.10, .30), spectra(grit(), low(3500)), .22),
        'Gravel': (grit() + takes(kdd + 'gravel.ogg'), {120: -8, 700: 0, 9000: -2, 16000: -10}, knock(), (.18, .42), takes(sfx + 'stones_0?.ogg'), .5),
        'Stone': (takes(kdd + 'stone01.ogg', 'msteps/x/metal_steps_0[1-9].wav', sfx + 'footstep_0[12].ogg'),
                  {70: -6, 250: 0, 1800: 0, 5000: -8, 14000: -16}, knock(), (.35, .65), grit(), .22),
        'Wood': (takes(kdd + 'wood0?.ogg', sfx + 'footstep_wood_0?.ogg'), {60: -5, 110: 0, 3000: 2, 9000: 0}, knock(), (.45, .8),
                 spectra(grit(), high(1500)), .10),
        'Snow': (takes('snow42/x/**/*gravel_[01]*.flac'), {100: -10, 400: -2, 1500: 0, 4000: 3, 12000: 0}, knock(), (.10, .28), None, 0),
        'Ice': (takes('snow42/x/**/*gravel_and_ice*.flac'), {100: -10, 400: -4, 2500: 3, 8000: 4}, knock(), (.16, .36),
                spectra(takes('msteps/x/metal_steps_1*.wav'), high(1200)), .30),
        'Water': (takes(*['water40/x/**/splash_%02d.ogg' % i for i in (3, 5, 8, 9, 12, 13, 14)], sfx + 'footstep_wet_0?.ogg'),
                  {100: -8, 300: 0, 6000: -1, 14000: -10}, knock(), (.10, .25), takes('water40/x/**/splash_0[26].ogg', 'water40/x/**/splash_1[05].ogg'), .5),
        'Metal': (takes('msteps/x/metal_steps_*.wav'), {70: -6, 300: 0, 8000: 0}, knock(), (.25, .5), takes(sfx + 'metal_0[256].ogg'), .16),
    }, thud

def spectra(xs, curve): return [spectrum(x, curve) for x in xs]

def one_step(rng, ground, running, used):
    texture, eq, body, weight, second, share = ground
    def draw(pool, key):
        # Every take is used before any comes round again, so neighbours in a strip share nothing.
        left = used.setdefault(key, [])
        if not left: left.extend(rng.permutation(len(pool)))
        return pool[left.pop()]
    slot = np.zeros(int((STEP_SLOT - LEAD - .05) * RATE))
    semis = lambda s: 2 ** (rng.uniform(-s, s) / 12)
    shift = 1.04 if running else 0.97
    heel, toe = draw(texture, 'heel'), draw(texture, 'toe')
    # A walk rolls: the heel, then the ball of the foot after it. A run comes down on the foot whole.
    gap = rng.uniform(.012, .035) if running else rng.uniform(.085, .14)
    x = np.zeros_like(slot)
    add(x, pitch(heel, shift * semis(1.6)), 0, 1.0)
    add(x, spectrum(pitch(toe, 1.08 * shift * semis(1.6)), {200: -8, 800: 0}), gap, rng.uniform(.4, .6) if running else rng.uniform(.5, .8))
    if second and share:
        add(x, pitch(draw(second, 'second'), shift * semis(2)), rng.uniform(0, gap), share * rng.uniform(.7, 1.3))
    x = spectrum(x, eq)
    x /= loudest(x)
    add(x, spectrum(pitch(draw(body, 'body'), rng.uniform(.72, .88)), THUD), 0 if running else .004, weight[running] * rng.uniform(.8, 1.2))
    # A run's step is over sooner: the foot is off the ground again.
    t = np.arange(len(x)) / RATE; hold, fall = (.12, .10) if running else (.26, .16)
    x *= np.where(t < hold, 1, np.exp(-(t - hold) / fall))
    x = fade(x, .001, .08)
    return at_level(x, .2)

THUD = {}
def steps(name):
    global THUD
    ground, THUD = grounds_for(name)
    rng = np.random.default_rng(zlib.crc32(name.encode())); used = {}
    out = np.zeros(int(STEP_TAKES * STEP_SLOT * RATE))
    for i in range(STEP_TAKES): add(out, one_step(rng, ground, i >= STEP_TAKES // 2, used), i * STEP_SLOT + LEAD)
    return out

def grounds_for(name):
    g, thud = grounds(); return g[name], thud

def strip(made, slot):
    out = np.zeros(int(len(made) * slot * RATE))
    for i, x in enumerate(made):
        x = x[:int((slot - LEAD - .05) * RATE)]
        add(out, at_level(fade(x, .001, .1), .2), i * slot + LEAD)
    return out

def swim():
    """Four arm strokes, then four plunges."""
    rng = np.random.default_rng(71); sp = lambda *n: takes(*['water40/x/**/splash_%02d.ogg' % i for i in n])
    light, big = sp(3, 5, 9, 12, 13, 14), sp(1, 4, 7, 8, 11); out = []
    wash = spectrum(load(files('river/a.wav')[0], 60, 20), high(300)); wash /= loudest(wash)
    for i in range(8):
        plunge = i >= 4; x = np.zeros(int(1.9 * RATE)); pool = big if plunge else light
        a, b = pool[i % len(pool)], pool[(i + 2) % len(pool)]
        add(x, pitch(a, rng.uniform(.72, .85) if plunge else rng.uniform(.88, 1.05)), 0)
        add(x, pitch(b, rng.uniform(.8, 1.0)), rng.uniform(.05, .16), .6)
        add(x, pitch(light[(i + 3) % len(light)], rng.uniform(.8, 1.2)), rng.uniform(.25, .5), .35)
        n = int((1.5 if plunge else .7) * RATE); s = int(rng.uniform(0, 15) * RATE); t = np.arange(n) / n
        add(x, wash[s:s + n] * np.sin(np.pi * t ** .5) ** 2, .02, .5 if plunge else .25)
        if plunge: add(x, spectrum(pitch(a, .45), low(220)), 0, .9)
        out.append(spectrum(x, {60: -4, 200: 0, 6000: -2, 14000: -12}))
    return strip(out, 2.0)

def rungs():
    rng = np.random.default_rng(72); w = takes('sfx100/x/**/sfx100v2_wood_0?.ogg', 'sfx100/x/**/sfx100v2_wood_hit_0?.ogg', 'kdd/x/wood0?.ogg')
    k = takes('krpg/x/OGG/footstep0[0-9].ogg'); cloth = takes('krpg/x/OGG/handleSmallLeather*.ogg', 'krpg/x/OGG/cloth?.ogg'); out = []
    for i in range(8):
        x = np.zeros(int(.7 * RATE)); add(x, pitch(w[i % len(w)], rng.uniform(.85, 1.1)), .0); add(x, pitch(w[(i + 4) % len(w)], rng.uniform(1.0, 1.3)), .03, .4)
        add(x, pitch(k[i], rng.uniform(.9, 1.1)), 0, .5); add(x, cloth[i % len(cloth)], 0, .2)
        out.append(spectrum(x, {80: -6, 200: 0, 4000: -2, 12000: -12}))
    return strip(out, STEP_SLOT)

def rustles():
    """Legs through tall grass."""
    rng = np.random.default_rng(73); f = crackles(); g = takes('fantozzi/x/**/flac/*Sand*.flac'); c = takes('krpg/x/OGG/cloth?.ogg'); out = []
    for i in range(8):
        x = np.zeros(int(.7 * RATE)); add(x, pitch(g[i % len(g)], rng.uniform(.95, 1.25)), .02); add(x, pitch(f[(3 * i) % len(f)], rng.uniform(1.0, 1.3)), .08, .5)
        add(x, pitch(c[i % len(c)], rng.uniform(1.0, 1.3)), 0, .4)
        x = spectrum(x, {250: -30, 900: -10, 2500: 0, 7000: 0, 14000: -8}); t = np.arange(len(x)) / RATE
        out.append(x * np.minimum(1, t / .07) * np.exp(-np.maximum(0, t - .25) / .12))
    return strip(out, STEP_SLOT)

# ── Loops ────────────────────────────────────────────────────────────────

def steady(x, seconds=1.5):
    """Evens out the slow rise and fall, which a loop would bring round again: the game varies the level itself."""
    n = len(x); w = int(seconds * RATE)
    f = np.fft.rfftfreq(n, 1 / RATE); g = np.exp(-.5 * (f * seconds) ** 2)
    p = np.fft.irfft(np.fft.rfft(x ** 2) * g, n)
    return x / np.sqrt(np.maximum(p, p.mean() * .02))

def round_loop(x, seconds, cross=2.0):
    """Joins the end to the start over a long equal-power cross-fade: periodic over exactly this length."""
    n, c = int(round(seconds * RATE)), int(cross * RATE); y = x[:n].copy(); t = np.linspace(0, np.pi / 2, c)
    y[:c] = x[:c] * np.sin(t) + x[n:n + c] * np.cos(t)
    return y

def layers(seconds, parts, target, rng):
    """One channel of a bed: stretches of several recordings, each started somewhere of its own, balanced and summed."""
    out = 0
    for path, start, end, speed, gain in parts:
        need = (seconds + 2.2) * speed
        # A recording shorter than the loop goes round itself first, joined the same way.
        if end - start < need:
            x = round_loop(load(path, start, end - start), end - start - 1.6, 1.5)
            x = np.roll(x, -int(rng.integers(len(x)))); x = np.tile(x, int(np.ceil(need * RATE / len(x))) + 1)[:int(need * RATE)]
        else: x = load(path, start + rng.uniform(0, end - start - need), need)
        x = spectrum(x, high(50, 24))
        out = out + gain * steady(round_loop(pitch(x, speed), seconds))
    y = toward(np.concatenate([out, out]), target); y = y[len(out) // 2:len(out) // 2 + len(out)]
    return steady(y, 2.0)

def bed(seconds, parts, target, rms, seed):
    """A loop, in mono: the game makes it wide itself, playing the right ear half a loop on from the left."""
    x = layers(seconds, parts, target, np.random.default_rng(seed))
    x *= rms / np.sqrt((x ** 2).mean()); x = soft(x); m = int(MARGIN * RATE)
    return np.concatenate([x[-m:], x, x[:2 * m]])

def looped(x):
    """A loop as the game reads it: some of itself again at each end."""
    m = int(MARGIN * RATE); return np.concatenate([x[-m:], x, x[:2 * m]])

def rain(kind): return looped(simulated_rain.roof() if kind == 'Roof' else simulated_rain.wash(kind))
def patter(ground, kind): return looped(simulated_rain.patter(ground, kind))

def falls(bright):
    f = lambda n: files('falls/%s.mka' % n)[0]
    river, park = files('pds/river.ogg')[0], files('river/a.wav')[0]
    if bright:
        return bed(19, [(f('02'), 2, 57, 1.05, .8), (park, 20, 480, 1.0, .5), (river, .5, 17, 1.2, .5)],
                   [-40, -32, -22, -14, -8, -6, -6, -10, -18], .15, 91)
    return bed(26, [(f('00'), 2, 58, .9, .9), (park, 20, 480, .62, .6), (river, .5, 17, .7, .6), (f('02'), 2, 57, .6, .6)],
               [-15, -9, -6, -6, -8, -12, -18, -25, -36], .15, 92)

# ── Thunder ──────────────────────────────────────────────────────────────

def thunder(kind, i): x = simulated_thunder.clap(kind, i); return fade(x * .1 / loudest(x, 400), .002, 3)

# ── Writing ──────────────────────────────────────────────────────────────

GROUNDS = ['Grass', 'Leaves', 'Dirt', 'Mud', 'Sand', 'Gravel', 'Stone', 'Wood', 'Snow', 'Ice', 'Water', 'Metal']
SOUNDS = {**{'Steps ' + g: (steps, g) for g in GROUNDS}, 'Swimming': (swim,), 'Rungs': (rungs,), 'Rustles': (rustles,),
          **{'Rain ' + k: (rain, k) for k in ('Light', 'Heavy', 'Roof')},
          **{'Rain On %s %s' % (g, k): (patter, g, k) for g in GROUNDS for k in ('Light', 'Heavy')}, 'Falls Roar': (falls, False), 'Falls Splash': (falls, True),
          **{'Thunder %s %d' % (k, i): (thunder, k, i) for k, n in (('Near', 5), ('Middle', 6), ('Far', 6)) for i in range(n)}}

# How loud each is at its loudest, LUFS, before the game turns it down for distance and the player's settings: a strike
# close by over everything, a downpour under it, a drizzle and a footstep well below. A ground's rain keeps its place
# beside the other grounds'.
LOUD = [('Thunder Near', -4.5), ('Thunder Middle', -5.5), ('Thunder Far', -6.5), ('Rain Heavy', -14.5), ('Rain Light', -20), ('Rain Roof', -17),
        ('Falls Roar', -14.5), ('Falls Splash', -14.5), ('Steps', -14), ('Swimming', -14), ('Rungs', -15), ('Rustles', -15)]

SAFE = .93   # no peak over this after the web build's own conversion

def leveled(name, x):
    loop = name.startswith(('Rain', 'Falls')); m = int(MARGIN * RATE); core = x[m:-2 * m] if loop else x
    if name.startswith('Rain On'): y = master.mastered(core, min(master.loudness(core) + 4, -15.5), loop=True)
    elif name.startswith('Thunder'): y = master.mastered(simulated_thunder.packed(core, name.split()[1]), next(v for k, v in LOUD if name.startswith(k)), 30, False, 2.5, .03)
    else: y = master.mastered(core, next(v for k, v in LOUD if name.startswith(k)), 4.5 if name.startswith('Steps') else 18, loop)
    return looped(y) if loop else y

def converted(x):
    """The peak left once this is an ogg and the web build has made that its own AAC: both overshoot sharp sounds."""
    run = lambda args, data: subprocess.run(['ffmpeg', '-v', 'error', '-nostdin', *args], input=data, capture_output=True, check=True).stdout
    ogg = run(['-f', 'f32le', '-ac', '1', '-ar', str(RATE), '-i', '-', '-c:a', 'libvorbis', '-q:a', '6', '-f', 'ogg', '-'], x.astype(np.float32).tobytes())
    low = run(['-i', '-', '-ar', '44100', '-c:a', 'pcm_s16le', '-f', 'wav', '-'], ogg)
    aac = run(['-i', '-', '-c:a', 'aac', '-b:a', '160k', '-f', 'adts', '-'], low)
    return np.abs(np.frombuffer(run(['-i', '-', '-f', 'f32le', '-'], aac), np.float32)).max()

def make(job):
    global CACHE
    name, CACHE, out = job; f, *args = SOUNDS[name]; x = leveled(name, f(*args))
    for _ in range(4):
        peak = converted(x)
        if peak <= SAFE: break
        x = x * (SAFE - .01) / peak
    if not np.isfinite(x).all() or np.abs(x).max() > 1: raise SystemExit(name + ' is out of range')
    path = os.path.join(out, name + '.ogg')
    subprocess.run(['ffmpeg', '-v', 'error', '-nostdin', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(RATE), '-i', '-', '-map_metadata', '-1',
                    '-fflags', '+bitexact', '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '6', path], input=x.astype(np.float32).tobytes(), check=True)
    return '%-18s %6.2f s %5d kB  peak %5.1f  rms %5.1f' % (name, len(x) / RATE, os.path.getsize(path) // 1000,
                                                              20 * np.log10(np.abs(x).max()), 10 * np.log10((x ** 2).mean()))

def fetch(cache):
    here = os.path.dirname(os.path.abspath(__file__))
    for s in json.load(open(os.path.join(here, 'sources.json')))['sources']:
        for f in s['files']:
            path = os.path.join(cache, f['path']); os.makedirs(os.path.dirname(path), exist_ok=True)
            if not os.path.exists(path):
                if path.endswith('.mka'):
                    subprocess.run(['ffmpeg', '-v', 'error', '-nostdin', '-user_agent', 'audio-fetch/1.0', '-i', f['url'], '-map', '0:a:0', '-c', 'copy', path], check=True)
                else:
                    with urllib.request.urlopen(urllib.request.Request(f['url'], headers={'User-Agent': 'audio-fetch/1.0'}), timeout=300) as r, open(path, 'wb') as o: o.write(r.read())
            if 'sha256' in f and hashlib.sha256(open(path, 'rb').read()).hexdigest() != f['sha256']: raise SystemExit(path + ' is not the file these sounds were made from')
            if re.search(r'\.(zip|7z)$', path):
                x = os.path.join(os.path.dirname(path), 'x'); os.makedirs(x, exist_ok=True); subprocess.run(['bsdtar', '-xf', path, '-C', x], check=True)

if __name__ == '__main__':
    p = argparse.ArgumentParser(); p.add_argument('--cache', required=True); p.add_argument('--fetch', action='store_true'); p.add_argument('--out'); p.add_argument('names', nargs='*')
    a = p.parse_args()
    if a.fetch: fetch(a.cache)
    if a.out:
        os.makedirs(a.out, exist_ok=True)
        with ProcessPoolExecutor(6) as ex:
            for line in ex.map(make, [(n, a.cache, a.out) for n in (a.names or SOUNDS)]): print(line, flush=True)
