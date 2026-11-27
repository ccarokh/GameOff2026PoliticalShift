"""
The ambience outside the polling station (#3595): the street, cut from the team's own recording
"Strasse" (one mono take of about 19 minutes, 96 kHz) - no third-party samples.

- Ambience/Street_Day_A, Street_Day_B   traffic in the day, two takes the game plays by turns
- Ambience/Street_Evening               the quieter street after the polling station closes

Each clip is a stretch of LoopSeconds plus a tail of Crossfade seconds: the game (StreetAmbience)
starts the next clip at its beginning while the tail of the one playing fades out, so the
clips themselves never loop - no gap of WebGL's compressed audio at their ends, as with the
music (#3599). Left and right are two different stretches of the mono take, so the street is
wide and not in the middle of the head.

The take is mostly rumble below 100 Hz and quite dull above 2 kHz: the rumble is cut (high
pass), the top a little lifted (shelf), and every clip is brought to the same loudness; the
game sets the levels (StreetAmbience). 44.1 kHz, stereo, Ogg Vorbis.

    python3 Tools/sfx_ambience.py <Strasse.aif> [output folder, default Assets/Game/Audio/Ambience]

Needs numpy, scipy, soundfile and ffmpeg (for the Ogg Vorbis).
"""
import os
import subprocess
import sys
import tempfile

import numpy as np
import soundfile as sf
from scipy import signal

SR = 44100
LOOP_SECONDS = 50.0
CROSSFADE = 4.0
TARGET_RMS_DB = -24.0
HIGH_PASS_HZ = 60.0
SHELF_HZ = 2000.0
SHELF_DB = 4.0
VORBIS_QUALITY = "6"

# Seconds into the take where the left and the right channel of each clip begin: steady
# stretches of traffic without a horn or a knock on the microphone, chosen by their level
# per second (spread little, peaks low).
CLIPS = {
    "Street_Day_A": (366.0, 966.0),
    "Street_Day_B": (722.0, 207.0),
    "Street_Evening": (478.0, 813.0),
}


def shape(x, sr):
    """Cut the rumble, lift the top a little."""
    sos = signal.butter(2, HIGH_PASS_HZ, "hp", fs=sr, output="sos")
    x = signal.sosfiltfilt(sos, x)
    top = signal.sosfiltfilt(signal.butter(1, SHELF_HZ, "hp", fs=sr, output="sos"), x)
    return x + (10 ** (SHELF_DB / 20.0) - 1.0) * top


def cut(take, sr, start):
    """The stretch from start on, shaped - with a second more on each side for the filters, cut off again."""
    length = int(round((LOOP_SECONDS + CROSSFADE) * sr))
    begin = int(round(start * sr))
    margin = sr
    if begin < margin or begin + length + margin > len(take):
        raise ValueError(f"the stretch at {start} s runs past the ends of the take")
    piece = take[begin - margin:begin + length + margin]
    return shape(piece - piece.mean(), sr)[margin:margin + length]


def to_44k(x, sr):
    if sr == SR:
        return x
    g = np.gcd(SR, sr)
    return signal.resample_poly(x, SR // g, sr // g)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)

    source = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join("Assets", "Game", "Audio", "Ambience")
    os.makedirs(out, exist_ok=True)

    take, sr = sf.read(source, dtype="float64", always_2d=True)
    take = take.mean(axis=1)

    for name, (left, right) in CLIPS.items():
        stereo = np.stack([to_44k(cut(take, sr, left), sr), to_44k(cut(take, sr, right), sr)], axis=1)
        rms = np.sqrt((stereo ** 2).mean())
        stereo *= 10 ** (TARGET_RMS_DB / 20.0) / rms
        peak = np.abs(stereo).max()
        if peak > 0.89:
            stereo *= 0.89 / peak

        with tempfile.TemporaryDirectory() as tmp:
            wav = os.path.join(tmp, name + ".wav")
            sf.write(wav, stereo.astype(np.float32), SR, subtype="PCM_24")
            target = os.path.join(out, name + ".ogg")
            subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", wav,
                            "-c:a", "libvorbis", "-q:a", VORBIS_QUALITY, target], check=True)

        level = 20 * np.log10(np.sqrt((stereo ** 2).mean()))
        print(f"{name}: {len(stereo) / SR:.1f} s, rms {level:.1f} dBFS, peak {20 * np.log10(np.abs(stereo).max()):.1f} dBFS")


if __name__ == "__main__":
    main()
