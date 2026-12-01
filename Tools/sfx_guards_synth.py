"""
The sounds of the guards (#3591), played on real synths and rendered offline, instead of the
plain synthesis of Tools/sfx_a.py:

- Guards/Guard_Spotted_1..3   a guard spots the player: a two-tone alarm, a driven synth lead
                              (Surge XT) gliding from the high to the low tone
- Guards/Guard_Taser_1..3     the taser: "zzzt" - FM, ring modulation and noise through a
                              resonant band pass and a waveshaper (Surge XT), struck again
                              every few milliseconds at random strength and pitch: the
                              crackle of the arc over its hum
- Guards/Guard_Caught_1..3    caught: a trill whistle, a short blast and a long one - the
                              "Whistle" of the FluidR3_GM sound font (General MIDI program 79,
                              played by fluidsynth) warbled by fast pitch bend, with a breath
                              of band-passed noise (Surge XT)

The patches are the parameter lists below, the notes MIDI events in this script - nothing of the
synths is in the repository. Every clip is 44.1 kHz, 16 bit, mono, as long as the clip of
Tools/sfx_a.py it replaces and about as loud (LUFS): its peaks at -1 dBFS, driven into a soft
limiter until it is - but at most MAX_DRIVE_DB, since the old clips are nearly square waves.
Surge's noise is random, so a new render sounds the same but is not identical to the bit.

Needs: Surge XT as VST3 (/usr/lib/vst3/Surge XT.vst3), fluidsynth with the FluidR3_GM sound font
(/usr/share/soundfonts/FluidR3_GM.sf2), and Python with pedalboard, mido, numpy, scipy,
soundfile and pyloudnorm (pip install pedalboard mido numpy scipy soundfile pyloudnorm).

    python3 Tools/sfx_guards_synth.py [output folder, default Assets/Game/Audio/SFX] [--only=Caught]

Since #3686 every clip's true peak (between the samples, 4x oversampled) stays at -1 dBFS as well.
"""
import os
import re
import subprocess
import sys
import tempfile

import mido
import numpy as np
import pyloudnorm
import soundfile as sf
from pedalboard import load_plugin
from scipy import signal

SR = 44100
SURGE = os.environ.get("SURGE_VST3", "/usr/lib/vst3/Surge XT.vst3")
SOUND_FONT = os.environ.get("FLUIDR3_GM", "/usr/share/soundfonts/FluidR3_GM.sf2")
PEAK = 10 ** (-1.0 / 20.0)

# Length (s) and loudness (LUFS, BS.1770 in 100 ms blocks) of the clips of Tools/sfx_a.py they replace.
LENGTH = {"Spotted": 0.36, "Taser": 0.62, "Caught": 0.78}
LOUDNESS = {"Spotted": -2.8, "Taser": -5.8, "Caught": -1.7}

# The most the soft limiter may drive a clip (dB) to get there: beyond it the synth's sound is gone.
# The crackle of the taser is noise and takes more.
MAX_DRIVE_DB = {"Spotted": 9.0, "Taser": 14.0, "Caught": 2.0}
# The whistle (#3686): driven 9 dB into the limiter it was distorted - "overdriven" in the game. Now
# barely driven: clean, a few LUFS below the old clip, and the library's volume makes up for it.


# --- Surge XT -------------------------------------------------------------------------------

def _number(option):
    if isinstance(option, (int, float)) and not isinstance(option, bool):
        return float(option)
    m = re.match(r"\s*(-?\d+(?:\.\d+)?)", str(option))
    return float(m.group(1)) if m else None


def set_param(plugin, name, value):
    """Sets a Surge parameter: a switch (True/False), a choice by its name, a number to the nearest value Surge offers."""
    param = plugin.parameters[name]
    if isinstance(value, (bool, str)):
        if value not in param.valid_values:
            raise ValueError(f"{name}: {value!r} is not one of {param.valid_values[:12]}")
        setattr(plugin, name, value)
        return
    best, distance = None, None
    for option in param.valid_values:
        n = _number(option)
        if n is not None and (distance is None or abs(n - value) < distance):
            best, distance = option, abs(n - value)
    setattr(plugin, name, best)


