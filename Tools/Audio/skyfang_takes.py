"""python skyfang_takes.py <drafts folder> <out folder> [a|b|c]   Turns the picked ElevenLabs takes into Skyfang's game clips:
trimmed, level set, mono 44.1 kHz. a|b|c picks the music of her shop entrance (c is in the game); Entrance_<x>.wav is that entrance mixed for listening."""
import sys, os, numpy as np
from math import gcd
from scipy.io import wavfile
from scipy.signal import butter, sosfiltfilt, resample_poly
SRC, OUT = sys.argv[1:3]; PICK = sys.argv[3] if len(sys.argv) > 3 else 'c'; SR = 44100; os.makedirs(OUT, exist_ok=True)


def load(name, high=0):
    r, x = wavfile.read(f'{SRC}/{name}.wav'); x = x.astype(float) / 32768; x = x.mean(1) if x.ndim > 1 else x
    x = resample_poly(x, SR // gcd(SR, r), r // gcd(SR, r))
    return sosfiltfilt(butter(2, high, 'high', fs=SR, output='sos'), x) if high else x
def loudness(x): n = SR // 20; return max(np.sqrt(np.mean(x[i:i + n] ** 2)) for i in range(0, max(1, len(x) - n), n // 4))
def level(x, loud): x = x * loud / loudness(x); p = np.abs(x).max(); return x if p < .9 else np.tanh(x / p * 1.3) / np.tanh(1.3) * .9
def cut(x, loud, most=9., tail=.03):
    """From just before the first sound to where it has died away."""
    n = SR // 200; e = np.sqrt([np.mean(x[i:i + n] ** 2) for i in range(0, len(x) - n, n)]); live = np.nonzero(e > .02 * e.max())[0]
    x = x[max(0, live[0] * n - n):min(len(x), (live[-1] + 1) * n)][:int(SR * most)].copy()
    k = min(len(x), int(SR * tail)); x[-k:] *= np.linspace(1, 0, k); return level(x, loud)
def seamless(x, loud, over=.2):
    """The end melts into the start, so the clip can loop."""
    k = int(SR * over); u = np.linspace(0, np.pi / 2, k); y = x[:-k].copy(); y[:k] = x[:k] * np.sin(u) + x[-k:] * np.cos(u); return level(y, loud)
def save(name, x): wavfile.write(f'{OUT}/{name}.wav', SR, np.round(x * 32767).astype(np.int16)); print(f'{name:10} {len(x) / SR:.2f} s  loud {loudness(x):.2f}  peak {np.abs(x).max():.2f}'); return x


save('Launch', cut(load('01_cartoon_spring_boing'), .36)); save('Glide', seamless(load('02_gio_luon_b'), .20))
save('Rumble', cut(load('05_ca_rinh_c'), .42)); save('Breach', cut(load('06_ca_nuot_xe_b'), .46))
save('Bite', cut(load('n_dino_v2a')[int(.12 * SR):], .42, .5, .08) * .55); save('Ride', seamless(load('07_cuoi_ca_a'), .20)); save('Toss', cut(load('09_hat_len_dap_c'), .34))

# Her shop entrance: 100 BPM funk. The bar that starts at 7.21 s of the track falls on her landing (1.667 s), its last hit on the final pose;
# a record scratch holds the breath before the landing. The sounds of her moves lie on top.
def funk(track):
    x = load(track); at = lambda s: int(s * SR); drop = at(7.205); lead = 1.667 - START
    y = np.concatenate([np.zeros(at(lead)), x[drop:at(10.9)]]); y /= loudness(y) / .34
    k = at(lead - .30); a = x[drop - at(lead):drop - at(lead) + k] * (.24 / loudness(x[drop - at(lead):drop])); a[:at(.04)] *= np.linspace(0, 1, at(.04)); a[-at(.01):] *= np.linspace(1, 0, at(.01)); y[:k] += a
    z = level(cut(load('v_scratch_a'), .3, .28, .02), .22); y[k:k + len(z)] += z; y[-at(.3):] *= np.linspace(1, 0, at(.3))
    return np.where(np.abs(y) > .75, np.sign(y) * (.75 + .2 * np.tanh((np.abs(y) - .75) / .2)), y)
START = .467
menu = dict(MenuFunk=funk(dict(a='nhac_funk1', b='nhac_funk2', c='nhac_funk3')[PICK]), MenuSwim=cut(load('s1_nuoc_a'), .14), MenuWings=cut(load('v_canh_a'), .34), MenuSwoop=cut(load('v_lao_b'), .22),
            MenuLand=cut(load('v_dap_b'), .42), MenuSkid=cut(load('v_truot_b'), .18, .45, .1), MenuSplash=cut(load('v_nuoc_a'), .22, .8, .3), MenuDive=cut(load('v_lan_b'), .2), MenuSnap=level(cut(load('v_bup_a'), .1, .25), .16))
for k, x in menu.items(): save(k, x)
# Same list as SkyfangTide.Cues: seconds, sound, gain, pitch.
CUES = [(.10, 'MenuSwim', .5, 1), (START, 'MenuFunk', 1, 1), (.62, 'MenuWings', .8, 1), (.80, 'MenuSwoop', .7, 1), (1.667, 'MenuLand', .8, 1), (1.71, 'MenuSkid', .6, 1),
        (1.72, 'MenuSplash', .8, 1), (2.15, 'MenuDive', .7, 1), (3.44, 'MenuSnap', 1, 1), (3.67, 'MenuSnap', 1, 1.15)]
y = np.zeros(SR * 5)
for at, name, gain, pitch in CUES:
    x = menu[name]; x = np.interp(np.arange(0, len(x) - 1, pitch), np.arange(len(x)), x) * gain; i = int(at * SR); x = x[:len(y) - i]; y[i:i + len(x)] += x
save('Entrance_' + PICK, np.tanh(y) * .95)
