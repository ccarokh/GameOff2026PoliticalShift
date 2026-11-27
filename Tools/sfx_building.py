"""
The A sounds of the building and its things (#3593), made by this script like the fight and
guard sounds of Tools/sfx_a.py, whose helpers it uses - no recordings, no third-party samples:

- Clock/Clock_PunchIn_1..3     the time clock stamps a card and rings: "ka-chunk, ding"
- Clock/Clock_PunchOut_1..3    the stamp of punching out: "ka-chunk", no bell
- Clock/Clock_Alert_1..3       a soft two-tone chime: nothing left to do
- Door/Door_Open_1..3          the automatic glass door slides open: motor and air
- Door/Door_Close_1..3         ... and slides shut, with the soft bump of its seal
- Cola/Cola_Coin_1..3          a coin goes in and rolls down
- Cola/Cola_CanDrop_1..3       the can lands in the tray behind the flap
- Cola/Cola_CanOpen_1..3       the can is opened: "pssht"
- Microwave/Microwave_Hum_1..3 the hum while it runs, a seamless loop
- Microwave/Microwave_Pop_1..3 the egg pops

Every clip is 44.1 kHz, 16 bit, mono, peak 0.89 and as loud as the hammer squeaks (#3569),
like the clips of sfx_a.py; the hum is a quiet loop, the chime and the door are quieter too
(their volume in the SfxLibrary turns them down further).

    python3 Tools/sfx_building.py [output folder, default Assets/Game/Audio/SFX]
"""
import os
import sys

import numpy as np

from sfx_a import SR, band, chirp, decay, fade_out, loudness, master, t_axis, write


def ring(t, freqs, taus, start=0.0, amps=None):
    """Struck metal: inharmonic partials, each with its own decay, from start on."""
    local = t - start
    on = local >= 0
    x = np.zeros(len(t))
    for i, (f, tau) in enumerate(zip(freqs, taus)):
        a = amps[i] if amps else 1.0 / (i + 1)
        x += a * np.sin(2 * np.pi * f * local) * np.exp(-np.clip(local, 0, None) / tau) * on
    return x


def click(t, start, tau, low, high, rng):
    """A short filtered noise click from start on."""
    local = t - start
    env = np.exp(-np.clip(local, 0, None) / tau) * (local >= 0) * np.clip(local / 0.0003, 0, 1)
    n = band(rng.standard_normal(len(t)), low, high)
    return n / (np.max(np.abs(n)) or 1) * env


def thump(t, start, f0, f1, tau):
    local = np.clip(t - start, 0, None)
    return np.sin(chirp(local, f0, f1, 0.08)) * np.exp(-local / tau) * (t >= start) * np.clip(local / 0.002, 0, 1)


def clock_stamp(rng, bell):
    t = t_axis(0.75 if bell else 0.4)
    lever = click(t, 0.0, 0.006, 1500, 6000, rng) * 0.5
    at = rng.uniform(0.07, 0.1)
    chunk = (thump(t, at, rng.uniform(150, 180), 75, 0.05)
             + 0.5 * click(t, at, 0.012, 300, 2500, rng)
             + 0.35 * ring(t, [1180 * rng.uniform(0.97, 1.03), 2870, 4130], [0.03, 0.02, 0.012], at))
    x = lever + chunk
    if bell:
        b = rng.uniform(1650, 1800)
        x += 0.45 * ring(t, [b, b * 2.76, b * 5.4], [0.32, 0.12, 0.05], at + 0.1, [1.0, 0.35, 0.12])
    else:
        x += 0.35 * click(t, at + rng.uniform(0.12, 0.16), 0.008, 1200, 5000, rng)
    return fade_out(master(x))


def clock_alert(rng, variant):
    t = t_axis(0.95)
    high, low = [(1046.5, 784.0), (987.8, 740.0), (1108.7, 830.6)][variant]
    x = (ring(t, [high, high * 2.0, high * 3.0], [0.35, 0.15, 0.08], 0.0, [1.0, 0.25, 0.08])
         + ring(t, [low, low * 2.0, low * 3.0], [0.3, 0.14, 0.08], 0.26, [1.0, 0.25, 0.08]))
    return fade_out(master(x, target=0.22), 0.05)


