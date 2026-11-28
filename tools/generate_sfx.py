#!/usr/bin/env python3
"""Offline SFX synthesizer for Incremental Explosions (Wonka Edition).

Generates all 51 crisp, musical, Wonka-themed mono 22050 Hz 16-bit PCM .wav files
enumerated in docs/plan_popups_y_sonidos.md §3.1 under
ProyectoIntegrador/Assets/Resources/Audio/SFX/ using Python 3 stdlib only.
"""

import math
import os
import random
import struct
import wave

SAMPLE_RATE = 22050
TWO_PI = 2.0 * math.pi
PEAK_CEILING = 0.90  # Strict safety headroom (target <= 0.92)


def clamp(v, lo=-1.0, hi=1.0):
    return lo if v < lo else (hi if v > hi else v)


def soft_clip(samples, drive=1.0):
    if drive == 1.0:
        return [math.tanh(s) for s in samples]
    inv = 1.0 / math.tanh(drive)
    return [math.tanh(s * drive) * inv for s in samples]


def normalize_peak(samples, target_peak=0.88):
    peak = max((abs(s) for s in samples), default=0.0)
    if peak < 1e-9:
        return samples
    scale = min(target_peak, PEAK_CEILING) / peak
    return [s * scale for s in samples]


def apply_fade(samples, fade_in_ms=2.0, fade_out_ms=8.0):
    n = len(samples)
    out = list(samples)
    fi = min(n, int(SAMPLE_RATE * fade_in_ms / 1000.0))
    fo = min(n, int(SAMPLE_RATE * fade_out_ms / 1000.0))
    for i in range(fi):
        out[i] *= i / float(max(1, fi))
    for i in range(fo):
        idx = n - 1 - i
        out[idx] *= i / float(max(1, fo))
    return out


def mix_into(dest, src, offset_sec=0.0, gain=1.0):
    start = int(offset_sec * SAMPLE_RATE)
    end = start + len(src)
    if end > len(dest):
        dest.extend([0.0] * (end - len(dest)))
    for i, s in enumerate(src):
        idx = start + i
        if idx >= 0:
            dest[idx] += s * gain


def one_pole_lowpass(samples, cutoff_hz):
    rc = 1.0 / (TWO_PI * max(20.0, cutoff_hz))
    dt = 1.0 / SAMPLE_RATE
    alpha = dt / (rc + dt)
    out = [0.0] * len(samples)
    prev = 0.0
    for i, x in enumerate(samples):
        prev = prev + alpha * (x - prev)
        out[i] = prev
    return out


def one_pole_highpass(samples, cutoff_hz):
    rc = 1.0 / (TWO_PI * max(20.0, cutoff_hz))
    dt = 1.0 / SAMPLE_RATE
    alpha = rc / (rc + dt)
    out = [0.0] * len(samples)
    prev_y = 0.0
    prev_x = 0.0
    for i, x in enumerate(samples):
        y = alpha * (prev_y + x - prev_x)
        out[i] = y
        prev_y = y
        prev_x = x
    return out


def bandpass_noise(duration, low_hz, high_hz, rng, env_fn=None):
    n = int(duration * SAMPLE_RATE)
    raw = [rng.uniform(-1.0, 1.0) for _ in range(n)]
    shaped = one_pole_highpass(one_pole_lowpass(raw, high_hz), low_hz)
    if env_fn is not None:
        shaped = [s * env_fn(i / SAMPLE_RATE, duration) for i, s in enumerate(shaped)]
    return shaped


def sine_sweep(duration, f0, f1, exp_decay=6.0, curve="exp"):
    n = int(duration * SAMPLE_RATE)
    out = [0.0] * n
    phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        u = t / duration
        if curve == "exp":
            freq = f0 * ((f1 / f0) ** u)
        else:
            freq = f0 + (f1 - f0) * u
        phase += TWO_PI * freq / SAMPLE_RATE
        env = math.exp(-exp_decay * u)
        out[i] = math.sin(phase) * env
    return out


def fm_bell(duration, freq, mod_ratio=2.756, mod_index=1.8, decay=5.5, brightness=0.35):
    """Crisp crystalline celesta/glockenspiel FM bell."""
    n = int(duration * SAMPLE_RATE)
    out = [0.0] * n
    dt = 1.0 / SAMPLE_RATE
    for i in range(n):
        t = i * dt
        u = t / duration
        attack = min(1.0, t / 0.003)
        env = attack * math.exp(-decay * u)
        mod_env = math.exp(-(decay * 1.9) * u)
        mod = math.sin(TWO_PI * freq * mod_ratio * t) * mod_index * mod_env
        carrier = math.sin(TWO_PI * freq * t + mod)
        overtone = brightness * math.sin(TWO_PI * freq * 2.0 * t) * math.exp(-(decay * 1.4) * u)
        sparkle = (brightness * 0.45) * math.sin(TWO_PI * freq * 3.0 * t) * math.exp(-(decay * 2.2) * u)
        out[i] = (carrier + overtone + sparkle) * env
    return out


