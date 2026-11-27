"""
The A sounds of the menus and the shop (#3594), made by this script like the fight sounds
(Tools/sfx_a.py) - no recordings, no third-party samples:

- UI/Ui_Click_1..3         a soft wooden click for a button
- UI/Ui_Hover_1..2         a very short, quiet tick when the pointer moves onto a button
- UI/Shop_Purchase_1..2    "ka-ching": the till of the upgrade computer, a purchase went through
- UI/Shop_Denied_1..2      a short, dull "nope" for a purchase that can't be made
- UI/Election_Won          a bright little jingle for the end screen of a won election
- UI/Election_Lost         a falling, sagging jingle for a lost one

44.1 kHz, 16 bit, mono, peak 0.89; Unity normalises them on import, the volume of each
sound is set in the SfxLibrary against the HUD sounds (HudSounds).

    python3 Tools/sfx_ui.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import sys

import numpy as np

from sfx_a import PEAK, SR, band, decay, fade_out, loudness, t_axis, write


def norm(x):
    return x / (np.max(np.abs(x)) or 1.0) * PEAK


def ui_click(rng):
    t = t_axis(0.07)
    f = rng.uniform(1150, 1350)
    body = (np.sin(2 * np.pi * f * t) + 0.4 * np.sin(2 * np.pi * f * 2.63 * t)) * decay(t, 0.012, 0.0008)
    tick = band(rng.standard_normal(len(t)), 2500, 9000) * decay(t, 0.002, 0.0002)
    return fade_out(norm(body + 0.35 * tick / np.max(np.abs(tick))), 0.005)


def ui_hover(rng):
    t = t_axis(0.035)
    f = rng.uniform(2900, 3300)
    return fade_out(norm(np.sin(2 * np.pi * f * t) * decay(t, 0.006, 0.001)), 0.004)


def bell(t, f, strike, tau):
    """An inharmonic little bell struck at strike seconds."""
    local = np.clip(t - strike, 0, None)
    on = (t >= strike).astype(float)
    partials = [(1.0, 1.0), (2.76, 0.45), (5.4, 0.2), (8.93, 0.08)]
    return on * sum(a * np.sin(2 * np.pi * f * r * local) * decay(local, tau / r ** 0.5, 0.001) for r, a in partials)


def purchase(rng):
    t = t_axis(0.75)
    # The drawer: a rattle of noise and a thump, then two strikes of the bell - ka-ching.
    drawer = band(rng.standard_normal(len(t)), 600, 4000) * decay(t, 0.03, 0.002) * 0.5
    thump = np.sin(2 * np.pi * 120 * t) * decay(t, 0.04, 0.002) * 0.6
    f = rng.uniform(2050, 2250)
    ching = bell(t, f, 0.06, 0.35) + 0.8 * bell(t, f * 1.335, 0.13, 0.45)
    return fade_out(norm(drawer + thump + ching))


def denied(rng):
    t = t_axis(0.32)
    f0 = rng.uniform(150, 175)

    def buzz(start, length, f):
        local = t - start
        on = (local >= 0) & (local < length)
        env = np.clip(local / 0.006, 0, 1) * np.clip((length - local) / 0.03, 0, 1) * on
        sq = np.sign(np.sin(2 * np.pi * f * local))
        return band(sq, high=900) * env

    x = buzz(0.0, 0.11, f0) + buzz(0.15, 0.15, f0 * 0.84)
    return fade_out(norm(x))


def brass(t, f, start, length, vibrato=0.0, sag=0.0):
    """A soft brass-like note: a filtered sawtooth with a swelling attack."""
    local = t - start
    on = (local >= 0) & (local < length)
    freq = f * (1 + vibrato * np.sin(2 * np.pi * 5.5 * np.clip(local, 0, None)) * np.clip(local / 0.25, 0, 1)) \
        * (1 - sag * np.clip(local / max(length, 1e-3), 0, 1))
    phase = 2 * np.pi * np.cumsum(np.where(on, freq, 0.0)) / SR
    saw = 2 * ((phase / (2 * np.pi)) % 1.0) - 1
    env = np.clip(local / 0.03, 0, 1) * np.clip((length - local) / 0.08, 0, 1) * on
    return band(saw, high=2200, order=2) * env


def election_won(rng):
    t = t_axis(1.9)
    c5, e5, g5, c6, g4 = 523.25, 659.25, 783.99, 1046.5, 392.0
    x = (brass(t, g4, 0.00, 0.13) + brass(t, c5, 0.14, 0.13) + brass(t, e5, 0.28, 0.13)
         + brass(t, g5, 0.42, 0.25) + brass(t, e5, 0.70, 0.12)
         + brass(t, g5, 0.84, 1.0, vibrato=0.006) + 0.7 * brass(t, c6, 0.84, 1.0, vibrato=0.006)
         + 0.5 * brass(t, e5, 0.84, 1.0))
    sparkle = sum(bell(t, f, s, 0.25) * 0.15 for f, s in [(2093, 0.84), (2637, 0.95), (3136, 1.06)])
    return fade_out(norm(x + sparkle), 0.05)


def election_lost(rng):
    t = t_axis(2.1)
    bb4, a4, ab4, g4 = 466.16, 440.0, 415.3, 392.0
    x = (brass(t, bb4, 0.00, 0.38) + brass(t, a4, 0.40, 0.38) + brass(t, ab4, 0.80, 0.38)
         + brass(t, g4, 1.20, 0.85, vibrato=0.025, sag=0.04))
    return fade_out(norm(x), 0.06)


def hud_notes(frequencies, ring, gap, volume):
    """HudSounds.Notes, for the listening sample only (the HUD makes them at runtime)."""
    length = int(np.ceil((gap * (len(frequencies) - 1) + ring) * SR))
    data = np.zeros(length)
    for n, f in enumerate(frequencies):
        start = int(round(gap * n * SR))
        t = np.arange(length - start) / SR
        d = 9.0 if n == len(frequencies) - 1 else 14.0
        env = np.clip(t / 0.004, 0, 1) * np.exp(-d * t)
        s = np.sin(2 * np.pi * f * t) + 0.35 * np.sin(4 * np.pi * f * t) + 0.12 * np.sin(2 * np.pi * f * 2.76 * t)
        data[start:] += 0.32 * env * s
    return data * volume


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    rng = np.random.default_rng(3594)
    clips = {}
    for i in range(3):
        clips[f"UI/Ui_Click_{i + 1}.wav"] = ui_click(rng)
    for i in range(2):
        clips[f"UI/Ui_Hover_{i + 1}.wav"] = ui_hover(rng)
    for i in range(2):
        clips[f"UI/Shop_Purchase_{i + 1}.wav"] = purchase(rng)
    for i in range(2):
        clips[f"UI/Shop_Denied_{i + 1}.wav"] = denied(rng)
    clips["UI/Election_Won.wav"] = election_won(rng)
    clips["UI/Election_Lost.wav"] = election_lost(rng)

    for name, x in clips.items():
        write(os.path.join(out, name), x)
        print(f"{name}: {len(x) / SR:.2f} s, loudness {loudness(x):.3f}")


if __name__ == "__main__":
    main()
