"""
The music tracks besides "Local Forecast - Elevator" (#3599), all by Kevin MacLeod (incompetech.com,
CC BY 4.0, see CREDITS.md), cut for the game (#3646):

- Music/Presenterator.ogg   the main menu
- Music/SneakySnitch.ogg    the counting night (#3651)
- Music/AirportLounge.ogg   the day, by turns with Local Forecast - Elevator

Each clip is its track from the start up to a little after the end of its loop (LOOP_END +
TAIL), so the game (Music.cs) can cross over from the loop's end back to its start without a
seam - the clip itself never loops. The loop points are where the track repeats itself: found
by comparing its mel spectrogram 8 s after the start with 8 s after the end (correlation 0.96
Presenterator, 0.98 Airport Lounge), whole phrases apart; "Sneaky Snitch" (87 bpm) loops 32 bars,
from the downbeat of bar 5 to that of bar 37, where its tune comes round again (#3651). Ogg Vorbis,
stereo, 44.1 kHz; Unity normalises it on import (peak), the game evens out the loudness (Music.Tracks).

    python3 Tools/music_tracks.py <folder with the MP3s of incompetech.com> [output, default Assets/Game/Resources/Music]
"""
import os
import subprocess
import sys

TAIL = 1.5

# (MP3 of incompetech.com, clip, loop start s, loop end s)
TRACKS = [
    ("Presenterator.mp3", "Presenterator.ogg", 1.927, 90.540),
    ("Sneaky Snitch.mp3", "SneakySnitch.ogg", 11.054, 99.330),
    ("Airport Lounge.mp3", "AirportLounge.ogg", 43.746, 102.823),
]


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)

    source = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join("Assets", "Game", "Resources", "Music")
    os.makedirs(out, exist_ok=True)
    for mp3, clip, start, end in TRACKS:
        target = os.path.join(out, clip)
        subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", os.path.join(source, mp3),
                        "-t", f"{end + TAIL:.3f}", "-ar", "44100", "-ac", "2",
                        "-af", f"afade=t=out:st={end + TAIL - 0.3:.3f}:d=0.3",
                        "-c:a", "libvorbis", "-q:a", "5", target], check=True)
        print(f"{target}: loop {start:.3f} .. {end:.3f} s, clip {end + TAIL:.1f} s")


if __name__ == "__main__":
    main()