def warm_brass(duration, freq_start, freq_end=None, vibrato_hz=0.0, vibrato_depth=0.0, decay=2.2):
    """Playful theatrical tuba/bassoon/brass harmonic tone."""
    if freq_end is None:
        freq_end = freq_start
    n = int(duration * SAMPLE_RATE)
    out = [0.0] * n
    phase = 0.0
    harmonics = [(1, 1.0), (2, 0.62), (3, 0.42), (4, 0.24), (5, 0.14), (6, 0.07)]
    for i in range(n):
        t = i / SAMPLE_RATE
        u = t / duration
        freq = freq_start + (freq_end - freq_start) * u
        if vibrato_hz > 0.0:
            freq *= 1.0 + vibrato_depth * math.sin(TWO_PI * vibrato_hz * t)
        phase += TWO_PI * freq / SAMPLE_RATE
        attack = min(1.0, t / 0.015)
        release = min(1.0, (duration - t) / 0.035)
        env = attack * release * math.exp(-decay * u * 0.6)
        s = 0.0
        for h, amp in harmonics:
            # Higher harmonics mellow slightly over time
            h_env = amp * (1.0 - 0.35 * u * (h / 6.0))
            s += h_env * math.sin(phase * h)
        out[i] = s * env * 0.48
    return out


def wood_clack(duration, freq, rng):
    """Hollow wooden toy / candy mallet strike."""
    n = int(duration * SAMPLE_RATE)
    out = [0.0] * n
    for i in range(n):
        t = i / SAMPLE_RATE
        u = t / duration
        attack = min(1.0, t / 0.0015)
        env = attack * math.exp(-16.0 * u)
        tone = (
            math.sin(TWO_PI * freq * t)
            + 0.45 * math.sin(TWO_PI * freq * 2.58 * t) * math.exp(-24.0 * u)
            + 0.22 * math.sin(TWO_PI * freq * 4.15 * t) * math.exp(-32.0 * u)
        )
        out[i] = tone * env
    click = bandpass_noise(min(0.018, duration), 900.0, 3200.0, rng, lambda t, d: math.exp(-10.0 * t / d))
    mix_into(out, click, 0.0, 0.45)
    return out


# ---------------------------------------------------------------------------
# SFX Category Generators
# ---------------------------------------------------------------------------

def gen_explosion(variant):
    rng = random.Random(1000 + variant * 37)
    pitch_mul = [1.00, 0.93, 1.07, 0.96][variant]
    dur = [0.36, 0.39, 0.34, 0.38][variant]
    buf = [0.0] * int(dur * SAMPLE_RATE)

    # Warm punchy sub-sweep (130 -> 38 Hz)
    sub = sine_sweep(dur * 0.85, 132.0 * pitch_mul, 36.0 * pitch_mul, exp_decay=5.2)
    mix_into(buf, sub, 0.0, 0.95)

    # Secondary harmonic body for punch on small WebGL speakers
    mid = sine_sweep(dur * 0.55, 240.0 * pitch_mul, 72.0 * pitch_mul, exp_decay=7.5)
    mix_into(buf, mid, 0.0, 0.42)

    # Caramelized lowpass noise roar
    cutoff = [1350.0, 1150.0, 1550.0, 1250.0][variant]
    noise = bandpass_noise(dur, 110.0, cutoff, rng, lambda t, d: min(1.0, t / 0.004) * math.exp(-6.2 * t / d))
    mix_into(buf, noise, 0.0, 0.72)

    # Brief transient snap
    snap = bandpass_noise(0.025, 1400.0, 4200.0, rng, lambda t, d: math.exp(-9.0 * t / d))
    mix_into(buf, snap, 0.0, 0.45)

    buf = soft_clip(buf, drive=1.45)
    return normalize_peak(apply_fade(buf, 1.5, 18.0), 0.88)


