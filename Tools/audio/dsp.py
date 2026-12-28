"""Shared signal tools: buses, filters, envelopes, reverb, loudness, WAV files.

Everything a *loop* goes through is circular. A `Bus` wraps notes that run past
its end back to its start, and filters and reverb are applied in the frequency
domain over exactly one loop length, so their tails wrap as well. The last sample
therefore continues into the first one without any cross-fade.
"""
import wave
import zlib

import numpy as np
from scipy import fft, signal

SR = 44100


def rng_for(name):
    """A random generator that depends only on the name: same file every run."""
    return np.random.default_rng(zlib.crc32(name.encode()))


def db(x):
    return 10.0 ** (x / 20.0)


def to_db(x):
    return 20.0 * np.log10(max(float(x), 1e-9))


def mtof(midi):
    return 440.0 * 2.0 ** ((np.asarray(midi, float) - 69.0) / 12.0)


def samples(seconds):
    return int(round(seconds * SR))


def timeline(seconds):
    return np.arange(samples(seconds)) / SR


def curve(n, points):
    """Smooth envelope through (second, value) points, cosine between them."""
    t = np.arange(n) / SR
    ts, vs = (np.array(c, float) for c in zip(*points))
    k = np.clip(np.searchsorted(ts, t, side="right") - 1, 0, len(ts) - 2)
    u = np.clip((t - ts[k]) / np.maximum(ts[k + 1] - ts[k], 1e-9), 0, 1)
    return vs[k] + (vs[k + 1] - vs[k]) * (0.5 - 0.5 * np.cos(np.pi * u))


def fades(x, fade_in=0.0005, fade_out=0.01):
    """Short raised-cosine fades, so a one-shot starts and ends at zero."""
    x = np.array(x, float)
    shape = (-1,) + (1,) * (x.ndim - 1)
    a, b = max(samples(fade_in), 1), max(samples(fade_out), 1)
    x[:a] *= (0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a)).reshape(shape)
    x[-b:] *= (0.5 + 0.5 * np.cos(np.pi * np.arange(1, b + 1) / b)).reshape(shape)
    return x


# ---------------------------------------------------------------- filters
def biquad(kind, f, q=0.707, gain=0.0):
    """One RBJ cookbook section: lp, hp, bp, peak, low or high (shelves)."""
    w = 2 * np.pi * min(f, SR * 0.49) / SR
    a, c, s = 10 ** (gain / 40), np.cos(w), np.sin(w) / (2 * q)
    r = 2 * np.sqrt(a) * s
    num, den = {
        "lp": ([(1 - c) / 2, 1 - c, (1 - c) / 2], [1 + s, -2 * c, 1 - s]),
        "hp": ([(1 + c) / 2, -1 - c, (1 + c) / 2], [1 + s, -2 * c, 1 - s]),
        "bp": ([s, 0, -s], [1 + s, -2 * c, 1 - s]),
        "peak": ([1 + s * a, -2 * c, 1 - s * a], [1 + s / a, -2 * c, 1 - s / a]),
        "low": ([a * (a + 1 - (a - 1) * c + r), 2 * a * (a - 1 - (a + 1) * c),
                 a * (a + 1 - (a - 1) * c - r)],
                [a + 1 + (a - 1) * c + r, -2 * (a - 1 + (a + 1) * c),
                 a + 1 + (a - 1) * c - r]),
        "high": ([a * (a + 1 + (a - 1) * c + r), -2 * a * (a - 1 + (a + 1) * c),
                  a * (a + 1 + (a - 1) * c - r)],
                 [a + 1 - (a - 1) * c + r, 2 * (a - 1 - (a + 1) * c),
                  a + 1 - (a - 1) * c - r]),
    }[kind]
    return np.concatenate([num, den]) / den[0]


def eq(x, *bands):
    """Filter a one-shot in time. Each band is (kind, frequency[, q[, gain]])."""
    return signal.sosfilt(np.array([biquad(*b) for b in bands]), x, axis=0)