def surge(patch):
    """A fresh Surge XT with the init patch changed by <patch> (name -> value)."""
    plugin = load_plugin(SURGE)
    for name, value in patch.items():
        set_param(plugin, name, value)
    return plugin


def render_surge(patch, events, seconds):
    """Plays the MIDI <events> (mido messages, time = seconds from the start) on Surge; mono."""
    audio = surge(patch)(events, duration=seconds, sample_rate=SR, num_channels=2)
    return audio.mean(axis=0)


def pitch_bends(times, semitones, bend_range):
    """Pitch-bend messages at <times> (s) to <semitones> each, with Surge's bend range."""
    out = []
    for t, s in zip(times, semitones):
        value = int(np.clip(round(s / bend_range * 8191), -8192, 8191))
        out.append(mido.Message("pitchwheel", pitch=value, time=float(t)))
    return out


# Shared by all: everything a patch doesn't set stays as in Surge's init patch.
BASE = {
    "a_amp_eg_attack": 0.0,
    "a_amp_eg_sustain": 100.0,
    "a_amp_eg_release": 20.0,
    "a_volume": 0.0,
    "global_volume": 0.0,
}

SPOTTED = dict(BASE, **{
    "a_play_mode": "Mono",          # one voice gliding from tone to tone
    "a_portamento": 12.0,           # ms: a quick slide, like a siren changing tone
    "a_osc_1_type": "Classic",
    "a_osc_1_shape": 0.0,           # saw
    "a_osc_1_unison_voices": 3,
    "a_osc_1_unison_detune": 12.0,
    "a_osc_2_type": "Classic",
    "a_osc_2_shape": 100.0,         # square
    "a_osc_2_pitch": 0.0,
    "a_osc_2_mute": False,
    "a_osc_2_volume": -3.0,
    "a_filter_1_type": "LP 24 dB",
    "a_filter_1_cutoff": 5200.0,
    "a_filter_1_resonance": 25.0,
    "a_waveshaper_type": "Soft",
    "a_waveshaper_drive": 12.0,
})

TASER = dict(BASE, **{
    "a_osc_1_type": "FM2",
    "a_osc_2_type": "S&H Noise",
    "a_osc_2_mute": False,
    "a_osc_2_volume": -2.0,
    "a_fm_routing": "2 > 1",
    "a_fm_depth": 18.0,
    "a_ring_modulation_1x2_mute": False,
    "a_ring_modulation_1x2_volume": -3.0,
    "a_noise_mute": False,
    "a_noise_volume": -6.0,
    "a_noise_color": 60.0,
    "a_filter_1_type": "BP 12 dB",
    "a_filter_1_cutoff": 3200.0,
    "a_filter_1_resonance": 55.0,
    "a_waveshaper_type": "Digital",
    "a_waveshaper_drive": 18.0,
    "a_pitch_bend_up_range": 12.0,
    "a_pitch_bend_down_range": 12.0,
    "a_amp_eg_decay": 18.0,         # ms: each strike flares and sinks
    "a_amp_eg_sustain": 30.0,
    "a_amp_eg_release": 12.0,
})

HUM = dict(BASE, **{
    "a_osc_1_type": "Classic",
    "a_osc_1_shape": 100.0,         # square: the buzz of the device
    "a_filter_1_type": "LP 12 dB",
    "a_filter_1_cutoff": 1800.0,
    "a_waveshaper_type": "Hard",
    "a_waveshaper_drive": 10.0,
})

BREATH = dict(BASE, **{
    "a_osc_1_mute": True,
    "a_noise_mute": False,
    "a_noise_volume": 0.0,
    "a_noise_color": 80.0,
    "a_filter_1_type": "BP 12 dB",
    "a_filter_1_cutoff": 3000.0,
    "a_filter_1_resonance": 40.0,
})