def gen_crit_impact(variant):
    rng = random.Random(2000 + variant * 53)
    # Bright crystalline Wonka chords (C6-E6-G6-B6 / D6-F#6-A6-C#7 / E6-G#6-B6-D#7)
    chords = [
        [1046.50, 1318.51, 1567.98, 2093.00],
        [1174.66, 1479.98, 1760.00, 2349.32],
        [1108.73, 1396.91, 1661.22, 2217.46],
    ]
    chord = chords[variant]
    dur = 0.52
    buf = [0.0] * int(dur * SAMPLE_RATE)

    # Tight punchy sub-thump
    thump = sine_sweep(0.18, 165.0 + variant * 10.0, 44.0, exp_decay=6.5)
    mix_into(buf, thump, 0.0, 0.92)

    # Crisp impact snap
    snap = bandpass_noise(0.032, 1800.0, 5800.0, rng, lambda t, d: math.exp(-8.0 * t / d))
    mix_into(buf, snap, 0.0, 0.50)

    # Sparkling crystalline Wonka bell chord with rapid 14ms shimmer arpeggio
    for idx, freq in enumerate(chord):
        bell = fm_bell(dur - idx * 0.014, freq, mod_ratio=2.0, mod_index=1.6, decay=4.8, brightness=0.45)
        mix_into(buf, bell, idx * 0.014, 0.42 if idx < 3 else 0.34)

    # High diamond glisten overtone
    shimmer = fm_bell(0.32, chord[3] * 1.5, mod_ratio=3.0, mod_index=0.9, decay=6.5, brightness=0.3)
    mix_into(buf, shimmer, 0.045, 0.22)

    buf = soft_clip(buf, drive=1.25)
    return normalize_peak(apply_fade(buf, 1.0, 20.0), 0.90)


def gen_enemy_basic(variant):
    # Sweet candy bubble pop
    base = 250.0 if variant == 0 else 290.0
    top = 780.0 if variant == 0 else 860.0
    dur = 0.17
    buf = [0.0] * int(dur * SAMPLE_RATE)
    pop = sine_sweep(0.11, base, top, exp_decay=5.0, curve="exp")
    mix_into(buf, pop, 0.0, 0.90)
    bloop = fm_bell(0.10, top * 1.25, mod_ratio=2.0, mod_index=0.5, decay=9.0, brightness=0.2)
    mix_into(buf, bloop, 0.055, 0.40)
    return normalize_peak(apply_fade(buf, 1.5, 10.0), 0.85)


def gen_enemy_evasive(variant):
    # Quick elastic zip-squeak pop
    rng = random.Random(3100 + variant)
    f0 = 420.0 if variant == 0 else 480.0
    f1 = 1620.0 if variant == 0 else 1780.0
    dur = 0.20
    buf = [0.0] * int(dur * SAMPLE_RATE)
    zip_tone = sine_sweep(0.12, f0, f1, exp_decay=3.5, curve="exp")
    mix_into(buf, zip_tone, 0.0, 0.78)
    bounce = sine_sweep(0.08, f1 * 0.85, f0 * 1.3, exp_decay=6.5, curve="exp")
    mix_into(buf, bounce, 0.095, 0.52)
    air = bandpass_noise(0.09, 1500.0, 4800.0, rng, lambda t, d: math.sin(math.pi * t / d))
    mix_into(buf, air, 0.01, 0.22)
    return normalize_peak(apply_fade(buf, 1.5, 10.0), 0.84)


def gen_enemy_greedy(variant):
    # Deep gulp-pop + loose coin clink
    dur = 0.30
    buf = [0.0] * int(dur * SAMPLE_RATE)
    base = 270.0 if variant == 0 else 245.0
    gulp1 = sine_sweep(0.09, base, base * 0.48, exp_decay=4.5)
    gulp2 = sine_sweep(0.08, base * 0.55, base * 1.25, exp_decay=5.5)
    mix_into(buf, gulp1, 0.0, 0.82)
    mix_into(buf, gulp2, 0.065, 0.65)
    c1 = fm_bell(0.14, 2093.0 if variant == 0 else 2349.3, mod_ratio=2.4, mod_index=1.1, decay=8.0, brightness=0.3)
    c2 = fm_bell(0.13, 2637.0 if variant == 0 else 2793.8, mod_ratio=2.4, mod_index=1.1, decay=8.5, brightness=0.3)
    mix_into(buf, c1, 0.11, 0.45)
    mix_into(buf, c2, 0.155, 0.38)
    return normalize_peak(apply_fade(buf, 1.5, 12.0), 0.86)


def gen_enemy_tank(variant):
    # Heavy metallic armor crunch
    rng = random.Random(3300 + variant * 19)
    dur = 0.34
    buf = [0.0] * int(dur * SAMPLE_RATE)
    mul = 1.0 if variant == 0 else 0.91
    thud = sine_sweep(0.24, 118.0 * mul, 38.0 * mul, exp_decay=4.8)
    mix_into(buf, thud, 0.0, 0.95)
    # Metallic clang partials
    for ratio, gain in [(1.0, 0.42), (1.58, 0.34), (2.41, 0.26), (3.37, 0.18)]:
        clang = fm_bell(0.26, 290.0 * mul * ratio, mod_ratio=1.73, mod_index=2.2, decay=6.5, brightness=0.25)
        mix_into(buf, clang, 0.0, gain)
    crunch = bandpass_noise(0.18, 450.0, 2600.0, rng, lambda t, d: math.exp(-7.5 * t / d))
    mix_into(buf, crunch, 0.015, 0.62)
    buf = soft_clip(buf, drive=1.5)
    return normalize_peak(apply_fade(buf, 1.5, 16.0), 0.88)


