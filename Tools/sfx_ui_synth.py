"""
The sounds of the menus and the shop (#3594), played on synths and rendered offline like the
guards' sounds (Tools/sfx_guards_synth.py, whose Surge XT helpers it uses), instead of the plain
synthesis of Tools/sfx_ui.py:

- UI/Ui_Click_1..3         a button pressed: a wood block, claves or a side stick (FluidR3_GM drums)
- UI/Ui_Hover_1..2         the pointer onto a button: a very short, quiet tick of a wood block
- UI/Shop_Purchase_1..2    "ka-ching": the drawer of the till (FluidR3_GM claves and tambourine)
                           and its bell, an FM bell on Dexed
- UI/Shop_Denied_1..2      "nope": two low, dull notes falling a semitone (Surge XT)
- UI/Election_Won          a little fanfare: brass section and glockenspiel (FluidR3_GM)
- UI/Election_Lost         the sad trombone: four falling notes, the last one wavering (FluidR3_GM)

Patches and notes are in this script; the synths are only the instruments. Every clip is 44.1
kHz, 16 bit, mono, as long as the clip of Tools/sfx_ui.py it replaces and about as loud (LUFS),
its peaks at -1 dBFS (Unity normalises them on import; the SfxLibrary sets their volume).

Needs what Tools/sfx_guards_synth.py needs, and Dexed as VST3 (/usr/lib/vst3/Dexed.vst3).

    python3 Tools/sfx_ui_synth.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import subprocess
import sys
import tempfile

import mido
import numpy as np
import pyloudnorm
import soundfile as sf
from scipy import signal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sfx_guards_synth import BASE, PEAK, SOUND_FONT, SR, load_plugin, render_surge, set_param, true_peak_ceiling  # noqa: E402

DEXED = os.environ.get("DEXED_VST3", "/usr/lib/vst3/Dexed.vst3")

# Length (s) and loudness (LUFS in short blocks) of the clips of Tools/sfx_ui.py they replace.
LENGTH = {"Ui_Click": 0.07, "Ui_Hover": 0.035, "Shop_Purchase": 0.75, "Shop_Denied": 0.32,
          "Election_Won": 1.9, "Election_Lost": 2.1}
LOUDNESS = {"Ui_Click": -15.6, "Ui_Hover": -11.0, "Shop_Purchase": -11.5, "Shop_Denied": -5.9,
            "Election_Won": -11.9, "Election_Lost": -7.0}
# The most the soft limiter may drive a clip (dB) to reach that loudness; the low "nope" takes more.
MAX_DRIVE_DB = {"Shop_Denied": 12.0}
DEFAULT_DRIVE_DB = 6.0

# General MIDI programs (0-based) and drum notes of FluidR3_GM.
GLOCKENSPIEL, TROMBONE, BRASS_SECTION, TRUMPET = 9, 57, 61, 56
SIDE_STICK, TAMBOURINE, CLAVES, HI_WOOD_BLOCK, LOW_WOOD_BLOCK = 37, 54, 75, 76, 77


# --- fluidsynth -----------------------------------------------------------------------------

def render_fluid(notes, length, programs=None, bends=None):
    """
    Plays <notes> - (start s, duration s, channel, note, velocity) - on fluidsynth with FluidR3_GM
    (channel 9 = drums), <programs> per channel, <bends> (time s, channel, semitones of +-2).
    No reverb, no chorus. Mono.
    """
    events = []
    for channel, program in (programs or {}).items():
        events.append((0.0, 0, mido.Message("program_change", channel=channel, program=program)))
    for start, duration, channel, note, velocity in notes:
        events.append((start, 2, mido.Message("note_on", channel=channel, note=note, velocity=velocity)))
        events.append((start + duration, 1, mido.Message("note_off", channel=channel, note=note, velocity=0)))
    for t, channel, semitones in bends or []:
        value = int(np.clip(round(semitones / 2.0 * 8191), -8192, 8191))
        events.append((t, 1, mido.Message("pitchwheel", channel=channel, pitch=value)))
    midi = mido.MidiFile(ticks_per_beat=480)
    track = mido.MidiTrack()
    midi.tracks.append(track)
    track.append(mido.MetaMessage("set_tempo", tempo=500000, time=0))  # 960 ticks a second
    last = 0
    for t, _, message in sorted(events, key=lambda e: (e[0], e[1])):
        tick = int(round(t * 960))
        track.append(message.copy(time=tick - last))
        last = tick
    with tempfile.TemporaryDirectory() as tmp:
        mid, wav = os.path.join(tmp, "notes.mid"), os.path.join(tmp, "notes.wav")
        midi.save(mid)
        subprocess.run(["fluidsynth", "-ni", "-q", "-R", "0", "-C", "0", "-g", "1.0", "-r", str(SR),
                        "-F", wav, SOUND_FONT, mid], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        audio, sr = sf.read(wav, always_2d=True)
    assert sr == SR
    audio = audio.mean(axis=1)
    n = int(round(length * SR))
    return audio[:n] if len(audio) >= n else np.pad(audio, (0, n - len(audio)))


# --- Dexed ----------------------------------------------------------------------------------

def dexed_bell():
    """An FM bell: algorithm 5, three stacks of a carrier with an inharmonic modulator (ratio 3.5)."""
    plugin = load_plugin(DEXED)
    for name, value in {"algorithm": 5, "feedback": 4, "transpose": 0, "output": 1.0}.items():
        set_param(plugin, name, value)
    for op in range(1, 7):
        carrier = op % 2 == 1                 # ops 1, 3, 5 carry; 2, 4, 6 modulate them
        level = {1: 99, 2: 78, 3: 82, 4: 60, 5: 0, 6: 0}[op]
        set_param(plugin, f"op{op}_switch", f"OP{op} SWITCH ON")
        set_param(plugin, f"op{op}_output_level", level)
        set_param(plugin, f"op{op}_mode", "RATIO")
        set_param(plugin, f"op{op}_f_coarse", 1 if carrier else 3)
        set_param(plugin, f"op{op}_f_fine", 0 if carrier else 50)
        set_param(plugin, f"op{op}_osc_detune", (op % 3) - 1)
        for i, rate in enumerate([99, 42 if carrier else 55, 30, 45], start=1):
            set_param(plugin, f"op{op}_eg_rate_{i}", rate)
        for i, eg in enumerate([99, 0, 0, 0], start=1):
            set_param(plugin, f"op{op}_eg_level_{i}", eg)
        set_param(plugin, f"op{op}_key_velocity", 3)
    return plugin


def render_dexed(plugin, notes, length):
    """Plays <notes> - (start s, duration s, note, velocity) - on Dexed; mono."""
    events = []
    for start, duration, note, velocity in notes:
        events.append(mido.Message("note_on", note=note, velocity=velocity, time=start))
        events.append(mido.Message("note_off", note=note, velocity=0, time=start + duration))
    events.sort(key=lambda m: m.time)
    audio = plugin(events, duration=length + 0.05, sample_rate=SR, num_channels=2).mean(axis=0)
    return audio[: int(round(length * SR))]


# --- The sounds -----------------------------------------------------------------------------

def ui_click(variant):
    note, velocity = [(HI_WOOD_BLOCK, 100), (CLAVES, 92), (SIDE_STICK, 105)][variant]
    return render_fluid([(0.0, 0.05, 9, note, velocity)], LENGTH["Ui_Click"])


def ui_hover(variant):
    note = [HI_WOOD_BLOCK, LOW_WOOD_BLOCK][variant]
    return render_fluid([(0.0, 0.03, 9, note, 60)], LENGTH["Ui_Hover"])


def shop_purchase(variant):
    """The drawer, then the bell: "ka-ching"."""
    length = LENGTH["Shop_Purchase"]
    drawer = render_fluid([(0.0, 0.05, 9, CLAVES, 110), (0.035, 0.12, 9, TAMBOURINE, 96 + 10 * variant)], length)
    bell = render_dexed(dexed_bell(), [(0.07, 0.5, [88, 91][variant], 118), (0.075, 0.5, [95, 96][variant], 100)], length)
    drawer /= max(1e-9, np.abs(drawer).max())
    bell /= max(1e-9, np.abs(bell).max())
    return 0.55 * drawer + bell


DENIED = dict(BASE, **{
    "a_osc_1_type": "Classic",
    "a_osc_1_shape": 100.0,     # square
    "a_osc_2_type": "Classic",
    "a_osc_2_shape": 0.0,       # saw, an octave down
    "a_osc_2_octave": -1,
    "a_osc_2_mute": False,
    "a_osc_2_volume": -4.0,
    "a_filter_1_type": "LP 24 dB",
    "a_filter_1_cutoff": 900.0,
    "a_filter_1_resonance": 20.0,
    "a_amp_eg_decay": 120.0,
    "a_amp_eg_sustain": 60.0,
})


def shop_denied(variant):
    high = [52, 50][variant]
    events = [mido.Message("note_on", note=high, velocity=110, time=0.0),
              mido.Message("note_off", note=high, velocity=0, time=0.11),
              mido.Message("note_on", note=high - 1, velocity=110, time=0.13),
              mido.Message("note_off", note=high - 1, velocity=0, time=0.29)]
    return render_surge(DENIED, events, LENGTH["Shop_Denied"] + 0.05)


def election_won(_):
    """Up the chord and onto it: brass with a glockenspiel on top."""
    brass, glock = 0, 1
    notes = [(0.00, 0.14, brass, 60, 100), (0.15, 0.14, brass, 64, 104), (0.30, 0.14, brass, 67, 108),
             (0.45, 1.05, brass, 72, 118), (0.45, 1.05, brass, 67, 100), (0.45, 1.05, brass, 64, 100), (0.45, 1.05, brass, 60, 100),
             (0.00, 0.2, glock, 84, 90), (0.15, 0.2, glock, 88, 90), (0.30, 0.2, glock, 91, 95), (0.45, 1.2, glock, 96, 110)]
    return render_fluid(notes, LENGTH["Election_Won"], programs={brass: BRASS_SECTION, glock: GLOCKENSPIEL})


def election_lost(_):
    """Wah, wah, wah, waaah: the last note wavers and sags."""
    notes = [(0.00, 0.38, 0, 55, 100), (0.40, 0.38, 0, 54, 100), (0.80, 0.38, 0, 53, 100), (1.20, 0.85, 0, 52, 110)]
    bends = [(t, 0, 0.35 * np.sin(2 * np.pi * 5.5 * (t - 1.35)) - 0.6 * max(0.0, t - 1.6))
             for t in np.arange(1.35, 2.05, 0.01)]
    bends.append((2.08, 0, 0.0))
    return render_fluid(notes, LENGTH["Election_Lost"], programs={0: TROMBONE}, bends=bends)


# --- Finishing ------------------------------------------------------------------------------

def finish(x, name):
    """To the length of the old clip, faded at both ends, about as loud, peaks at -1 dBFS."""
    n = int(round(LENGTH[name] * SR))
    x = np.asarray(x, dtype=np.float64)
    x = x[:n] if len(x) >= n else np.pad(x, (0, n - len(x)))
    x = signal.sosfiltfilt(signal.butter(2, 40, "hp", fs=SR, output="sos"), x)
    fade_in, fade_out = int(0.001 * SR), max(int(0.01 * SR), int(min(0.08, LENGTH[name] * 0.25) * SR))
    x[:fade_in] *= np.linspace(0, 1, fade_in)
    x[-fade_out:] *= np.linspace(1, 0, fade_out)
    x *= PEAK / max(np.abs(x).max(), 1e-9)
    meter = pyloudnorm.Meter(SR, block_size=min(0.1, LENGTH[name] * 0.9))
    best = x
    for drive in np.arange(0.0, MAX_DRIVE_DB.get(name, DEFAULT_DRIVE_DB) + 0.01, 0.25):
        y = PEAK * np.tanh(x * 10 ** (drive / 20.0) / PEAK)
        y *= PEAK / np.abs(y).max()
        best = y
        if meter.integrated_loudness(y) >= LOUDNESS[name]:
            break
    return true_peak_ceiling(best)  # the true peak at -1 dBFS as well (#3686)


def write(path, x, name):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, x.astype(np.float32), SR, subtype="PCM_16")
    lufs = pyloudnorm.Meter(SR, block_size=min(0.1, LENGTH[name] * 0.9)).integrated_loudness(x)
    print(f"{path}: {len(x) / SR:.3f} s, {lufs:.1f} LUFS, peak {20 * np.log10(np.abs(x).max()):.1f} dBFS")


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    for name, make, count in [("Ui_Click", ui_click, 3), ("Ui_Hover", ui_hover, 2),
                              ("Shop_Purchase", shop_purchase, 2), ("Shop_Denied", shop_denied, 2),
                              ("Election_Won", election_won, 1), ("Election_Lost", election_lost, 1)]:
        for variant in range(count):
            file = f"{name}_{variant + 1}.wav" if count > 1 else f"{name}.wav"
            write(os.path.join(out, "UI", file), finish(make(variant), name), name)


if __name__ == "__main__":
    main()
