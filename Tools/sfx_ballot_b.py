"""
The B sounds of voting and counting (#3592), made by this script like the A sounds
(Tools/sfx_ballot.py) - no recordings, no third-party samples:

- Ballot/Paper_Take_1..3     a ballot lifted off the stack or the table: a light rustle
- Ballot/Paper_Down_1..3     a ballot laid on the table, or folded: a soft pat
- Ballot/Paper_Stack_1..2    a ballot put back on the stack: paper on paper, a little fuller
- Ballot/Urn_Open            the lid of a box coming off at the counting table
- Ballot/Urn_Close           the lid going back on, the counted box handed in

44.1 kHz, 16 bit, mono, peak 0.89; Unity normalises them on import, the volume of each
sound is set in the SfxLibrary.

    python3 Tools/sfx_ballot_b.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import sys

import numpy as np

from sfx_a import PEAK, SR, band, decay, fade_out, loudness, t_axis, write


def norm(x):
    return x / (np.max(np.abs(x)) or 1.0) * PEAK


def rustle(rng, length, low, high, rate):
    """Paper moving: band noise, crackled by the fibres at about rate crackles a second."""
    t = t_axis(length)
    noise = band(rng.standard_normal(len(t)), low, high)
    crackle = np.zeros(len(t))
    for start in rng.uniform(0, length * 0.9, int(length * rate)):
        i = int(start * SR)
        k = np.arange(int(0.006 * SR))
        crackle[i:i + len(k)] += rng.standard_normal(len(k)) * np.exp(-k / (0.0015 * SR)) * rng.uniform(0.4, 1.0)
    crackle = band(crackle, 2000, 9000)
    return t, noise / np.max(np.abs(noise)) + 0.6 * crackle / (np.max(np.abs(crackle)) or 1.0)


def paper_take(rng):
    length = rng.uniform(0.16, 0.22)
    t, x = rustle(rng, length, 900, 7000, 60)
    env = np.clip(t / 0.03, 0, 1) * np.clip((length - t) / 0.07, 0, 1)
    return fade_out(norm(x * env), 0.01)


def paper_down(rng):
    t = t_axis(0.2)
    pat = band(rng.standard_normal(len(t)), 250, 2500) * decay(t, 0.018, 0.001)
    air = band(rng.standard_normal(len(t)), 1500, 6000) * decay(t, 0.035, 0.008)
    x = pat / np.max(np.abs(pat)) + 0.35 * air / np.max(np.abs(air))
    return fade_out(norm(x), 0.01)


def paper_stack(rng):
    t = t_axis(0.24)
    pat = band(rng.standard_normal(len(t)), 150, 1800) * decay(t, 0.025, 0.001)
    body = np.sin(2 * np.pi * rng.uniform(95, 120) * t) * decay(t, 0.03, 0.002)
    air = band(rng.standard_normal(len(t)), 1200, 5000) * decay(t, 0.04, 0.006)
    x = pat / np.max(np.abs(pat)) + 0.45 * body + 0.3 * air / np.max(np.abs(air))
    return fade_out(norm(x), 0.01)


def knock(t, start, f, tau):
    local = np.clip(t - start, 0, None)
    on = (t >= start).astype(float)
    return on * (np.sin(2 * np.pi * f * local) + 0.35 * np.sin(2 * np.pi * f * 2.3 * local)) * decay(local, tau, 0.002)


def urn_open(rng):
    t = t_axis(0.42)
    # The lid lifts: a short scrape of the rim, a light knock as it comes free, set aside.
    scrape = band(rng.standard_normal(len(t)), 600, 4000) * np.clip(t / 0.02, 0, 1) * np.clip((0.14 - t) / 0.05, 0, 1)
    x = 0.5 * scrape / np.max(np.abs(scrape)) + 0.8 * knock(t, 0.12, 210, 0.05) + 0.5 * knock(t, 0.3, 240, 0.04)
    return fade_out(norm(x), 0.02)


def urn_close(rng):
    t = t_axis(0.4)
    # The lid goes on: a short slide, a firm thump, a little rattle of the rim.
    slide = band(rng.standard_normal(len(t)), 500, 3000) * np.clip(t / 0.02, 0, 1) * np.clip((0.09 - t) / 0.03, 0, 1)
    thump = knock(t, 0.08, 150, 0.07) + 0.4 * knock(t, 0.08, 75, 0.09)
    rattle = band(rng.standard_normal(len(t)), 1500, 6000) * decay(np.clip(t - 0.09, 0, None), 0.02, 0.001) * (t >= 0.09)
    x = 0.4 * slide / np.max(np.abs(slide)) + thump + 0.25 * rattle / np.max(np.abs(rattle))
    return fade_out(norm(x), 0.02)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    rng = np.random.default_rng(35920)
    clips = {}
    for i in range(3):
        clips[f"Ballot/Paper_Take_{i + 1}.wav"] = paper_take(rng)
    for i in range(3):
        clips[f"Ballot/Paper_Down_{i + 1}.wav"] = paper_down(rng)
    for i in range(2):
        clips[f"Ballot/Paper_Stack_{i + 1}.wav"] = paper_stack(rng)
    clips["Ballot/Urn_Open.wav"] = urn_open(rng)
    clips["Ballot/Urn_Close.wav"] = urn_close(rng)

    for name, x in clips.items():
        write(os.path.join(out, name), x)
        print(f"{name}: {len(x) / SR:.2f} s, loudness {loudness(x):.3f}")


if __name__ == "__main__":
    main()
