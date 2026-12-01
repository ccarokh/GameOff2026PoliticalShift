#!/usr/bin/env python3
"""The player's footsteps, the warning tone of rising suspicion, and birds and crickets in the
street ambience (#3594, #3595).

  python3 sfx_nature_steps.py <project> <stone_step.ogg> <birds.ogg> <crickets.mp3>

- Footsteps: one step on stone (TinyWorlds, "Different steps on wood, stone, leaves, gravel and
  mud", OpenGameArt, CC0) cut to the step and put out in three pitches as
  Assets/Game/Audio/SFX/Footsteps/Footstep_Stone_1..3.wav.
- Suspicion: a soft falling two-tone, synthesised here (own work) - Assets/Game/Audio/SFX/UI/Suspicion_Up.wav.
- Birds (isaiah658, "Ambient Bird Sounds", OpenGameArt, CC0) under the two day takes of the
  street, crickets (Wolfgang_, "Crickets Ambient Noise - loopable", OpenGameArt, CC0) under the
  evening take, each about 6 dB under the street: the street takes are taken from Git (HEAD), so running this twice gives the same.
Needs ffmpeg, numpy and scipy.
"""
import os
import subprocess
import sys
import tempfile

import numpy as np
from scipy.io import wavfile

RATE = 44100


def run(*args):
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", *args], check=True)


def footsteps(project, step):
    out = os.path.join(project, "Assets/Game/Audio/SFX/Footsteps")
    os.makedirs(out, exist_ok=True)
    for i, pitch in enumerate((0.94, 1.0, 1.07), start=1):
        # The step itself (0.2 s), a little lower or higher, mono, peak at -1 dB like the other clips.
        run("-i", step, "-af",
            f"atrim=0:0.2,asetrate={int(RATE * pitch)},aresample={RATE},afade=t=out:st=0.14:d=0.06,loudnorm=I=-20:TP=-1:LRA=7,aresample={RATE},alimiter=limit=0.89",
            "-ac", "1", "-ar", str(RATE), "-c:a", "pcm_s16le", os.path.join(out, f"Footstep_Stone_{i}.wav"))


def suspicion(project):
    # Two soft tones falling a fourth, with a little vibrato on the second: noticeable, not shrill.
    t1 = np.arange(int(0.13 * RATE)) / RATE
    t2 = np.arange(int(0.26 * RATE)) / RATE

    def tone(t, f, vibrato=0.0):
        phase = 2 * np.pi * f * t + vibrato * np.sin(2 * np.pi * 6 * t)
        wave = np.sin(phase) + 0.35 * np.sin(2 * phase) + 0.12 * np.sin(3 * phase)
        env = np.minimum(1.0, t / 0.008) * np.exp(-t * 7.0)
        return wave * env

    gap = np.zeros(int(0.03 * RATE))
    signal = np.concatenate([tone(t1, 784.0), gap, tone(t2, 587.3, 0.4)])
    signal = signal / np.max(np.abs(signal)) * 0.89
    out = os.path.join(project, "Assets/Game/Audio/SFX/UI/Suspicion_Up.wav")
    wavfile.write(out, RATE, (signal * 32767).astype(np.int16))


def mix(project, layer, takes, level_db, offsets):
    tmp = tempfile.mkdtemp()
    for take, offset in zip(takes, offsets):
        path = os.path.join(project, take)
        original = os.path.join(tmp, os.path.basename(take))
        with open(original, "wb") as f:
            subprocess.run(["git", "-C", project, "cat-file", "--filters", f"HEAD:{take}"], stdout=f, check=True)
        length = float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                                                "-of", "csv=p=0", original]).decode().strip())
        # The layer looped over the whole take (from its own offset), a level under the street.
        run("-i", original, "-stream_loop", "-1", "-ss", str(offset), "-i", layer, "-filter_complex",
            f"[1:a]aresample={RATE},aformat=channel_layouts=stereo,atrim=0:{length},volume={level_db}dB[l];"
            f"[0:a][l]amix=inputs=2:duration=first:normalize=0",
            "-c:a", "libvorbis", "-q:a", "5", path)


def main():
    project, step, birds, crickets = sys.argv[1:5]
    footsteps(project, step)
    suspicion(project)
    mix(project, birds, ["Assets/Game/Audio/Ambience/Street_Day_A.ogg", "Assets/Game/Audio/Ambience/Street_Day_B.ogg"], 1, [0, 14])
    mix(project, crickets, ["Assets/Game/Audio/Ambience/Street_Evening.ogg"], 4, [0])


if __name__ == "__main__":
    main()
