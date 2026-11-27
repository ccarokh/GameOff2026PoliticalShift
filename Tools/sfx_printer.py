"""
The sounds of the ballot printer (#3631), made by this script like the building sounds of
Tools/sfx_building.py, whose helpers it uses - no recordings, no third-party samples:

- Printer/Printer_Print_1..3   one sheet comes out: the feed motor whirrs, the rollers tick,
                               the paper slides into the tray
- Printer/Printer_Beep_1..3    the tray is full: a short, slightly nagging double beep, played
                               every few seconds until the player takes the sheets

Every clip is 44.1 kHz, 16 bit, mono, peak 0.89; the print is quiet (it comes every 15 s at
level I), the beep a little louder so it is heard from the door of the management office - its
volume in the SfxLibrary turns both down further.

    python3 Tools/sfx_printer.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import sys

import numpy as np

from sfx_a import SR, band, fade_out, loudness, master, t_axis, write
from sfx_building import click


def printer_print(rng):
    """One sheet: a motor that spins up, holds and runs down, the rollers ticking, the paper hiss."""
    length = rng.uniform(0.82, 0.92)
    t = t_axis(length)
    run = np.clip(t / 0.08, 0, 1) * np.clip((length - 0.08 - t) / 0.12, 0, 1)
    base = rng.uniform(110, 130)
    # The feed motor: a buzzing fundamental with a few harmonics, a slight wobble.
    wobble = 1 + 0.01 * np.sin(2 * np.pi * rng.uniform(5, 7) * t)
    phase = 2 * np.pi * base * np.cumsum(wobble) / SR
    motor = (np.sin(phase) + 0.5 * np.sin(2 * phase) + 0.3 * np.sign(np.sin(3 * phase)) * 0.4) * run
    motor = band(motor, 80, 2500)
    # The rollers: soft ticks at an even pace while it runs.
    ticks = np.zeros(len(t))
    step = rng.uniform(0.07, 0.08)
    at = 0.1
    while at < length - 0.15:
        ticks += click(t, at, 0.004, 1500, 5000, rng) * rng.uniform(0.5, 1.0)
        at += step
    # The paper sliding out: a band of noise that swells in the second half.
    slide_env = np.clip((t - 0.28) / 0.2, 0, 1) * np.clip((length - 0.1 - t) / 0.2, 0, 1)
    slide = band(rng.standard_normal(len(t)), 1800, 7000) * slide_env
    slide /= np.max(np.abs(slide)) or 1
    x = 0.55 * motor / (np.max(np.abs(motor)) or 1) + 0.25 * ticks + 0.3 * slide
    # The sheet lands in the tray.
    x += 0.35 * click(t, length - 0.12, 0.015, 300, 2500, rng)
    return fade_out(master(x, target=0.16), 0.03)


def printer_beep(rng, variant):
    """Two short square-ish beeps, a little apart - an office device that wants attention."""
    t = t_axis(0.42)
    freq = [2093.0, 1975.5, 2217.5][variant] * rng.uniform(0.995, 1.005)
    x = np.zeros(len(t))
    for start in (0.0, 0.17):
        local = t - start
        on = (local >= 0) & (local < 0.11)
        env = np.clip(local / 0.004, 0, 1) * np.clip((0.11 - local) / 0.01, 0, 1) * on
        tone = np.sin(2 * np.pi * freq * local) + 0.25 * np.sin(2 * np.pi * 3 * freq * local)
        x += tone * env
    x = band(x, 400, 9000)
    return fade_out(master(x, target=0.2), 0.02)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    rng = np.random.default_rng(3631)
    clips = {}
    for i in range(3):
        clips[f"Printer/Printer_Print_{i + 1}.wav"] = printer_print(rng)
    for i in range(3):
        clips[f"Printer/Printer_Beep_{i + 1}.wav"] = printer_beep(rng, i)

    for name, x in clips.items():
        write(os.path.join(out, name), x)
        print(f"{name}: {len(x) / SR:.2f} s, loudness {loudness(x):.3f}")


if __name__ == "__main__":
    main()