def spotted(variant):
    """High tone, low tone - each a little different per variant."""
    high, low, split = [(84, 79, 0.17), (85, 80, 0.16), (83, 78, 0.18)][variant]
    events = [
        mido.Message("note_on", note=high, velocity=110, time=0.0),
        mido.Message("note_on", note=low, velocity=110, time=split),
        mido.Message("note_off", note=high, velocity=0, time=split),
        mido.Message("note_off", note=low, velocity=0, time=LENGTH["Spotted"] - 0.03),
    ]
    return render_surge(SPOTTED, events, LENGTH["Spotted"] + 0.05)


def taser(variant):
    """Strike after strike at random moments, strengths and pitches (the arc), over a low buzz."""
    base, spread, seed = [(55, 9, 11), (57, 11, 23), (53, 8, 37)][variant]
    rng = np.random.default_rng(seed)
    length = LENGTH["Taser"]
    events, t = [], 0.0
    while t < length - 0.06:
        note = int(np.clip(base + rng.integers(-spread, spread + 1), 30, 100))
        hold = rng.uniform(0.006, 0.02)
        events.append(mido.Message("note_on", note=note, velocity=int(rng.integers(55, 128)), time=t))
        events.append(mido.Message("note_off", note=note, velocity=0, time=t + hold))
        t += rng.uniform(0.008, 0.025)
    events.sort(key=lambda m: m.time)
    arc = render_surge(TASER, events, length + 0.05)
    hum = render_surge(HUM, [mido.Message("note_on", note=base - 24, velocity=100, time=0.0),
                             mido.Message("note_off", note=base - 24, velocity=0, time=length - 0.04)], length + 0.05)
    arc /= max(1e-9, np.abs(arc).max())
    hum /= max(1e-9, np.abs(hum).max())
    return arc + 0.35 * hum


