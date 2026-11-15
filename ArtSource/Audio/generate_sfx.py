"""Generates the Pit Stop VR sounds that no CC0 pack had (original work, see ASSETS.md).

Run:  py ArtSource/Audio/generate_sfx.py
Writes mono 16-bit 44.1 kHz WAVs into Assets/Audio/SFX/ and Assets/Audio/Ambience/.
Loops are seamless: tonal parts use whole cycles per loop and noisy parts are crossfaded end-into-start.
Fixed random seeds, so re-running gives the same files.
Only some:  py ArtSource/Audio/generate_sfx.py rain_loop   (function names as arguments).
"""
import os
import sys
import wave

import numpy as np

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SFX = os.path.join(ROOT, "Assets", "Audio", "SFX")
AMB = os.path.join(ROOT, "Assets", "Audio", "Ambience")


def t_axis(seconds):
    return np.arange(int(SR * seconds)) / SR


def write(path, x, peak=0.9):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(f"{os.path.relpath(path, ROOT)}  {len(x) / SR:.2f} s")


def lowpass(x, cutoff):
    """One-pole low-pass (simple, enough for shaping noise)."""
    a = np.exp(-2 * np.pi * cutoff / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def loop_crossfade(x, fade_seconds, equal_power=False):
    """Make x loop seamlessly: the extra tail (fade length) is crossfaded into the start.
    equal_power: for pure noise (uncorrelated ends), keeps the loudness level through the fade."""
    n = int(SR * fade_seconds)
    body, tail = x[:-n].copy(), x[-n:]
    ramp = np.linspace(0, 1, n)
    if equal_power:
        body[:n] = body[:n] * np.sqrt(ramp) + tail * np.sqrt(1 - ramp)
    else:
        body[:n] = body[:n] * ramp + tail * (1 - ramp)
    return body


def harmonics(t, f0, amps, phase_wobble=None):
    phase = 2 * np.pi * f0 * t
    if phase_wobble is not None:
        phase = phase + phase_wobble
    return sum(a * np.sin((k + 1) * phase) for k, a in enumerate(amps))


def wheel_gun_whine_loop():
    """Air impact wrench running: motor whine + air hiss + hammer rattle (~24 Hz). 1.0 s loop."""
    rng = np.random.default_rng(1)
    loop = 1.0
    t = t_axis(loop + 0.1)
    whine = harmonics(t, 180, [0.5, 0.35, 0.2, 0.25, 0.1, 0.08]) + 0.25 * np.sin(2 * np.pi * 2400 * t)
    hammer = (np.sin(2 * np.pi * 24 * t) > 0.6).astype(float)            # hammer blows
    hammer = lowpass(hammer, 300) * (0.6 + 0.4 * np.sin(2 * np.pi * 3100 * t))
    hiss = highpass(rng.standard_normal(len(t)), 2500) * 0.25
    x = whine * (0.8 + 0.2 * np.sin(2 * np.pi * 24 * t)) + hammer * 0.9 + hiss
    write(os.path.join(SFX, "gun_whine_loop.wav"), loop_crossfade(x, 0.1), peak=0.7)


def wheel_gun_brrap():
    """The nut running home: fast hammer blows speeding up, then a hard clack. 0.4 s."""
    rng = np.random.default_rng(2)
    t = t_axis(0.4)
    x = np.zeros_like(t)
    hit_times = np.cumsum(np.linspace(0.028, 0.016, 14))
    for i, ht in enumerate(hit_times):
        n0 = int(ht * SR)
        if n0 >= len(t):
            break
        d = t[n0:] - t[n0]
        ring = np.exp(-d * 120) * (np.sin(2 * np.pi * 2900 * d) + 0.6 * np.sin(2 * np.pi * 4700 * d))
        click = np.exp(-d * 600) * rng.standard_normal(len(d))
        x[n0:] += (0.5 + 0.5 * i / 14) * (ring + click)
    n0 = int((hit_times[-1] + 0.03) * SR)                                 # final clack
    d = t[n0:] - t[n0]
    x[n0:] += 1.6 * np.exp(-d * 60) * (np.sin(2 * np.pi * 1800 * d) + 0.5 * rng.standard_normal(len(d)) * np.exp(-d * 300))
    x *= np.minimum(1, (len(t) - np.arange(len(t))) / (0.03 * SR))         # fade the very end
    write(os.path.join(SFX, "gun_brrap.wav"), x)


def engine_limiter_loop():
    """F1 car on the pit-lane limiter: buzzy ~110 Hz firing note with the limiter's 10 Hz stutter. 1.0 s loop."""
    rng = np.random.default_rng(3)
    loop = 1.0
    t = t_axis(loop)
    f0 = 110                                                              # whole cycles per second -> seamless
    wobble = 0.15 * np.sin(2 * np.pi * 2 * t)                            # small pitch wobble (whole cycles)
    amps = [1.0, 0.8, 0.65, 0.5, 0.45, 0.35, 0.3, 0.22, 0.18, 0.12, 0.1, 0.08]
    tone = harmonics(t, f0, amps, wobble)
    # Limiter cutting in and out 10 times a second, each cut slightly different (seeded), pops on the cuts.
    cut = np.ones_like(t)
    for k in range(10):
        start = k / 10 + rng.uniform(0.055, 0.07)
        length = rng.uniform(0.015, 0.025)
        idx = (t >= start) & (t < start + length)
        cut[idx] = 0.25
    cut = lowpass(np.concatenate([cut, cut]), 120)[len(t):]               # smooth, wraps around
    pops = np.zeros_like(t)
    for k in range(10):
        n0 = int((k / 10 + 0.06) * SR)
        d = np.arange(len(t) - n0) / SR
        pops[n0:] += 0.5 * np.exp(-d * 200) * np.sin(2 * np.pi * 300 * d)
    x = np.tanh(1.8 * tone * cut) + pops
    write(os.path.join(SFX, "engine_limiter_loop.wav"), x, peak=0.8)


def jack_rattle_loop():
    """Trolley jack rolled across concrete: caster rumble + loose metal ticks. 1.0 s loop."""
    rng = np.random.default_rng(4)
    loop = 1.0
    t = t_axis(loop + 0.15)
    rumble = lowpass(rng.standard_normal(len(t)), 180) * 2.5
    ticks = np.zeros_like(t)
    for ht in rng.uniform(0, loop + 0.1, 26):
        n0 = int(ht * SR)
        d = t[n0:] - t[n0]
        f = rng.uniform(1800, 3800)
        ticks[n0:] += rng.uniform(0.2, 0.6) * np.exp(-d * 90) * np.sin(2 * np.pi * f * d)
    x = rumble + ticks
    write(os.path.join(SFX, "jack_rattle_loop.wav"), loop_crossfade(x, 0.15), peak=0.7)


def track_distant_loop():
    """Distant track: low wind/road roar plus cars passing far away (Doppler-ish pitch sweep). 16 s loop."""
    rng = np.random.default_rng(5)
    loop = 16.0
    t = t_axis(loop + 1.0)
    bed = lowpass(rng.standard_normal(len(t)), 250) * 3.0
    passes = np.zeros_like(t)
    for start in (0.8, 5.5, 9.0, 13.2):
        dur = 3.2
        idx = (t >= start) & (t < start + dur)
        u = (t[idx] - start) / dur                                         # 0..1 across the pass
        freq = 260 * (1.12 - 0.24 * u)                                      # drops as the car goes by
        phase = 2 * np.pi * np.cumsum(freq) / SR
        env = np.exp(-((u - 0.45) / 0.22) ** 2)
        passes[idx] += env * (np.sin(phase) + 0.5 * np.sin(2 * phase) + 0.3 * np.sin(3 * phase))
    x = bed + lowpass(passes, 900) * 1.5
    write(os.path.join(AMB, "track_distant_loop.wav"), loop_crossfade(x, 1.0), peak=0.6)


def rain_loop():
    """Steady rain on asphalt and a roof: soft hiss + low patter that swells slowly + sparse drop ticks. 7 s loop."""
    rng = np.random.default_rng(6)
    loop, fade = 7.0, 0.5
    t = t_axis(loop + fade)
    n = len(t)
    hiss = lowpass(highpass(rng.standard_normal(n), 900), 5000)             # the "shhh"
    patter = lowpass(highpass(rng.standard_normal(n), 150), 700)            # body: rain on the roof / ground
    swell = 1 + 0.18 * np.sin(2 * np.pi * t / 3.5) + 0.10 * np.sin(2 * np.pi * t / 1.75 + 1.3)
    ticks = np.zeros(n)                                                      # single drops close by
    for ht in rng.uniform(0, loop + fade - 0.05, 190):
        n0 = int(ht * SR)
        m = min(n - n0, int(0.03 * SR))
        d = np.arange(m) / SR
        f = rng.uniform(1500, 4200)
        ticks[n0:n0 + m] += rng.uniform(0.15, 1.0) ** 2 * np.exp(-d * rng.uniform(220, 500)) * np.sin(2 * np.pi * f * d)
    ticks = lowpass(ticks, 3500)
    x = hiss / np.std(hiss) + 0.9 * swell * patter / np.std(patter) + 0.5 * ticks / (np.std(ticks) + 1e-9)
    write(os.path.join(AMB, "rain_loop.wav"), loop_crossfade(x, fade, equal_power=True), peak=0.6)


ALL = [wheel_gun_whine_loop, wheel_gun_brrap, engine_limiter_loop, jack_rattle_loop, track_distant_loop, rain_loop]

if __name__ == "__main__":
    wanted = sys.argv[1:]
    for make in ALL:
        if not wanted or make.__name__ in wanted:
            make()
