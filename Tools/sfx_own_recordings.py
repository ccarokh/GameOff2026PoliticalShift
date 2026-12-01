"""
The building sounds from the team's own recordings (#3593): cut from six mono takes at 44.1 kHz,
cleaned with the noise profile of the microphone (the take of its noise alone). The takes
themselves are not in the repository.

- Cola/Cola_Coin_1..3            a coin into the vending machine       (Münzen.wav)
- Clock/Clock_PunchIn_1..3       the time clock stamps the card        (Stempeluhr.wav)
- Clock/Clock_PunchOut_1..3      ... and again when punching out       (Stempeluhr.wav)
- Phone/Phone_Ring               one ring of the desk phone and the pause after it, looped
                                 while it rings                        (Telefon klingeln.wav)
- Door/Door_Handle_Open_1..3     a door handle pressed and let go      (Türklinke.wav)
- Door/Door_Latch_Close_1..3     the latch of a door snapping shut     (Türklinke.wav)
- Ballot/Paper_Take_1..3         a sheet taken: a rustle               (Papierraschenln.wav, #3592)
- Ballot/Paper_Down_1..3         a sheet laid down: a pat              (Papierraschenln.wav, #3592)
- Ballot/Paper_Stack_1..2        a sheet slid onto the stack           (Papierraschenln.wav, #3592)

Run it after Tools/sfx_building.py and Tools/sfx_ballot_b.py: they still write their
synthesised versions of the coin, the stamps and the paper sounds.

Every clip: the stretch below (seconds of its take), a few milliseconds faded in and out, peak
-1 dBFS, 44.1 kHz, 16 bit, mono (Unity normalises them on import; the SfxLibrary sets the volume).

    python3 Tools/sfx_own_recordings.py <folder with the takes> [output folder, default Assets/Game/Audio/SFX]

Needs numpy, soundfile and noisereduce (pip install numpy soundfile noisereduce).
"""
import os
import sys

import noisereduce
import numpy as np
import soundfile as sf

SR = 44100
PEAK = 10 ** (-1.0 / 20.0)
NOISE_TAKE = "Mic Noise.wav"

# (output file, take, start s, end s)
CUTS = [
    ("Cola/Cola_Coin_1.wav", "Münzen.wav", 12.33, 12.85),
    ("Cola/Cola_Coin_2.wav", "Münzen.wav", 17.57, 18.20),
    ("Cola/Cola_Coin_3.wav", "Münzen.wav", 18.89, 19.45),
    ("Clock/Clock_PunchIn_1.wav", "Stempeluhr.wav", 13.04, 13.45),
    ("Clock/Clock_PunchIn_2.wav", "Stempeluhr.wav", 13.79, 14.17),
    ("Clock/Clock_PunchIn_3.wav", "Stempeluhr.wav", 14.64, 15.00),
    ("Clock/Clock_PunchOut_1.wav", "Stempeluhr.wav", 9.71, 10.06),
    ("Clock/Clock_PunchOut_2.wav", "Stempeluhr.wav", 11.29, 11.68),
    ("Clock/Clock_PunchOut_3.wav", "Stempeluhr.wav", 12.33, 12.72),
    ("Door/Door_Handle_Open_1.wav", "Türklinke.wav", 2.03, 2.82),
    ("Door/Door_Handle_Open_2.wav", "Türklinke.wav", 3.73, 4.57),
    ("Door/Door_Handle_Open_3.wav", "Türklinke.wav", 5.42, 6.15),
    ("Door/Door_Latch_Close_1.wav", "Türklinke.wav", 11.87, 12.36),
    ("Door/Door_Latch_Close_2.wav", "Türklinke.wav", 12.89, 13.32),
    ("Door/Door_Latch_Close_3.wav", "Türklinke.wav", 13.81, 14.30),
    ("Ballot/Paper_Take_1.wav", "Papierraschenln.wav", 1.51, 1.90),
    ("Ballot/Paper_Take_2.wav", "Papierraschenln.wav", 21.22, 21.64),
    ("Ballot/Paper_Take_3.wav", "Papierraschenln.wav", 22.54, 22.92),
    ("Ballot/Paper_Down_1.wav", "Papierraschenln.wav", 23.12, 23.36),
    ("Ballot/Paper_Down_2.wav", "Papierraschenln.wav", 3.81, 4.02),
    ("Ballot/Paper_Down_3.wav", "Papierraschenln.wav", 25.70, 25.98),
    ("Ballot/Paper_Stack_1.wav", "Papierraschenln.wav", 10.85, 11.34),
    ("Ballot/Paper_Stack_2.wav", "Papierraschenln.wav", 11.77, 12.40),
]

# The ring: one burst of the phone's classic ring, then silence up to RING_CYCLE - looped.
RING = ("Phone/Phone_Ring.wav", "Telefon klingeln.wav", 4.22, 5.60)
RING_CYCLE = 3.0


def clean(take, noise):
    """The take without the hiss of the microphone, by its noise profile."""
    return noisereduce.reduce_noise(y=take, sr=SR, y_noise=noise, stationary=True, prop_decrease=0.9)


def cut(audio, start, end, fade_in=0.003, fade_out=0.04):
    x = audio[int(round(start * SR)):int(round(end * SR))].copy()
    a, b = int(fade_in * SR), int(min(fade_out, (end - start) * 0.3) * SR)
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b)
    return x * (PEAK / max(np.abs(x).max(), 1e-9))


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, x.astype(np.float32), SR, subtype="PCM_16")
    print(f"{path}: {len(x) / SR:.2f} s")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)

    takes = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join("Assets", "Game", "Audio", "SFX")
    noise, sr = sf.read(os.path.join(takes, NOISE_TAKE))
    assert sr == SR
    cleaned = {}

    def take(name):
        if name not in cleaned:
            audio, rate = sf.read(os.path.join(takes, name))
            assert rate == SR and audio.ndim == 1, name
            cleaned[name] = clean(audio, noise)
        return cleaned[name]

    for file, name, start, end in CUTS:
        write(os.path.join(out, file), cut(take(name), start, end))

    file, name, start, end = RING
    ring = cut(take(name), start, end, fade_out=0.06)
    write(os.path.join(out, file), np.pad(ring, (0, int(RING_CYCLE * SR) - len(ring))))


if __name__ == "__main__":
    main()
