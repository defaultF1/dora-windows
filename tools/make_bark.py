"""Builds app/sounds/bark.wav: one short, soft "arf" from a small dog, made from scratch (no recording).

A voice-like source (harmonics of a pitch that jumps up then falls, plus breath noise) is shaped by a few
mouth resonances that open up at the start ("w-arf"). Usage: python make_bark.py OUT.wav
"""
import sys
import wave
import numpy as np

SR = 44100
DUR = 0.21


def envelope(freqs, formants):
    """Sum of resonance bumps (centre Hz, width Hz, gain) at the given frequencies."""
    out = np.zeros_like(freqs)
    for c, bw, g in formants:
        out += g / (1 + ((freqs - c) / (bw / 2)) ** 2)
    return out


def formants_at(t):
    # The mouth opens over the first 35 ms: lower resonances rise, like "w" into "a".
    o = min(1.0, t / 0.035)
    o = o * o * (3 - 2 * o)
    return [(520 + 520 * o, 260, 1.0), (1150 + 750 * o, 330, 0.75), (2900, 520, 0.38), (4100, 700, 0.18)]


def pitch_at(t):
    # Up quickly, a short hold, then down: a single questioning "arf".
    if t < 0.03:
        return 640 + (860 - 640) * (t / 0.03)
    return 860 - 300 * min(1.0, (t - 0.03) / 0.15) ** 1.4


def amp_at(t):
    a = min(1.0, t / 0.010)
    d = np.exp(-max(0.0, t - 0.05) * 16.0)
    end = min(1.0, max(0.0, (DUR - t) / 0.018))      # down to silence before the end, so it never clicks
    return a * d * end


def build(seed=7):
    rng = np.random.default_rng(seed)
    n = int(DUR * SR)
    t = np.arange(n) / SR
    # A little wobble in the pitch: a real bark is never a clean tone.
    wob = np.convolve(rng.standard_normal(n), np.ones(220) / 220, 'same')
    f0 = np.array([pitch_at(x) for x in t]) * (1 + 0.25 * wob)
    phase = 2 * np.pi * np.cumsum(f0) / SR
    voiced = np.zeros(n)
    # Harmonics, each weighted by the resonances at its own frequency, sample by sample (blocks of 1 ms).
    blk = 44
    for s in range(0, n, blk):
        e = min(n, s + blk)
        tm = t[s]
        fm = formants_at(tm)
        f = f0[s]
        # Whole harmonics plus half ones (the voice "cracking" into a rough, growly edge).
        k = np.arange(0.5, int(9000 / f) + 1, 0.5)
        gains = envelope(k * f, fm) / k ** 0.6 * np.where(k % 1 == 0, 1.0, 0.4)
        voiced[s:e] = (gains[None, :] * np.sin(np.outer(phase[s:e], k))).sum(1)
    # Breath noise through the same resonances, frame by frame.
    noise = np.zeros(n)
    win = 512
    hop = 128
    w = np.hanning(win)
    raw = rng.standard_normal(n + win)
    freqs = np.fft.rfftfreq(win, 1 / SR)
    for s in range(0, n, hop):
        seg = raw[s:s + win] * w
        # The breath also has a wide hiss high up, which gives a bark its bite.
        spec = np.fft.rfft(seg) * (envelope(freqs, formants_at(s / SR)) + envelope(freqs, [(6000, 6000, 0.07)]))
        out = np.fft.irfft(spec) * w
        e = min(n, s + win)
        noise[s:e] += out[:e - s]
    voiced /= np.abs(voiced).max()
    noise /= np.abs(noise).max()
    # A rougher start (the bark's "catch"), then more voice.
    mix_noise = np.array([0.6 if x < 0.018 else 0.36 for x in t])
    x = (voiced * (1 - mix_noise) + noise * mix_noise) * np.array([amp_at(v) for v in t])
    # A touch of soft saturation for grit, and a tiny room so it does not sound dry and synthetic.
    x = np.tanh(x * 1.6) / np.tanh(1.6)
    tail = np.zeros(int(0.06 * SR))
    x = np.concatenate([x, tail])
    room = x.copy()
    for d, g in [(0.011, 0.18), (0.017, 0.12), (0.029, 0.08), (0.041, 0.05)]:
        k = int(d * SR)
        room[k:] += g * x[:-k]
    # Gentle fade so the end never clicks; peak at -6 dB, a polite notification.
    fade = int(0.02 * SR)
    room[-fade:] *= np.linspace(1, 0, fade)
    room *= 0.5 / np.abs(room).max()
    return room


if __name__ == '__main__':
    y = build()
    with wave.open(sys.argv[1], 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((y * 32767).astype('<i2').tobytes())
    print('samples', len(y), 'seconds', round(len(y) / SR, 3))
