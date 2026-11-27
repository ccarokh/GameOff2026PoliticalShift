"""
The A sounds of voting and counting (#3592), made by this script like the others
(Tools/sfx_a.py, Tools/sfx_ui.py) - no recordings, no third-party samples:

- Ballot/Pen_Scratch_1..4      a pen scratching one stroke over paper
- Ballot/Ballot_IntoUrn_1..3   a ballot sliding through the slot and dropping into the urn
- Ballot/Count_Right_1..3      a ballot filed on the right pile: a paper flap and a soft, rising plink
- Ballot/Count_Wrong_1..3      a ballot on a wrong pile: a short, woody "bup-bup" going down

44.1 kHz, 16 bit, mono, peak 0.89; Unity normalises them on import, the volume of each
sound is set in the SfxLibrary against the HUD's chime (HudSounds.Vote).

    python3 Tools/sfx_ballot.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import sys

import numpy as np

from sfx_a import PEAK, SR, band, decay, fade_out, loudness, t_axis, write
from sfx_ui import bell


def norm(x):
    return x / (np.max(np.abs(x)) or 1.0) * PEAK


def pen_scratch(rng):
    length = rng.uniform(0.17, 0.26)
    t = t_axis(length)
    # The grain of the paper: noise in the scratchy band, chopped by the tip catching the fibres.
    grain = band(rng.standard_normal(len(t)), 1800, 7500)
    catches = band(rng.standard_normal(len(t)), high=rng.uniform(70, 120), order=2)
    catches = 0.55 + 0.45 * np.tanh(catches / (np.std(catches) or 1.0))
    body = band(rng.standard_normal(len(t)), 500, 1500) * 0.25
    env = np.clip(t / 0.012, 0, 1) * np.clip((length - t) / 0.05, 0, 1)
    x = (grain / np.max(np.abs(grain)) * catches + body / np.max(np.abs(body)) * 0.3) * env
    return fade_out(norm(x), 0.008)


def into_urn(rng):
    t = t_axis(0.42)
    slide_end = rng.uniform(0.17, 0.21)
    # The sheet rubbing through the slot: a swell of paper noise.
    swell = np.clip(t / 0.05, 0, 1) * np.clip((slide_end - t) / 0.06, 0, 1)
    slide = band(rng.standard_normal(len(t)), 700, 5000) * swell
    # The drop into the box: a soft, hollow wooden thump and a little paper rustle.
    local = np.clip(t - slide_end, 0, None)
    on = (t >= slide_end).astype(float)
    f = rng.uniform(150, 190)
    thump = np.sin(2 * np.pi * f * local) * decay(local, 0.05, 0.002) * on
    hollow = np.sin(2 * np.pi * f * 2.3 * local) * decay(local, 0.03, 0.002) * on * 0.35
    rustle = band(rng.standard_normal(len(t)), 1500, 6000) * decay(local, 0.04, 0.002) * on
    x = 0.5 * slide / np.max(np.abs(slide)) + thump + hollow + 0.25 * rustle / np.max(np.abs(rustle))
    return fade_out(norm(x), 0.02)


def count_right(rng):
    t = t_axis(0.32)
    flap = band(rng.standard_normal(len(t)), 600, 4000) * decay(t, 0.02, 0.002)
    f = rng.choice([880.0, 932.3, 987.8])
    plink = bell(t, f, 0.03, 0.12) + 0.8 * bell(t, f * 1.335, 0.09, 0.16)
    return fade_out(norm(0.35 * flap / np.max(np.abs(flap)) + plink))


def count_wrong(rng):
    t = t_axis(0.3)
    f0 = rng.uniform(260, 300)

    def knock(start, f):
        local = np.clip(t - start, 0, None)
        on = (t >= start).astype(float)
        return on * (np.sin(2 * np.pi * f * local) + 0.4 * np.sin(2 * np.pi * f * 2.76 * local)) * decay(local, 0.045, 0.002)

    x = knock(0.0, f0) + knock(0.12, f0 * 0.79)
    return fade_out(norm(x))


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    rng = np.random.default_rng(3592)
    clips = {}
    for i in range(4):
        clips[f"Ballot/Pen_Scratch_{i + 1}.wav"] = pen_scratch(rng)
    for i in range(3):
        clips[f"Ballot/Ballot_IntoUrn_{i + 1}.wav"] = into_urn(rng)
    for i in range(3):
        clips[f"Ballot/Count_Right_{i + 1}.wav"] = count_right(rng)
    for i in range(3):
        clips[f"Ballot/Count_Wrong_{i + 1}.wav"] = count_wrong(rng)

    for name, x in clips.items():
        write(os.path.join(out, name), x)
        print(f"{name}: {len(x) / SR:.2f} s, loudness {loudness(x):.3f}")


if __name__ == "__main__":
    main()