def door(rng, opening):
    length = 0.62
    t = t_axis(length)
    # Air and rollers: noise swept up when it opens, down when it closes.
    sweep = np.linspace(0, 1, len(t)) if opening else np.linspace(1, 0, len(t))
    air = band(rng.standard_normal(len(t)), 250, 2600)
    air *= (0.35 + 0.65 * sweep) * np.sin(np.pi * np.clip(t / 0.52, 0, 1)) ** 0.6
    rollers = band(rng.standard_normal(len(t)), high=180) * (1 + 0.4 * np.sin(2 * np.pi * rng.uniform(17, 23) * t))
    rollers *= np.clip(t / 0.05, 0, 1) * np.clip((0.52 - t) / 0.08, 0, 1)
    # The motor: a low whine that rises while it moves.
    f0 = rng.uniform(170, 200)
    motor = np.sin(chirp(t, f0, f0 * (1.35 if opening else 0.85), 0.5)) * np.clip(t / 0.06, 0, 1) * np.clip((0.5 - t) / 0.1, 0, 1)
    x = (air / (np.max(np.abs(air)) or 1) + 0.6 * rollers / (np.max(np.abs(rollers)) or 1) + 0.25 * motor)
    # The end: open it stops on its buffer, shut its rubber seal meets the other leaf.
    stop = 0.5
    x += (0.45 if opening else 0.8) * thump(t, stop, rng.uniform(95, 120), 55, 0.06)
    if not opening:
        x += 0.25 * click(t, stop, 0.02, 200, 900, rng)
    return fade_out(master(x, target=0.22), 0.04)


def coin(rng):
    t = t_axis(0.7)
    f = rng.uniform(3100, 3400)
    x = 0.8 * ring(t, [f, f * 1.47, f * 2.09, f * 2.71], [0.05, 0.04, 0.03, 0.02], 0.0)
    x += 0.4 * click(t, 0.0, 0.004, 2000, 9000, rng)
    # It rolls down the chute: ticks coming closer together, then it lands.
    at = rng.uniform(0.1, 0.13)
    gap = 0.07
    while at < 0.52 and gap > 0.012:
        x += rng.uniform(0.2, 0.35) * ring(t, [f * rng.uniform(0.85, 1.05), f * 1.6], [0.012, 0.008], at)
        at += gap
        gap *= 0.82
    x += 0.5 * thump(t, at + 0.02, 420, 260, 0.03) + 0.4 * ring(t, [f * 0.9, f * 1.4], [0.04, 0.025], at + 0.02)
    return fade_out(master(x))


def can_drop(rng):
    t = t_axis(0.45)
    hit = (thump(t, 0.0, rng.uniform(130, 160), 70, 0.06)
           + 0.55 * ring(t, [rng.uniform(560, 640), rng.uniform(1350, 1550), 2900], [0.06, 0.035, 0.015], 0.0)
           + 0.4 * click(t, 0.0, 0.01, 400, 4000, rng))
    bounce = rng.uniform(0.09, 0.12)
    hit += 0.35 * (thump(t, bounce, 160, 90, 0.03) + 0.5 * ring(t, [600, 1450], [0.03, 0.02], bounce))
    flap = 0.25 * click(t, rng.uniform(0.02, 0.04), 0.03, 150, 900, rng)
    return fade_out(master(hit + flap))


def can_open(rng):
    t = t_axis(0.6)
    tab = click(t, 0.0, 0.003, 2500, 9000, rng) + 0.4 * ring(t, [rng.uniform(1900, 2300)], [0.01], 0.0)
    hiss = band(rng.standard_normal(len(t)), 2800, 10000)
    hiss = hiss / (np.max(np.abs(hiss)) or 1) * np.clip((t - 0.015) / 0.01, 0, 1) * np.exp(-np.clip(t - 0.03, 0, None) / rng.uniform(0.12, 0.17))
    fizz = (rng.random(len(t)) < 0.004) * rng.standard_normal(len(t))
    fizz = band(fizz, 3000, 9000) * np.exp(-t / 0.35) * 3
    return fade_out(master(0.7 * tab + hiss + 0.3 * fizz))