def gen_enemy_ghost(variant):
    # Ethereal shimmer-poof fade with vibrato
    rng = random.Random(3400 + variant * 29)
    dur = 0.42
    n = int(dur * SAMPLE_RATE)
    buf = [0.0] * n
    f_start = 740.0 if variant == 0 else 830.0
    f_end = 360.0 if variant == 0 else 410.0
    phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        u = t / dur
        vib = 1.0 + 0.045 * math.sin(TWO_PI * 7.5 * t)
        freq = (f_start * ((f_end / f_start) ** u)) * vib
        phase += TWO_PI * freq / SAMPLE_RATE
        env = min(1.0, t / 0.03) * math.exp(-4.0 * u)
        buf[i] = (math.sin(phase) + 0.35 * math.sin(phase * 2.0) * (1.0 - u)) * env * 0.72
    poof = bandpass_noise(0.32, 900.0, 3200.0, rng, lambda t, d: min(1.0, t / 0.025) * math.exp(-5.0 * t / d))
    mix_into(buf, poof, 0.0, 0.38)
    return normalize_peak(apply_fade(buf, 4.0, 25.0), 0.82)


def gen_enemy_fast(variant):
    # High-pitched whistle-zip pop
    dur = 0.21
    buf = [0.0] * int(dur * SAMPLE_RATE)
    f0 = 2350.0 if variant == 0 else 2620.0
    f1 = 480.0 if variant == 0 else 540.0
    whistle = sine_sweep(0.16, f0, f1, exp_decay=3.6, curve="exp")
    mix_into(buf, whistle, 0.0, 0.78)
    harm = sine_sweep(0.13, f0 * 1.5, f1 * 1.5, exp_decay=5.0, curve="exp")
    mix_into(buf, harm, 0.0, 0.25)
    pop = sine_sweep(0.05, 320.0, 740.0, exp_decay=8.0)
    mix_into(buf, pop, 0.135, 0.55)
    return normalize_peak(apply_fade(buf, 1.5, 10.0), 0.83)


def gen_enemy_mimic(variant):
    # Hollow wooden toy double-clack
    rng = random.Random(3600 + variant * 41)
    dur = 0.24
    buf = [0.0] * int(dur * SAMPLE_RATE)
    f1 = 710.0 if variant == 0 else 770.0
    f2 = 530.0 if variant == 0 else 590.0
    mix_into(buf, wood_clack(0.10, f1, rng), 0.0, 0.90)
    mix_into(buf, wood_clack(0.12, f2, rng), 0.072, 0.82)
    return normalize_peak(apply_fade(buf, 1.0, 10.0), 0.86)


def gen_enemy_immolator(variant):
    # Sizzling fuse hiss + hot pop
    rng = random.Random(3700 + variant * 43)
    dur = 0.30
    buf = [0.0] * int(dur * SAMPLE_RATE)
    hiss = bandpass_noise(0.18, 2200.0, 6800.0, rng, lambda t, d: (0.4 + 0.6 * (t / d)) * math.exp(-2.2 * t / d))
    mix_into(buf, hiss, 0.0, 0.55)
    # Crackle impulses during fuse
    for k in range(5):
        cr = bandpass_noise(0.012, 3000.0, 7200.0, rng, lambda t, d: math.exp(-10.0 * t / d))
        mix_into(buf, cr, 0.02 + k * 0.028, 0.38)
    # Hot pop at end of fuse
    f0 = 195.0 if variant == 0 else 220.0
    pop = sine_sweep(0.14, f0, 52.0, exp_decay=6.0)
    mix_into(buf, pop, 0.12, 0.92)
    puff = bandpass_noise(0.13, 300.0, 2200.0, rng, lambda t, d: math.exp(-7.0 * t / d))
    mix_into(buf, puff, 0.12, 0.60)
    buf = soft_clip(buf, drive=1.35)
    return normalize_peak(apply_fade(buf, 2.0, 14.0), 0.87)


def gen_enemy_toothdecay(variant):
    # Brittle hard-candy crack/crunch
    rng = random.Random(3800 + variant * 47)
    dur = 0.24
    buf = [0.0] * int(dur * SAMPLE_RATE)
    offsets = [0.0, 0.032, 0.068, 0.105] if variant == 0 else [0.0, 0.026, 0.062, 0.095]
    gains = [0.95, 0.72, 0.60, 0.42]
    for off, g in zip(offsets, gains):
        crack = bandpass_noise(0.045, 1600.0, 6600.0, rng, lambda t, d: math.exp(-11.0 * t / d))
        mix_into(buf, crack, off, g)
        shard = wood_clack(0.04, rng.uniform(1100.0, 1900.0), rng)
        mix_into(buf, shard, off, g * 0.55)
    buf = soft_clip(buf, drive=1.3)
    return normalize_peak(apply_fade(buf, 1.0, 10.0), 0.86)


