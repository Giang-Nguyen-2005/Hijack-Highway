"""python comic_takes.py <drafts folder> <out folder>   Cuts the picked ElevenLabs takes into the shared comic sounds
(Assets/Resources/Audio/Comic, played by AudioService.Comic): trimmed, without the rumble a phone cannot play, level set, mono 44.1 kHz.
Drafts are named w_<name>_<a..f>.wav; AudioDrafts/gen6.py, gen7.py, gen9.py, gen10.py and gen11.py make them. TAKES says which take is in the game."""
import sys, os, numpy as np
from math import gcd
from scipy.io import wavfile
from scipy.signal import butter, resample_poly, sosfiltfilt
SR = 44100
# game clip: draft, take, loudness, longest length in seconds
TAKES = dict(NearMiss=('suyt', 'c', .30, .7), Pickup=('nhat', 'c', .30, .8), Skill=('kynang', 'a', .34, 1.),
             Title=('bang', 'c', .36, 1.), Mission=('nhiemvu', 'a', .30, 1.5), Win=('thang', 'b', .34, 2.5), Throw=('nem', 'a', .28, .6),
             Safe=('ket', 'a', .40, 1.), Snow=('tuyet', 'c', .36, .7), Boom=('no', 'c', .40, 1.4), Yell=('het', 'c', .32, 1.2),
             Count=('dem', 'a', .28, .6), Spring=('nhun', 'e', .34, .8), Wings=('canhdu', 'c', .32, .8),
             Step=('buoc', 'b', .26, .25), Toss=('tung', 'd', .24, .45), Catch=('bat', 'a', .28, .5), Spill=('vo', 'b', .32, 1.3),
             Munch=('nhai', 'a', .30, .7), Wipe=('lau', 'a', .22, .5), Land=('dap2', 'b', .34, .5),
             Spin=('xoay', 'a', .28, .6), Finger=('chiu', 'c', .30, .5), Cluck=('ga', 'c', .32, 1.), Flap=('canhga', 'a', .28, .6),
             Flex=('co', 'c', .28, .32), Punch=('dam', 'f', .38, .4), Goggles=('kinh', 'b', .22, .15), Chest=('ruong', 'e', .32, 1.3),
             # the officer of the lobby has no voice, his moves sound like an old cartoon
             CopRun=('cschay', 'a', .30, 1.4), CopHug=('csom', 'a', .28, .7), CopHuh=('csngo', 'a', .30, .7), CopPop=('csmu', 'b', .36, .3), CopJump=('csgiat', 'a', .30, .6))
# The officer's whistle, "tuyt tuyt": short pieces of one long blast (drafts w_tuyt_<a..d>.wav, the letter is the whistle).
# Each toot: start, length, pitch at its start and end. The last entry is the loudness.
TOOTS = dict(Whistle=([(0, .12, .92, 1.), (.19, .30, .96, 1.05)], .30))
WHISTLE = 'a'
# Through a ring: a gust under a second sound. draft, take, share, start in seconds
RINGS = dict(a=[('vongvut', 'b', .6, 0), ('vongarp', 'b', 1., .03)], b=[('vongvut', 'b', .7, 0), ('vongcoi', 'a', .8, 0)],
             c=[('vonggiay', 'c', 1., 0), ('vongpop', 'a', .7, .05)], d=[('vongvut', 'c', .7, 0), ('vongarp', 'c', .9, .02)])
RING = 'a'


def load(path):
    r, x = wavfile.read(path); x = x.astype(float) / 32768; x = x.mean(1) if x.ndim > 1 else x
    return sosfiltfilt(butter(2, 110, 'high', fs=SR, output='sos'), resample_poly(x, SR // gcd(SR, r), r // gcd(SR, r)))
def loudness(x): n = SR // 20; return max(np.sqrt(np.mean(x[i:i + n] ** 2)) for i in range(0, max(1, len(x) - n), n // 4))
def cut(x, loud, most):
    """From just before the first sound to where it has died away, at the asked loudness."""
    n = SR // 200; e = np.sqrt([np.mean(x[i:i + n] ** 2) for i in range(0, len(x) - n, n)]); live = np.nonzero(e > .012 * e.max())[0]
    x = x[max(0, live[0] * n - n // 2):min(len(x), (live[-1] + 1) * n)][:int(SR * most)].copy()
    k = min(len(x), int(SR * .05)); x[-k:] *= np.linspace(1, 0, k)
    x *= loud / loudness(x); p = np.abs(x).max(); return x if p < .9 else np.tanh(x / p * 1.3) / np.tanh(1.3) * .9
def toots(src, name, letter):
    blast = load(f'{src}/w_tuyt_{letter}.wav'); blast = blast[int(.12 * SR):int(.62 * SR)]; marks, loud = TOOTS[name]
    out = np.zeros(int(SR * (max(a + d for a, d, *_ in marks) + .01)))
    for at, long, low, high in marks:
        n = int(long * SR); where = np.cumsum(np.linspace(low, high, n)) % (len(blast) - 1)
        x = np.interp(where, np.arange(len(blast)), blast) * np.minimum(1, np.minimum(np.arange(n) / (.008 * SR), np.arange(n)[::-1] / (.02 * SR)))
        out[int(at * SR):int(at * SR) + n] += x
    return cut(out, loud, 9)
def layers(src, table, loud):
    parts = [(cut(load(f'{src}/w_{d}_{k}.wav'), share * .3, 1.), int(at * SR)) for d, k, share, at in table]
    out = np.zeros(max(len(x) + at for x, at in parts))
    for x, at in parts: out[at:at + len(x)] += x
    return cut(out, loud, 1.)
def take(src, name, letter=None):
    if name == 'Ring': return layers(src, RINGS[letter or RING], .32)
    if name in TOOTS: return toots(src, name, letter or WHISTLE)
    draft, own, loud, most = TAKES[name]; return cut(load(f'{src}/w_{draft}_{letter or own}.wav'), loud, most)
def save(path, x): wavfile.write(path, SR, np.round(x * 32767).astype(np.int16))


if __name__ == '__main__':
    src, out = sys.argv[1:3]; os.makedirs(out, exist_ok=True)
    for name in [*TAKES, 'Ring', *TOOTS]:
        x = take(src, name); save(f'{out}/{name}.wav', x); print(f'{name:9} {len(x) / SR:.2f} s  loud {loudness(x):.2f}  peak {np.abs(x).max():.2f}')
