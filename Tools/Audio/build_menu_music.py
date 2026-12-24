"""生成原创合成循环音乐；默认菜单，传入 game 生成游戏曲目。无第三方素材或依赖。"""
from array import array
from math import exp, pi, sin
from pathlib import Path
import sys
import wave

RATE = 44100
game = len(sys.argv) > 1 and sys.argv[1] == 'game'
BEAT = 0.48 if game else 0.6
SECONDS = 32 * BEAT
frames = round(SECONDS * RATE)
left = array('f', [0.0]) * frames
right = array('f', [0.0]) * frames


def note(start, beats, midi, gain, pan=0.0, pad=False):
    duration = beats * BEAT
    offset = round(start * BEAT * RATE)
    frequency = 440 * 2 ** ((midi - 69) / 12)
    for i in range(min(round(duration * RATE), frames - offset)):
        t = i / RATE
        attack = min(1, t / (0.14 if pad else 0.008))
        release = min(1, (duration - t) / (0.2 if pad else 0.07))
        envelope = attack * release * (1 if pad else exp(-3 * t / duration))
        angle = 2 * pi * frequency * t
        tone = sin(angle) + (0.08 if pad else 0.2) * sin(2 * angle) + 0.05 * sin(3 * angle)
        value = gain * envelope * tone
        left[offset + i] += value * (1 - max(0, pan))
        right[offset + i] += value * (1 + min(0, pan))


roots = ([48, 43, 45, 41] if game else [45, 41, 48, 43]) * 2
melody = ([72, 76, 79, 84, 83, 79, 74, 79, 81, 76, 79, 81, 77, 81, 84, 81,
           84, 79, 76, 79, 83, 86, 83, 79, 81, 79, 76, 72, 77, 76, 72, 74] if game else
          [76, 79, 81, 79, 77, 76, 72, 76, 79, 76, 74, 72, 74, 79, 77, 74,
           76, 79, 84, 81, 81, 79, 77, 76, 79, 76, 74, 72, 74, 71, 69, 71])
for bar, root in enumerate(roots):
    start = bar * 4
    third = 3 if root == 45 else 4
    chord = [root + 12, root + 12 + third, root + 19]
    for j, pitch in enumerate(chord):
        note(start, 3.95, pitch, 0.018, (j - 1) * 0.45, pad=True)
    for beat in range(4):
        note(start + beat, 0.85, root if beat % 2 == 0 else root + 7, 0.04)
        note(start + beat, 0.95, melody[start + beat], 0.045, 0.15)
    for step in range(8):
        note(start + step * 0.5, 0.42, chord[step % 3] + 12, 0.013, -0.35)

pcm = array('h')
for l, r in zip(left, right):
    pcm.extend((round(max(-1, min(1, l)) * 32767), round(max(-1, min(1, r)) * 32767)))
if sys.byteorder != 'little':
    pcm.byteswap()
target = Path(__file__).resolve().parents[2] / 'Assets/ShellGF/Audio' / ('GameMusic.wav' if game else 'MenuMusic.wav')
with wave.open(str(target), 'wb') as output:
    output.setnchannels(2)
    output.setsampwidth(2)
    output.setframerate(RATE)
    output.writeframes(pcm.tobytes())
print(f'{target}: {SECONDS:.1f}s, stereo PCM, peak {max(map(abs, pcm)) / 32767:.3f}')
