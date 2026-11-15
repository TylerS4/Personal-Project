"""Generates the radio beep / squelch that opens every engineer message (original work, see ASSETS.md).

Run:  py ArtSource/Voice/generate_beep.py [output folder]
Writes mono 16-bit 44.1 kHz vo_beep.wav into Assets/Audio/Voice/ (or the folder given).
Same house style as ArtSource/Audio/generate_sfx.py: numpy + wave, fixed seed, so re-running gives the same file.
"""
import os
import sys
import wave

import numpy as np

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Audio", "Voice")


def write(path, x, peak=0.7):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(f"{path}  {len(x) / SR:.2f} s")


def envelope(n, attack, release):
    """Linear fade in / out (seconds), flat in between."""
    e = np.ones(n)
    a, r = int(SR * attack), int(SR * release)
    e[:a] = np.linspace(0, 1, a)
    e[-r:] = np.linspace(1, 0, r)
    return e


def radio_beep():
    """Two short tones (1.2 kHz then 1.6 kHz) and a 60 ms burst of band-limited squelch noise. 0.24 s."""
    rng = np.random.default_rng(7)
    parts = []
    for freq, seconds in ((1200, 0.07), (1600, 0.09)):
        t = np.arange(int(SR * seconds)) / SR
        tone = np.sin(2 * np.pi * freq * t) + 0.2 * np.sin(2 * np.pi * 2 * freq * t)
        parts.append(tone * envelope(len(t), 0.004, 0.008))
        parts.append(np.zeros(int(SR * 0.01)))
    n = int(SR * 0.06)
    noise = rng.standard_normal(n)
    # crude band-pass: difference of two moving averages keeps roughly 1-4 kHz
    noise = np.convolve(noise, np.ones(5) / 5, "same") - np.convolve(noise, np.ones(40) / 40, "same")
    parts.append(0.5 * noise / np.max(np.abs(noise)) * envelope(n, 0.003, 0.04))
    return np.concatenate(parts)


if __name__ == "__main__":
    write(os.path.join(OUT, "vo_beep.wav"), radio_beep())