def microwave_hum(rng, seconds=0.95, cross=0.25):
    n = int(SR * seconds)
    m = n + int(SR * cross)
    t = np.arange(m) / SR
    mains = rng.uniform(99, 101)
    hum = sum(a * np.sin(2 * np.pi * mains * k * t + rng.uniform(0, 6.28)) for k, a in [(1, 1.0), (2, 0.45), (3, 0.3), (5, 0.12)])
    fan = band(rng.standard_normal(m), 150, 1400)
    fan = fan / (np.max(np.abs(fan)) or 1) * (1 + 0.15 * np.sin(2 * np.pi * rng.uniform(6, 8) * t))
    rattle = band(rng.standard_normal(m), 900, 3000) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * mains * t)))
    x = 0.7 * hum / np.max(np.abs(hum)) + 0.45 * fan + 0.06 * rattle / (np.max(np.abs(rattle)) or 1)
    c = int(SR * cross)
    head, body, tail = x[:c], x[c:n], x[n:]
    w = np.linspace(0.0, 1.0, c)
    looped = np.concatenate([head * np.sqrt(w) + tail * np.sqrt(1 - w), body])
    return master(looped, target=0.16)


def egg_pop(rng):
    t = t_axis(0.6)
    pop = (thump(t, 0.0, rng.uniform(260, 320), 70, 0.05)
           + 0.8 * click(t, 0.0, 0.008, 300, 5000, rng))
    splat = np.zeros(len(t))
    for start in rng.uniform(0.01, 0.25, 26):
        splat += rng.uniform(0.2, 0.6) * click(t, start, rng.uniform(0.005, 0.015), 500, 3500, rng)
    wet = band(rng.standard_normal(len(t)), 400, 2500) * np.exp(-t / 0.12) * np.clip(t / 0.005, 0, 1)
    door = 0.35 * click(t, rng.uniform(0.03, 0.05), 0.02, 200, 1500, rng)
    return fade_out(master(pop + 0.5 * splat + 0.4 * wet / (np.max(np.abs(wet)) or 1) + door))


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Game", "Audio", "SFX")
    rng = np.random.default_rng(3593)
    clips = {}
    for i in range(3):
        clips[f"Clock/Clock_PunchIn_{i + 1}.wav"] = clock_stamp(rng, True)
    for i in range(3):
        clips[f"Clock/Clock_PunchOut_{i + 1}.wav"] = clock_stamp(rng, False)
    for i in range(3):
        clips[f"Clock/Clock_Alert_{i + 1}.wav"] = clock_alert(rng, i)
    for i in range(3):
        clips[f"Door/Door_Open_{i + 1}.wav"] = door(rng, True)
    for i in range(3):
        clips[f"Door/Door_Close_{i + 1}.wav"] = door(rng, False)
    for i in range(3):
        clips[f"Cola/Cola_Coin_{i + 1}.wav"] = coin(rng)
    for i in range(3):
        clips[f"Cola/Cola_CanDrop_{i + 1}.wav"] = can_drop(rng)
    for i in range(3):
        clips[f"Cola/Cola_CanOpen_{i + 1}.wav"] = can_open(rng)
    for i in range(3):
        clips[f"Microwave/Microwave_Hum_{i + 1}.wav"] = microwave_hum(rng)
    for i in range(3):
        clips[f"Microwave/Microwave_Pop_{i + 1}.wav"] = egg_pop(rng)

    for name, x in clips.items():
        write(os.path.join(out, name), x)
        print(f"{name}: {len(x) / SR:.2f} s, loudness {loudness(x):.3f}")


if __name__ == "__main__":
    main()