def fluid_whistle(note, trill_hz, depth_cents, length, blasts):
    """The GM "Whistle" of FluidR3_GM, warbled <trill_hz> times a second, rendered by fluidsynth."""
    midi = mido.MidiFile(ticks_per_beat=480)
    track = mido.MidiTrack()
    midi.tracks.append(track)
    tempo = 500000  # 120 bpm: 960 ticks a second
    track.append(mido.MetaMessage("set_tempo", tempo=tempo, time=0))
    track.append(mido.Message("program_change", program=78, time=0))   # GM 79 "Whistle", 0-based
    # Pitch-bend range 2 semitones (RPN 0), the GM default - set it anyway.
    for cc, value in [(101, 0), (100, 0), (6, 2), (38, 0)]:
        track.append(mido.Message("control_change", control=cc, value=value, time=0))
    ticks_per_second = 960
    step = 0.004
    # A short blast, a breath, the long one.
    first_end, second_start = blasts
    events = [(0.0, mido.Message("note_on", note=note, velocity=120)),
              (first_end, mido.Message("note_off", note=note, velocity=0)),
              (second_start, mido.Message("note_on", note=note, velocity=124)),
              (length - 0.02, mido.Message("note_off", note=note, velocity=0))]
    for t in np.arange(0.0, length, step):
        cents = depth_cents * np.sin(2 * np.pi * trill_hz * t)
        events.append((t, mido.Message("pitchwheel", pitch=int(np.clip(cents / 200.0 * 8191, -8192, 8191)))))
    last = 0
    for t, message in sorted(events, key=lambda e: e[0]):
        tick = int(round(t * ticks_per_second))
        track.append(message.copy(time=tick - last))
        last = tick
    with tempfile.TemporaryDirectory() as tmp:
        mid, wav = os.path.join(tmp, "whistle.mid"), os.path.join(tmp, "whistle.wav")
        midi.save(mid)
        subprocess.run(["fluidsynth", "-ni", "-q", "-R", "0", "-C", "0", "-g", "1.0", "-r", str(SR),
                        "-F", wav, SOUND_FONT, mid], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        audio, sr = sf.read(wav, always_2d=True)
    assert sr == SR
    return audio.mean(axis=1)


def caught(variant):
    """The trill whistle: FluidR3 whistle, fast warble, and a breath of noise from Surge."""
    note, trill, depth, blasts = [(98, 26.0, 160.0, (0.15, 0.22)), (99, 24.0, 180.0, (0.13, 0.2)),
                                  (97, 28.0, 150.0, (0.17, 0.24))][variant]
    length = LENGTH["Caught"]
    whistle = fluid_whistle(note, trill, depth, length, blasts)
    breath = render_surge(BREATH, [mido.Message("note_on", note=60, velocity=90, time=0.0),
                                   mido.Message("note_off", note=60, velocity=0, time=blasts[0]),
                                   mido.Message("note_on", note=60, velocity=90, time=blasts[1]),
                                   mido.Message("note_off", note=60, velocity=0, time=length - 0.04)], length + 0.05)
    n = max(len(whistle), len(breath))
    whistle = np.pad(whistle, (0, n - len(whistle)))
    breath = np.pad(breath, (0, n - len(breath)))
    whistle /= max(1e-9, np.sqrt((whistle[: int(length * SR)] ** 2).mean()))
    breath /= max(1e-9, np.sqrt((breath[: int(length * SR)] ** 2).mean()))
    return whistle + 0.22 * breath


# --- Finishing ------------------------------------------------------------------------------

def finish(x, name):
    """To the length of the old clip, a short fade at both ends, its loudness, peaks at -1 dBFS."""
    n = int(round(LENGTH[name] * SR))
    x = np.asarray(x, dtype=np.float64)
    x = x[:n] if len(x) >= n else np.pad(x, (0, n - len(x)))
    x = signal.sosfiltfilt(signal.butter(2, 40, "hp", fs=SR, output="sos"), x)  # no rumble, no offset
    fade_in, fade_out = int(0.002 * SR), int(0.03 * SR)
    x[:fade_in] *= np.linspace(0, 1, fade_in)
    x[-fade_out:] *= np.linspace(1, 0, fade_out)
    x *= PEAK / max(np.abs(x).max(), 1e-9)
    meter = pyloudnorm.Meter(SR, block_size=0.1)
    best = x
    for drive in np.arange(0.0, MAX_DRIVE_DB[name] + 0.01, 0.25):
        y = PEAK * np.tanh(x * 10 ** (drive / 20.0) / PEAK)
        y *= PEAK / np.abs(y).max()
        best = y
        if meter.integrated_loudness(y) >= LOUDNESS[name]:
            break
    return true_peak_ceiling(best)


def true_peak(x):
    """The peak between the samples too (4x oversampled): a decoder (Vorbis, the browser) can go over 0 dBFS between two samples at -1."""
    return float(np.abs(signal.resample_poly(np.asarray(x, dtype=np.float64), 4, 1)).max())


def true_peak_ceiling(x):
    """Down until the true peak is at -1 dBFS too (#3686) - only ever down, the sound otherwise the same."""
    tp = true_peak(x)
    return x * (PEAK / tp) if tp > PEAK else x


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, x.astype(np.float32), SR, subtype="PCM_16")
    lufs = pyloudnorm.Meter(SR, block_size=0.1).integrated_loudness(x)
    print(f"{path}: {len(x) / SR:.2f} s, {lufs:.1f} LUFS, peak {20 * np.log10(np.abs(x).max()):.1f} dBFS, true peak {20 * np.log10(true_peak(x)):.1f} dBTP")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--only=")]
    only = [a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("--only=")]
    out = args[0] if args else os.path.join("Assets", "Game", "Audio", "SFX")
    for name, make in [("Spotted", spotted), ("Taser", taser), ("Caught", caught)]:
        if only and name not in only:
            continue
        for variant in range(3):
            write(os.path.join(out, "Guards", f"Guard_{name}_{variant + 1}.wav"), finish(make(variant), name))


if __name__ == "__main__":
    main()
