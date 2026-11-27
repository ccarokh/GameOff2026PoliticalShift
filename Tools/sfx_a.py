"""
The A sounds of the fight and the guards (#3590, #3591), made by this script - no
recordings, no third-party samples:

- Fists/Fist_Hit_1..4         a dull "puff" when a punch lands
- WaterGun/WaterGun_Spray_1..2 the hiss of the stream, a seamless loop
- Blaster/Blaster_Shot_1..4   the "plop" of a foam dart leaving the barrel
- Voters/Voter_KnockOut_1..4  the "bonk" of a voter going down
- Guards/Guard_Spotted_1..3   a short alert when a guard sees the player with a weapon
- Guards/Guard_Taser_1..3     the "zzzt" of the taser
- Guards/Guard_Caught_1..3    a guard's whistle: caught (a penalty or the arrest)

Every clip is 44.1 kHz, 16 bit, mono, peak 0.89 like the hammer squeaks (#3569), and as
loud as they are where it sounds (the RMS of its loud part, LoudRms); the spray loop is
quieter, it runs for as long as the trigger is held.

    python3 Tools/sfx_a.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import sys
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
PEAK = 0.89
LOUD_RMS = 0.28


def t_axis(seconds):
    return np.arange(int(SR * seconds)) / SR


def band(x, low=None, high=None, order=4):
    if low and high:
        sos = butter(order, [low, high], btype="band", fs=SR, output="sos")
    elif low:
        sos = butter(order, low, btype="high", fs=SR, output="sos")
    else:
        sos = butter(order, high, btype="low", fs=SR, output="sos")
    return sosfilt(sos, x)


def decay(t, tau, attack=0.002):
    env = np.exp(-t / tau)
    if attack > 0:
        env *= np.clip(t / attack, 0.0, 1.0)
    return env


def chirp(t, f0, f1, glide):
    """Phase of a tone gliding exponentially from f0 to f1 within glide seconds."""
    k = np.clip(t / glide, 0.0, 1.0)
    freq = f0 * (f1 / f0) ** k
    return 2 * np.pi * np.cumsum(freq) / SR


def fade_out(x, seconds=0.01):
    n = min(len(x), int(SR * seconds))
    x[-n:] *= np.linspace(1.0, 0.0, n)
    return x


def loudness(x):
    """RMS of the loud part (frames above -30 dB of the peak), as measured on the squeaks."""
    frame = 1024
    peak = np.max(np.abs(x)) or 1.0
    y = x / peak
    rms = np.array([np.sqrt(np.mean(y[i:i + frame] ** 2)) for i in range(0, max(1, len(y) - frame), frame)])
    loud = rms[rms > 0.03]
    return float(np.sqrt(np.mean(loud ** 2))) if len(loud) else 0.0


def master(x, target=LOUD_RMS):
    """Peak PEAK and, by a soft saturation, about the target loudness - never louder than it."""
    x = x / (np.max(np.abs(x)) or 1.0)
    drive = 1.0
    for _ in range(40):
        y = np.tanh(x * drive) / np.tanh(drive)
        if loudness(y) >= target:
            break
        drive *= 1.15
    y = np.tanh(x * drive) / np.tanh(drive)
    return y * PEAK


def fist_hit(rng):
    t = t_axis(0.26)
    f0 = rng.uniform(120, 160)
    body = np.sin(chirp(t, f0, f0 * 0.4, 0.12)) * decay(t, rng.uniform(0.05, 0.07), 0.003)
    thud = band(rng.standard_normal(len(t)), high=rng.uniform(700, 1100)) * decay(t, 0.025, 0.001)
    cloth = band(rng.standard_normal(len(t)), 2000, 6000) * decay(t, 0.012, 0.0005)
    x = 1.0 * body + 0.9 * thud / np.max(np.abs(thud)) + 0.12 * cloth / np.max(np.abs(cloth))
    return fade_out(master(x))


def water_spray(rng, seconds=1.4, cross=0.25):
    n = int(SR * seconds)
    m = n + int(SR * cross)
    t = np.arange(m) / SR
    hiss = band(rng.standard_normal(m), 1400, 7500)
    low = band(rng.standard_normal(m), 300, 1200) * 0.35
    flutter = 1.0 + 0.22 * band(rng.standard_normal(m), high=12, order=2) / 0.05
    flutter = np.clip(flutter, 0.6, 1.4)
    drops = np.zeros(m)
    for start in rng.uniform(0, seconds + cross - 0.02, int(seconds * 18)):
        i = int(start * SR)
        k = np.arange(int(0.012 * SR))
        drops[i:i + len(k)] += np.sin(2 * np.pi * rng.uniform(1800, 3800) * k / SR) * np.exp(-k / (0.003 * SR)) * rng.uniform(0.3, 1.0)
    x = (hiss / np.max(np.abs(hiss)) + low / np.max(np.abs(low)) * 0.35) * flutter + 0.25 * drops
    # Seamless loop: the tail beyond the loop fades into its start (equal power).
    c = int(SR * cross)
    head, body, tail = x[:c], x[c:n], x[n:]
    w = np.linspace(0.0, 1.0, c)
    looped = np.concatenate([head * np.sqrt(w) + tail * np.sqrt(1 - w), body])
    return master(looped, target=0.2)


def blaster_shot(rng):
    t = t_axis(0.22)
    f0 = rng.uniform(650, 850)
    pop = np.sin(chirp(t, f0, rng.uniform(170, 230), 0.06)) * decay(t, rng.uniform(0.03, 0.045), 0.0015)
    click = band(rng.standard_normal(len(t)), 2000, 7000) * decay(t, 0.004, 0.0003)
    air = band(rng.standard_normal(len(t)), high=1500) * decay(t, 0.04, 0.004)
    x = pop + 0.5 * click / np.max(np.abs(click)) + 0.25 * air / np.max(np.abs(air))
    return fade_out(master(x))


def knock_out(rng):
    t = t_axis(0.5)
    f0 = rng.uniform(360, 480)
    drop = 0.85
    bonk = (np.sin(chirp(t, f0, f0 * drop, 0.2)) * decay(t, 0.12, 0.001)
            + 0.5 * np.sin(chirp(t, f0 * 2.76, f0 * 2.76 * drop, 0.2)) * decay(t, 0.05, 0.001)
            + 0.25 * np.sin(chirp(t, f0 * 5.4, f0 * 5.4 * drop, 0.2)) * decay(t, 0.025, 0.001))
    thud = np.sin(chirp(t, 110, 60, 0.1)) * decay(t, 0.07, 0.002)
    x = bonk + 0.6 * thud
    return fade_out(master(x))


def tone(t, freq, length, start):
    """A soft square-ish beep of length seconds from start on."""
    on = (t >= start) & (t < start + length)
    local = t - start
    env = np.clip(local / 0.005, 0, 1) * np.clip((start + length - t) / 0.04, 0, 1) * on
    phase = 2 * np.pi * freq * local
    return (np.sin(phase) + 0.3 * np.sin(3 * phase) + 0.12 * np.sin(5 * phase)) * env


def guard_spotted(rng, variant):
    t = t_axis(0.36)
    base = [880.0, 830.6, 932.3][variant]
    if variant == 2:
        x = tone(t, base, 0.06, 0.0) + tone(t, base * 1.26, 0.06, 0.08) + tone(t, base * 1.5, 0.17, 0.16)
    else:
        step = 1.5 if variant == 0 else 2.0
        x = tone(t, base, 0.09, 0.0) + tone(t, base * step, 0.17, 0.12)
    return fade_out(master(x, target=0.26))


def guard_taser(rng):
    t = t_axis(0.62)
    f = rng.uniform(85, 110)
    saw = 2 * ((t * f) % 1.0) - 1 + 0.6 * (2 * ((t * f * 2.01) % 1.0) - 1)
    gate = (band(rng.standard_normal(len(t)), high=45, order=2) > -0.02).astype(float)
    gate = band(gate, high=400, order=2)
    crackle = band(rng.standard_normal(len(t)), 1200, 7000) * (rng.random(len(t)) < 0.02) * 6
    crackle = band(crackle, 900, 9000)
    env = np.clip(t / 0.01, 0, 1) * np.clip((0.62 - t) / 0.12, 0, 1)
    x = (0.8 * saw * (0.55 + 0.45 * gate) + 0.5 * crackle / (np.max(np.abs(crackle)) or 1)) * env
    return fade_out(master(np.tanh(2.0 * x)))


def guard_caught(rng):
    t = t_axis(0.78)
    carrier = rng.uniform(2700, 3100)
    trill = rng.uniform(24, 32)

    def blast(start, length):
        on = (t >= start) & (t < start + length)
        local = t - start
        env = np.clip(local / 0.012, 0, 1) * np.clip((start + length - t) / 0.03, 0, 1) * on
        freq = carrier + 140 * np.sign(np.sin(2 * np.pi * trill * local)) * 0.5 + 70 * np.sin(2 * np.pi * trill * local)
        phase = 2 * np.pi * np.cumsum(freq) / SR
        return np.sin(phase) * env

    x = blast(0.0, 0.16) + blast(0.24, 0.5)
    breath = band(rng.standard_normal(len(t)), carrier * 0.8, carrier * 1.25) * 0.12 * (np.abs(x) > 0.01)
    return fade_out(master(x + breath, target=0.27))


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    rng = np.random.default_rng(35903591)
    clips = {}
    for i in range(4):
        clips[f"Fists/Fist_Hit_{i + 1}.wav"] = fist_hit(rng)
    for i in range(2):
        clips[f"WaterGun/WaterGun_Spray_{i + 1}.wav"] = water_spray(rng)
    for i in range(4):
        clips[f"Blaster/Blaster_Shot_{i + 1}.wav"] = blaster_shot(rng)
    for i in range(4):
        clips[f"Voters/Voter_KnockOut_{i + 1}.wav"] = knock_out(rng)
    for i in range(3):
        clips[f"Guards/Guard_Spotted_{i + 1}.wav"] = guard_spotted(rng, i)
    for i in range(3):
        clips[f"Guards/Guard_Taser_{i + 1}.wav"] = guard_taser(rng)
    for i in range(3):
        clips[f"Guards/Guard_Caught_{i + 1}.wav"] = guard_caught(rng)

    for name, x in clips.items():
        write(os.path.join(out, name), x)
        print(f"{name}: {len(x) / SR:.2f} s, loudness {loudness(x):.3f}")


if __name__ == "__main__":
    main()