def eq_loop(x, *bands):
    """The same filters applied circularly, for loops."""
    n = len(x)
    z = np.exp(-2j * np.pi * np.arange(n // 2 + 1) / n)
    h = np.ones(len(z), complex)
    for band in bands:
        b0, b1, b2, _, a1, a2 = biquad(*band)
        h *= (b0 + z * (b1 + z * b2)) / (1 + z * (a1 + z * a2))
    spec = fft.rfft(x, axis=0)
    return fft.irfft(spec * (h if x.ndim == 1 else h[:, None]), n, axis=0)


def smooth_noise_loop(n, rng, cutoff):
    """Periodic slow random curve, zero mean, unit deviation (gusts, drift)."""
    spec = np.zeros(n // 2 + 1, complex)
    k = max(int(cutoff * n / SR), 2)
    spec[1:k + 1] = rng.normal(size=k) + 1j * rng.normal(size=k)
    x = fft.irfft(spec, n)
    return x / x.std()


# ---------------------------------------------------------------- mixing
class Bus:
    """A stereo track. With loop=True, anything past the end wraps around."""

    def __init__(self, n, loop):
        self.n, self.loop = n, loop
        self.x = np.zeros((n, 2))

    def add(self, mono, t, gain=1.0, pan=0.0):
        """Mix `mono` in at second `t`; pan runs from -1 to 1, equal power."""
        angle = (pan + 1) * np.pi / 4
        stereo = mono[:, None] * (gain * np.array([np.cos(angle), np.sin(angle)]) * 1.4142)
        self.add_stereo(stereo, t)

    def add_stereo(self, y, t):
        start = samples(t)
        if not self.loop:
            start = max(start, 0)
            end = min(start + len(y), self.n)
            self.x[start:end] += y[:max(end - start, 0)]
            return
        pos, start = 0, start % self.n
        while pos < len(y):
            m = min(self.n - start, len(y) - pos)
            self.x[start:start + m] += y[pos:pos + m]
            pos, start = pos + m, 0

    def eq(self, *bands):
        self.x = eq_loop(self.x, *bands) if self.loop else eq(self.x, *bands)
        return self


def room(rng, t60=1.8, predelay=0.018, bright=5000.0, dark=1400.0):
    """Stereo impulse response of a small wooden hall: a few early reflections,
    then dense noise that loses its highs as it decays."""
    n = samples(t60 * 1.15)
    t = np.arange(n) / SR
    noise = rng.normal(size=(n, 2))
    env = 10 ** (-3 * t / t60) * np.minimum(t / 0.03, 1)
    high = eq(noise, ("lp", bright), ("hp", 180)) * (env * np.exp(-t / (t60 * 0.16)))[:, None]
    low = eq(noise, ("lp", dark), ("hp", 180)) * env[:, None]
    ir = high + low
    ir /= np.sqrt((ir ** 2).sum(axis=0))
    early = np.zeros_like(ir)
    for _ in range(9):
        at = samples(rng.uniform(0.006, 0.045))
        early[at] += rng.uniform(-0.22, 0.22, 2)
    ir += eq(early, ("lp", bright * 0.8))
    return np.concatenate([np.zeros((samples(predelay), 2)), ir])


def reverb(x, ir, loop):
    """Convolve stereo with stereo; circular when it is a loop."""
    n = len(x) if loop else fft.next_fast_len(len(x) + len(ir), real=True)
    y = fft.irfft(fft.rfft(x, n, axis=0) * fft.rfft(ir, n, axis=0), n, axis=0)
    return y[:len(x)]


# ---------------------------------------------------------------- loudness
def k_weight(x):
    """ITU-R BS.1770 weighting (shelf plus high pass), designed for 44.1 kHz."""
    return eq(x, ("high", 1681.97, 0.7072, 4.0), ("hp", 38.135, 0.5003))


def _block_power(x, size, hop):
    x = k_weight(x.reshape(len(x), -1))
    if len(x) < size:
        x = np.concatenate([x, np.zeros((size - len(x), x.shape[1]))])
    total = np.concatenate([[0], np.cumsum((x ** 2).sum(axis=1))])
    at = np.arange(0, len(x) - size + 1, hop)
    return (total[at + size] - total[at]) / size


def lufs(x):
    """Integrated loudness with the usual -70 absolute and -10 relative gates."""
    p = _block_power(x, samples(0.4), samples(0.1))
    p = p[p > 10 ** ((-70 + 0.691) / 10)]
    if not len(p):
        return -99.0
    p = p[p >= p.mean() * 0.1]
    return -0.691 + 10 * np.log10(p.mean())


def punch(x):
    """Loudest 100 ms, K-weighted: how loud a short effect is perceived."""
    return -0.691 + 10 * np.log10(_block_power(x, samples(0.1), samples(0.01)).max() + 1e-12)


def soft_limit(x, ceiling, knee_db=5.0):
    """Leaves everything under the knee untouched and rounds peaks off above it.
    It has no memory, so it cannot break a loop."""
    top, knee = db(ceiling), db(ceiling - knee_db)
    a, room_left = np.abs(x), top - knee
    return np.where(a <= knee, x, np.sign(x) * (knee + room_left * np.tanh((a - knee) / room_left)))


def master(x, target, measure, ceiling=-1.5):
    """Bring x to the target loudness, limiting peaks only when needed."""
    gain = db(target - measure(x))
    for _ in range(6):
        y = soft_limit(x * gain, ceiling) if np.abs(x * gain).max() > db(ceiling - 5) else x * gain
        miss = target - measure(y)
        if abs(miss) < 0.05:
            break
        gain *= db(np.clip(miss, -3, 3))
    return y


# ---------------------------------------------------------------- files
def write_wav(path, x):
    pcm = np.round(np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1 if x.ndim == 1 else x.shape[1])
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(pcm.tobytes())


def read_wav(path):
    """Returns (samples, channels) array and the sample rate."""
    with wave.open(str(path), "rb") as f:
        if f.getsampwidth() != 2:
            raise ValueError(f"{path} is not 16 bit")
        raw = np.frombuffer(f.readframes(f.getnframes()), "<i2")
        return raw.reshape(-1, f.getnchannels()) / 32768.0, f.getframerate()
