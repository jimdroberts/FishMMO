"""Levels: each sound as loud as it should be beside the others, and none past a safe peak.

Loudness is measured as broadcasters do (ITU-R BS.1770, in LUFS): how loud it is to an ear, not how tall its samples stand. A
crack's first millisecond stands far over the rest and would keep all of it quiet, so peaks are turned down as they pass and
the very tips rounded, as a recorder's own limiter does. Nothing is let over CEILING between the samples either, where a
player's converter would otherwise overshoot.
"""
import numpy as np

RATE = 48000
CEILING = 10 ** (-1.3 / 20)     # the encoder adds a little: this leaves every file under -1 dB true peak

def weighted(x):
    """Through BS.1770's K weighting: the head's lift of the highs, and less of the lowest lows."""
    n = len(x); z = np.exp(-2j * np.pi * np.fft.rfftfreq(n, 1 / RATE) / RATE)
    a = (1.53512485958697 - 2.69169618940638 * z + 1.19839281085285 * z ** 2) / (1 - 1.69065929318241 * z + .73248077421585 * z ** 2)
    b = (1 - 2 * z + z ** 2) / (1 - 1.99004745483398 * z + .99007225036621 * z ** 2)
    return np.fft.irfft(np.fft.rfft(x) * a * b, n)

def loudness(x):
    """The loudest 0.4 s, LUFS."""
    w = int(.4 * RATE); y = np.concatenate([[0], np.cumsum(weighted(np.pad(x, (w, w))) ** 2)]); return -.691 + 10 * np.log10(((y[w:] - y[:-w]) / w)[::480].max() + 1e-12)

def between(x, times=4):
    """The samples and what lies between them."""
    n = len(x); X = np.fft.rfft(x); return np.fft.irfft(np.concatenate([X, np.zeros(times * n // 2 + 1 - len(X), complex)]), times * n) * times

def limited(x, ceiling, release=.09):
    """Turned down ahead of each peak over this and let up slowly after it."""
    b = RATE // 1000; n = -(-len(x) // b); y = np.pad(x, (0, n * b - len(x))); p = np.abs(between(y)).reshape(n, -1).max(1)
    want = np.minimum(1, ceiling / np.maximum(p, 1e-9)); want = np.min([np.concatenate([want[k:], np.ones(k)]) if k >= 0 else np.concatenate([np.ones(-k), want[:k]]) for k in range(-1, 5)], axis=0)
    up = 1 - np.exp(-.001 / release); g = np.empty(n); last = 1.
    for i, w in enumerate(want): last = w if w < last else last + (w - last) * up; g[i] = last
    k = np.hanning(5)[1:-1]; g = np.minimum(g, np.convolve(np.pad(g, 1, 'edge'), k / k.sum(), 'valid'))
    return x * np.interp(np.arange(len(x)), (np.arange(n) + .5) * b, g)

def rounded(x, ceiling, knee=.65):
    """The tips bent over, worked out between the samples so that nothing folds back as a buzz."""
    y = between(x) / ceiling; a = np.abs(y); over = a > knee
    y[over] = np.sign(y[over]) * (knee + (1 - knee) * np.tanh((a[over] - knee) / (1 - knee))); n = len(x)
    return np.fft.irfft(np.fft.rfft(y)[:n // 2 + 1] / 4, n) * ceiling

def mastered(x, target, most=9., loop=False, over=1.3, release=.09):
    """To this loudness (its loudest 0.4 s), raised by no more than `most` dB, under the ceiling. A loop stays one.

    `over` is how far past the ceiling peaks may still stand when their tips are bent over, and `release` how soon the rest
    comes back up behind one: more over and sooner back is denser and louder, and rougher."""
    if loop: pad = min(len(x), 2 * RATE); y = mastered(np.concatenate([x[-pad:], x, x[:pad]]), target, most, False, over, release); return y[pad:pad + len(x)]
    gain = 0.
    for _ in range(6):
        y = rounded(limited(x * 10 ** (gain / 20), CEILING * over, release), CEILING); short = target - loudness(y)
        if abs(short) < .15 or gain >= most and short > 0: break
        gain = min(most, gain + short)
    peak = np.abs(between(y)).max(); return y * min(1, CEILING / peak)
