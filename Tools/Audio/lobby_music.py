"""blender -b --factory-startup -P lobby_music.py -- <drafts folder> <BMG folder>
Cuts the two lobby tracks (ElevenLabs music, AudioDrafts/gen14.py: both 100 BPM, 4/4, A minor / D minor) so that one runs into the other
on the beat: each file starts on a bar line and its last bar line lies FADE seconds before its end, where AudioService starts the next one."""
import sys, numpy as np, aud
SR, BAR, FADE = 44100, 2.4, 2.6   # FADE = AudioService.PlaylistCrossfadeSeconds
# file: draft, first bar, bar at which the next track comes in
TRACKS = dict(sanh_vui=('nhac_sanh_vui', 0, 28), sanh_hop=('nhac_sanh_hop', 2, 28))

def read(path): return aud.Sound(path).resample(SR, 0).data().astype(np.float32)
def level(x):
    n = SR // 2; e = np.array([np.mean(x[i:i + n] ** 2) for i in range(0, len(x) - n, n)]); return np.sqrt(np.mean(e[e > .1 * e.max()]))
def offset(x):
    """How many seconds the beats lie behind the grid, from the attacks on the quarter notes."""
    m = x.mean(1); h = 64; e = np.log(np.sqrt(np.convolve(m * m, np.ones(256) / 256, 'same')[::h]) + 1e-3); d = np.maximum(0, np.diff(e))
    t = np.arange(len(d)) * h / SR; p = np.array([d[np.round((t % .3) / .3 * 100).astype(int) % 100 == k].mean() for k in range(100)])
    k = int(np.argmax(np.convolve(np.r_[p[-2:], p, p[:2]], np.ones(5), 'valid'))); return (k if k < 50 else k - 100) * .003

if __name__ == '__main__':
    src, out = sys.argv[sys.argv.index('--') + 1:]
    want = level(read(f'{out}/sanh_funk.ogg'))
    for name, (draft, first, last) in TRACKS.items():
        x = read(f'{src}/{draft}.mp3'); late = offset(x); a = max(0, int((first * BAR + late) * SR)); b = a + int(((last - first) * BAR + FADE) * SR)
        y = x[a:b].copy(); assert len(y) == b - a
        y *= min(want / level(y), .95 / np.abs(y).max()); k = SR // 300; y[:k] *= np.linspace(0, 1, k)[:, None]
        aud.Sound.buffer(y, SR).write(f'{out}/{name}.ogg', SR, 2, aud.FORMAT_FLOAT32, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 192000)
        z = read(f'{out}/{name}.ogg'); print('OUT', name, f'late {late * 1000:.0f} ms, {len(y) / SR:.3f} s, written {len(z) / SR:.3f} s, now late {offset(z) * 1000:.0f} ms, level {level(z):.3f} (old {want:.3f}), peak {np.abs(z).max():.2f}')