def gen_enemy_teleporter(variant):
    # FM portal warp-bloop
    dur = 0.30
    n = int(dur * SAMPLE_RATE)
    buf = [0.0] * n
    c0 = 960.0 if variant == 0 else 1080.0
    c1 = 240.0 if variant == 0 else 280.0
    m0 = 18.0 if variant == 0 else 24.0
    m1 = 6.0
    c_phase = 0.0
    m_phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        u = t / dur
        c_freq = c0 * ((c1 / c0) ** u)
        m_freq = m0 + (m1 - m0) * u
        m_phase += TWO_PI * m_freq / SAMPLE_RATE
        c_phase += TWO_PI * (c_freq * (1.0 + 0.28 * math.sin(m_phase))) / SAMPLE_RATE
        env = min(1.0, t / 0.01) * math.exp(-3.8 * u)
        buf[i] = (math.sin(c_phase) + 0.30 * math.sin(c_phase * 2.0)) * env * 0.75
    return normalize_peak(apply_fade(buf, 2.0, 16.0), 0.85)


def gen_immolator_detonate(variant):
    # Wide fiery detonation boom (deeper & wider than standard cross explosion)
    rng = random.Random(4000 + variant * 61)
    mul = 1.0 if variant == 0 else 0.92
    dur = 0.58
    buf = [0.0] * int(dur * SAMPLE_RATE)
    sub = sine_sweep(0.50, 115.0 * mul, 27.0 * mul, exp_decay=3.8)
    mix_into(buf, sub, 0.0, 1.0)
    body = sine_sweep(0.32, 210.0 * mul, 54.0 * mul, exp_decay=5.2)
    mix_into(buf, body, 0.0, 0.55)
    roar = bandpass_noise(dur, 85.0, 1600.0, rng, lambda t, d: min(1.0, t / 0.01) * math.exp(-4.2 * t / d))
    mix_into(buf, roar, 0.0, 0.85)
    fire = bandpass_noise(0.42, 1600.0, 5200.0, rng, lambda t, d: math.exp(-5.5 * t / d))
    mix_into(buf, fire, 0.015, 0.42)
    buf = soft_clip(buf, drive=1.65)
    return normalize_peak(apply_fade(buf, 1.5, 25.0), 0.90)


def gen_coin_bronze(variant):
    # Crisp short clink (B5 -> E6 with subtle pitch variation)
    shift = [1.0, 1.03, 0.97][variant]
    dur = 0.19
    buf = [0.0] * int(dur * SAMPLE_RATE)
    mix_into(buf, fm_bell(0.10, 987.77 * shift, mod_ratio=2.0, mod_index=0.9, decay=7.5, brightness=0.25), 0.0, 0.75)
    mix_into(buf, fm_bell(0.14, 1318.51 * shift, mod_ratio=2.0, mod_index=0.8, decay=6.5, brightness=0.30), 0.042, 0.85)
    return normalize_peak(apply_fade(buf, 1.0, 10.0), 0.84)


def gen_coin_silver(variant):
    # Brighter twin chimes (D6 -> G6)
    shift = [1.0, 1.025, 0.975][variant]
    dur = 0.25
    buf = [0.0] * int(dur * SAMPLE_RATE)
    mix_into(buf, fm_bell(0.14, 1174.66 * shift, mod_ratio=2.0, mod_index=1.1, decay=6.0, brightness=0.38), 0.0, 0.78)
    mix_into(buf, fm_bell(0.19, 1567.98 * shift, mod_ratio=2.0, mod_index=1.0, decay=5.2, brightness=0.42), 0.052, 0.90)
    return normalize_peak(apply_fade(buf, 1.0, 12.0), 0.86)


def gen_coin_gold(variant):
    # Rich 3-note golden arpeggio + sparkle
    arps = [
        [1046.50, 1318.51, 1567.98, 2093.00],  # C6 E6 G6 C7
        [1174.66, 1479.98, 1760.00, 2349.32],  # D6 F#6 A6 D7
        [987.77, 1244.51, 1479.98, 1975.53],   # B5 D#6 F#6 B6
    ]
    notes = arps[variant]
    dur = 0.40
    buf = [0.0] * int(dur * SAMPLE_RATE)
    for i, f in enumerate(notes):
        off = i * 0.048
        mix_into(buf, fm_bell(dur - off, f, mod_ratio=2.0, mod_index=1.15, decay=4.6, brightness=0.45), off, 0.62 if i < 3 else 0.48)
    return normalize_peak(apply_fade(buf, 1.0, 18.0), 0.88)


