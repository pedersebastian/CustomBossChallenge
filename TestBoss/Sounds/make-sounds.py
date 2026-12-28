"""Makes the test boss's two tracks: a few notes each, short so a test sees one start over.

    python TestBoss/Sounds/make-sounds.py
"""
import math
import pathlib
import struct
import wave

RATE = 8000


def track(name, notes, seconds):
    samples = []
    for note in notes:
        count = int(RATE * seconds)
        for i in range(count):
            fade = min(1, i / 200, (count - i) / 200)
            samples.append(int(5000 * fade * math.sin(2 * math.pi * note * i / RATE)))
    with wave.open(str(pathlib.Path(__file__).with_name(name)), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(struct.pack(f"<{len(samples)}h", *samples))


track("TestBossTheme.wav", [220, 262, 330, 262], 0.75)
track("TestBossRage.wav", [330, 311, 330, 392], 0.4)
