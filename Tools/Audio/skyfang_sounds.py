"""python skyfang_sounds.py <Assets/Resources/Audio/Skyfang>   Sounds of Skyfang Striker's shark skill, made from noise and sine waves."""
import sys, os, numpy as np
from scipy.signal import butter, sosfilt
from scipy.io import wavfile
SR, OUT = 44100, sys.argv[1]; os.makedirs(OUT, exist_ok=True); rg = np.random.default_rng(2)


def noise(sec, lo, hi): n = int(SR * sec); return sosfilt(butter(2, [lo, hi], 'band', fs=SR, output='sos'), rg.standard_normal(n + 2000))[2000:]
def env(n, a, d): t = np.arange(n) / SR; return np.minimum(1, t / a) * np.exp(-t / d)
def boom(f0, f1, d): t = np.arange(int(SR * d * 5)) / SR; f = f1 + (f0 - f1) * np.exp(-t * 18); return np.tanh(np.sin(2 * np.pi * np.cumsum(f) / SR) * 1.8) * env(len(t), .002, d)


def sweep(sec, f0, f1, shape):
    """Whoosh: noise through a moving band."""
    n = int(SR * sec); w = rg.standard_normal(n); y = np.zeros(n); a = b = 0.; u = np.arange(n) / n; g = 2 * np.sin(np.pi * np.minimum(f0 * (f1 / f0) ** u, 9000) / SR)
    for i in range(n): b += g[i] * a; h = w[i] - b - .7 * a; a += g[i] * h; y[i] = a
    return y / (np.abs(y).max() + 1e-9) * shape(u)


def ring(fs, sec, d): t = np.arange(int(SR * sec)) / SR; return sum(np.sin(2 * np.pi * f * t + f) for f in fs) * env(len(t), .001, d)
def splash(d): x = noise(d * 4, 300, 5200); n = len(x); return x * env(n, .02, d) * (1 + .4 * np.sin(np.arange(n) / SR * 40)) + 1.4 * noise(d * 4, 60, 300) * env(n, .01, d * .7)
def growl(sec, f0, f1, wob): t = np.arange(int(SR * sec)) / SR; u = t / t[-1]; return np.tanh(3.2 * np.sin(2 * np.pi * np.cumsum(f0 + (f1 - f0) * np.sin(np.pi * u)) / SR + 2.8 * np.sin(2 * np.pi * wob * t)) + .8 * noise(sec, 200, 1400)) * np.sin(np.pi * np.minimum(1, u)) ** .6


def mix(name, parts, peak=.86, tail=.03):
    """Parts are (start in seconds, gain, sound)."""
    n = max(int(SR * a) + len(x) for a, _, x in parts); y = np.zeros(n)
    for a, g, x in parts: i = int(SR * a); y[i:i + len(x)] += g * x
    y = np.tanh(y * 1.05); live = np.nonzero(np.abs(y) > .004)[0][-1]; y = y[:live + 1]; k = min(len(y), int(SR * tail)); y[-k:] *= np.linspace(1, 0, k)
    wavfile.write(f'{OUT}/{name}.wav', SR, (y / np.abs(y).max() * peak * 32767).astype(np.int16)); print(name, f'{len(y) / SR:.2f} s')


mix('Launch', [(0, .8, sweep(.42, 320, 1700, lambda u: u ** .8 * (1 - u) ** 1.1 * 3)), (.12, .35, boom(120, 60, .05))], .7)
mix('Whoosh', [(0, .9, sweep(.30, 700, 5200, lambda u: u ** 1.6 * np.minimum(1, (1 - u) * 14)))], .75)
mix('Hit', [(0, .95, boom(170, 38, .20)), (0, .75, noise(.7, 200, 4200) * env(int(SR * .7), .001, .10)), (.01, .09, ring((412, 655, 1020, 1567, 2333), .7, .11))])
mix('Rumble', [(0, .8, boom(70, 42, .07)), (.075, .8, boom(70, 42, .07)), (0, .55, growl(.42, 40, 58, 27) * np.linspace(.2, 1, int(SR * .42)))], .8)
mix('Breach', [(0, .85, boom(110, 34, .28)), (0, .60, splash(.22)), (.02, .42, growl(.60, 62, 132, 31))])
mix('Bite', [(0, .9, noise(.05, 1800, 9000) * env(int(SR * .05), .0005, .008)), (0, .7, boom(150, 46, .12)), (.013, .55, noise(.4, 250, 3200) * env(int(SR * .4), .001, .08)), (.016, .07, ring((730, 1187, 1913, 2741), .5, .07))])
mix('Splash', [(0, .75, splash(.24)), (0, .6, boom(120, 36, .16))], .8)
n = int(SR * 3.0); t = np.arange(n) / SR; mix('Ride', [(0, 1., (noise(3., 400, 4200) * .7 + noise(3., 90, 420)) * (1 + .3 * np.sin(t * 24)) * np.interp(t, [0, .12, 2.3, 3.0], [0, 1, .8, 0]))], .55)