def gen_coin_ticket(variant):
    # Magical 6-note celesta/harp glissando fanfare
    scales = [
        [523.25, 659.25, 783.99, 987.77, 1174.66, 1567.98, 2093.00],  # Cmaj9 -> C7
        [587.33, 739.99, 880.00, 1108.73, 1318.51, 1760.00, 2349.32], # Dmaj9 -> D7
    ]
    notes = scales[variant]
    dur = 0.82
    buf = [0.0] * int(dur * SAMPLE_RATE)
    for i, f in enumerate(notes):
        off = i * 0.055
        note_dur = dur - off
        gain = 0.50 + 0.04 * i
        mix_into(buf, fm_bell(note_dur, f, mod_ratio=2.0, mod_index=1.2, decay=3.6, brightness=0.50), off, gain)
        # Subtle octave celesta sparkle on final 3 notes
        if i >= 4:
            mix_into(buf, fm_bell(note_dur * 0.85, f * 2.0, mod_ratio=3.0, mod_index=0.6, decay=5.5, brightness=0.25), off + 0.012, 0.22)
    return normalize_peak(apply_fade(buf, 1.5, 30.0), 0.90)


def gen_coin_destroyed(variant):
    # Muted metallic shatter/munch
    rng = random.Random(5100 + variant * 23)
    dur = 0.25
    buf = [0.0] * int(dur * SAMPLE_RATE)
    mul = 1.0 if variant == 0 else 0.92
    for idx, (f0, f1) in enumerate([(820.0, 420.0), (1140.0, 610.0), (520.0, 260.0)]):
        s = sine_sweep(0.16, f0 * mul, f1 * mul, exp_decay=6.5)
        mix_into(buf, s, idx * 0.022, 0.45 - idx * 0.08)
    munch = bandpass_noise(0.15, 700.0, 2800.0, rng, lambda t, d: math.exp(-8.0 * t / d))
    mix_into(buf, munch, 0.01, 0.55)
    buf = one_pole_lowpass(buf, 2200.0)
    return normalize_peak(apply_fade(buf, 1.5, 14.0), 0.84)


def gen_store_buy(variant):
    # Wonka brass cash-register ding + confirming triad
    rng = random.Random(6000 + variant * 17)
    dur = 0.45
    buf = [0.0] * int(dur * SAMPLE_RATE)
    # Mechanical drawer click
    mix_into(buf, wood_clack(0.035, 1150.0, rng), 0.0, 0.55)
    mix_into(buf, wood_clack(0.035, 1450.0, rng), 0.038, 0.45)
    # Brass register bell ding
    shift = 1.0 if variant == 0 else 1.05946  # semitone lift on variant 2
    mix_into(buf, fm_bell(0.36, 1318.51 * shift, mod_ratio=2.76, mod_index=1.4, decay=4.5, brightness=0.45), 0.068, 0.78)
    mix_into(buf, fm_bell(0.34, 1567.98 * shift, mod_ratio=2.0, mod_index=0.9, decay=4.8, brightness=0.40), 0.095, 0.62)
    mix_into(buf, fm_bell(0.32, 1975.53 * shift, mod_ratio=2.0, mod_index=0.7, decay=5.2, brightness=0.35), 0.12, 0.48)
    return normalize_peak(apply_fade(buf, 1.0, 20.0), 0.88)


def gen_tax_paid():
    # Firm mechanical stamp thud + relieved major triad chime
    rng = random.Random(7001)
    dur = 0.52
    buf = [0.0] * int(dur * SAMPLE_RATE)
    # Stamp thud
    mix_into(buf, sine_sweep(0.11, 145.0, 48.0, exp_decay=7.0), 0.0, 0.90)
    mix_into(buf, bandpass_noise(0.045, 500.0, 2400.0, rng, lambda t, d: math.exp(-9.0 * t / d)), 0.0, 0.50)
    # Relieved major triad (C5-E5-G5-C6)
    for i, f in enumerate([523.25, 659.25, 783.99, 1046.50]):
        off = 0.115 + i * 0.042
        mix_into(buf, fm_bell(dur - off, f, mod_ratio=2.0, mod_index=0.8, decay=4.2, brightness=0.35), off, 0.52)
    return normalize_peak(apply_fade(buf, 1.0, 22.0), 0.88)


def gen_trivia_correct():
    # Upbeat 4-note glockenspiel win fanfare (C6 - E6 - G6 - C7)
    dur = 0.62
    buf = [0.0] * int(dur * SAMPLE_RATE)
    notes = [(0.00, 1046.50, 0.18), (0.09, 1318.51, 0.18), (0.18, 1567.98, 0.20), (0.28, 2093.00, 0.34)]
    for off, f, ndur in notes:
        mix_into(buf, fm_bell(ndur, f, mod_ratio=2.0, mod_index=1.1, decay=4.0, brightness=0.45), off, 0.72)
    # Soft warm harmony under final note
    mix_into(buf, fm_bell(0.32, 1318.51, mod_ratio=2.0, mod_index=0.6, decay=4.5, brightness=0.30), 0.28, 0.35)
    mix_into(buf, fm_bell(0.32, 1567.98, mod_ratio=2.0, mod_index=0.6, decay=4.5, brightness=0.30), 0.28, 0.35)
    return normalize_peak(apply_fade(buf, 1.0, 25.0), 0.88)


def gen_trivia_wrong():
    # Playful 2-note descending bassoon buzzer (G3 -> Eb3 with slight droop)
    dur = 0.48
    buf = [0.0] * int(dur * SAMPLE_RATE)
    mix_into(buf, warm_brass(0.19, 196.00, 190.00, vibrato_hz=5.0, vibrato_depth=0.012, decay=2.0), 0.00, 0.85)
    mix_into(buf, warm_brass(0.29, 155.56, 144.00, vibrato_hz=6.0, vibrato_depth=0.020, decay=2.2), 0.175, 0.90)
    return normalize_peak(apply_fade(buf, 2.0, 20.0), 0.86)


def gen_gameover_bankrupt():
    # Whimsical 4-note descending tuba/trombone fail jingle (Bb2 -> A2 -> Ab2 -> G2 slide)
    dur = 1.18
    buf = [0.0] * int(dur * SAMPLE_RATE)
    seq = [
        (0.00, 0.22, 116.54, 115.00, 0.0, 0.0),
        (0.23, 0.22, 110.00, 108.50, 0.0, 0.0),
        (0.46, 0.22, 103.83, 102.00, 0.0, 0.0),
        (0.69, 0.48, 98.00, 89.50, 5.5, 0.022),
    ]
    for off, ndur, f0, f1, vib_hz, vib_d in seq:
        mix_into(buf, warm_brass(ndur, f0, f1, vibrato_hz=vib_hz, vibrato_depth=vib_d, decay=1.8), off, 0.88)
        # Octave upper bassoon doubling for clarity on laptop speakers
        mix_into(buf, warm_brass(ndur, f0 * 2.0, f1 * 2.0, vibrato_hz=vib_hz, vibrato_depth=vib_d, decay=2.2), off, 0.36)
    return normalize_peak(apply_fade(buf, 3.0, 35.0), 0.88)


def gen_gameover_victory():
    # Grand 7-note golden celebratory fanfare (C5-E5-G5-C6-G5-B5-C6 + triumphant chord)
    dur = 1.48
    buf = [0.0] * int(dur * SAMPLE_RATE)
    melody = [
        (0.00, 0.14, 523.25),
        (0.13, 0.14, 659.25),
        (0.26, 0.14, 783.99),
        (0.40, 0.22, 1046.50),
        (0.60, 0.14, 783.99),
        (0.74, 0.16, 987.77),
        (0.90, 0.56, 1046.50),
    ]
    for off, ndur, freq in melody:
        # Theatrical brass lead + celesta bell unison
        mix_into(buf, warm_brass(ndur, freq * 0.5, freq * 0.5, decay=1.6), off, 0.52)
        mix_into(buf, fm_bell(ndur + 0.08, freq, mod_ratio=2.0, mod_index=1.1, decay=3.2, brightness=0.45), off, 0.62)

    # Grand golden finale chord at 0.90s
    for freq, gain in [(261.63, 0.45), (523.25, 0.48), (659.25, 0.44), (783.99, 0.44), (1318.51, 0.32), (1567.98, 0.30), (2093.00, 0.26)]:
        mix_into(buf, fm_bell(0.56, freq, mod_ratio=2.0, mod_index=0.9, decay=2.8, brightness=0.42), 0.90, gain)

    buf = soft_clip(buf, drive=1.18)
    return normalize_peak(apply_fade(buf, 2.0, 45.0), 0.90)


def gen_ui_click(variant):
    # Warm short wooden/candy UI click (~26 ms)
    rng = random.Random(8000 + variant * 13)
    freq = 940.0 if variant == 0 else 1080.0
    buf = wood_clack(0.026, freq, rng)
    return normalize_peak(apply_fade(buf, 0.8, 5.0), 0.78)


# ---------------------------------------------------------------------------
# Catalog & Writer / Validator
# ---------------------------------------------------------------------------

def build_catalog():
    clips = {}
    for i in range(4):
        clips[f"sfx_explosion_{i + 1:02d}.wav"] = gen_explosion(i)
    for i in range(3):
        clips[f"sfx_crit_impact_{i + 1:02d}.wav"] = gen_crit_impact(i)

    enemy_generators = {
        "basic": gen_enemy_basic,
        "evasive": gen_enemy_evasive,
        "greedy": gen_enemy_greedy,
        "tank": gen_enemy_tank,
        "ghost": gen_enemy_ghost,
        "fast": gen_enemy_fast,
        "mimic": gen_enemy_mimic,
        "immolator": gen_enemy_immolator,
        "toothdecay": gen_enemy_toothdecay,
        "teleporter": gen_enemy_teleporter,
    }
    for name, fn in enemy_generators.items():
        for i in range(2):
            clips[f"sfx_enemy_{name}_{i + 1:02d}.wav"] = fn(i)

    for i in range(2):
        clips[f"sfx_immolator_detonate_{i + 1:02d}.wav"] = gen_immolator_detonate(i)
    for i in range(3):
        clips[f"sfx_coin_bronze_{i + 1:02d}.wav"] = gen_coin_bronze(i)
    for i in range(3):
        clips[f"sfx_coin_silver_{i + 1:02d}.wav"] = gen_coin_silver(i)
    for i in range(3):
        clips[f"sfx_coin_gold_{i + 1:02d}.wav"] = gen_coin_gold(i)
    for i in range(2):
        clips[f"sfx_coin_ticket_{i + 1:02d}.wav"] = gen_coin_ticket(i)
    for i in range(2):
        clips[f"sfx_coin_destroyed_{i + 1:02d}.wav"] = gen_coin_destroyed(i)
    for i in range(2):
        clips[f"sfx_store_buy_{i + 1:02d}.wav"] = gen_store_buy(i)

    clips["sfx_tax_paid.wav"] = gen_tax_paid()
    clips["sfx_trivia_correct.wav"] = gen_trivia_correct()
    clips["sfx_trivia_wrong.wav"] = gen_trivia_wrong()
    clips["sfx_gameover_bankrupt.wav"] = gen_gameover_bankrupt()
    clips["sfx_gameover_victory.wav"] = gen_gameover_victory()

    for i in range(2):
        clips[f"sfx_ui_click_{i + 1:02d}.wav"] = gen_ui_click(i)

    return clips


def write_wav_mono16(path, samples):
    pcm = bytearray()
    for s in samples:
        if math.isnan(s) or math.isinf(s):
            raise ValueError(f"Non-finite sample encountered writing {path}")
        val = int(round(clamp(s, -1.0, 1.0) * 32767.0))
        pcm.extend(struct.pack("<h", val))
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(bytes(pcm))


def validate_directory(out_dir, expected_names):
    total_bytes = 0
    max_peak = 0.0
    min_rms = float("inf")
    for name in sorted(expected_names):
        path = os.path.join(out_dir, name)
        if not os.path.isfile(path):
            raise AssertionError(f"Missing generated file: {path}")
        total_bytes += os.path.getsize(path)
        with wave.open(path, "rb") as wf:
            assert wf.getnchannels() == 1, f"{name}: expected mono"
            assert wf.getsampwidth() == 2, f"{name}: expected 16-bit"
            assert wf.getframerate() == SAMPLE_RATE, f"{name}: expected {SAMPLE_RATE} Hz"
            nframes = wf.getnframes()
            assert nframes > 0, f"{name}: empty wav"
            raw = wf.readframes(nframes)
        samples = struct.unpack(f"<{nframes}h", raw)
        peak = max(abs(x) for x in samples) / 32768.0
        rms = math.sqrt(sum((x / 32768.0) ** 2 for x in samples) / nframes)
        assert rms > 1e-4, f"{name}: near-silent RMS={rms}"
        assert peak <= 0.92, f"{name}: peak {peak:.4f} exceeds 0.92 safety ceiling"
        max_peak = max(max_peak, peak)
        min_rms = min(min_rms, rms)

    assert len(expected_names) == 51, f"Expected 51 clips, got {len(expected_names)}"
    assert total_bytes < 2_500_000, f"Total SFX size {total_bytes} exceeds 2.5 MB WebGL budget"
    return len(expected_names), total_bytes, max_peak, min_rms


def main():
    repo_root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out_dir = os.path.join(
        repo_root, "ProyectoIntegrador", "Assets", "Resources", "Audio", "SFX"
    )
    os.makedirs(out_dir, exist_ok=True)

    catalog = build_catalog()
    for filename, samples in sorted(catalog.items()):
        write_wav_mono16(os.path.join(out_dir, filename), samples)

    count, total_bytes, max_peak, min_rms = validate_directory(out_dir, list(catalog.keys()))
    print(
        f"Generated & validated {count} SFX WAVs in {out_dir}\n"
        f"  Format: mono {SAMPLE_RATE} Hz 16-bit PCM\n"
        f"  Total size: {total_bytes / 1024.0:.1f} KB ({total_bytes / (1024.0 * 1024.0):.2f} MB < 2.50 MB)\n"
        f"  Max peak: {max_peak:.4f} (<= 0.92) | Min RMS: {min_rms:.4f}"
    )


if __name__ == "__main__":
    main()
