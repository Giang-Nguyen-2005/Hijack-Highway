# The coach's marks (touch dot, halo, chevron, corner, ring) as one small atlas: flat white shapes with one ink line, tinted in code.
# python Tools/UI/coach.py Assets/Resources/UI/Coach.png [preview.png]   The printed rectangles go into CoachView.LoadArt.
import sys, numpy as np, cv2
S, INK = 4, (13, 24, 52)                # supersampling

def canvas(w, h): return np.zeros((h * S, w * S), np.uint8)
def P(p): return tuple(int(round(v * S)) for v in p)
def path(m, pts, t):
    for a, b in zip(pts, pts[1:]): cv2.line(m, P(a), P(b), 255, int(t * S), cv2.LINE_8)
    for p in pts: cv2.circle(m, P(p), int(t * S / 2), 255, -1)
    return m
def inked(core, w, h, ink):
    d = cv2.distanceTransform(255 - core, cv2.DIST_L2, 5)
    img = np.zeros((h * S, w * S, 4), np.float32)
    img[d <= ink * S] = (*INK, 255); img[core > 0] = (255, 255, 255, 255)
    a = img[..., 3:] / 255; f = lambda x: x.reshape(h, S, w, S, -1).mean((1, 3)); a2, p2 = f(a), f(img[..., :3] * a)
    return np.concatenate([np.where(a2 > 0, p2 / np.maximum(a2, 1e-6), INK), a2 * 255], -1).round().clip(0, 255).astype(np.uint8)

def dot(w=112): m = canvas(w, w); cv2.circle(m, P((w / 2, w / 2)), int(44 * S), 255, -1); return inked(m, w, w, 7)
def halo(w=140): m = canvas(w, w); cv2.circle(m, P((w / 2, w / 2)), int(60 * S), 255, int(6 * S)); return inked(m, w, w, 3)
def chevron(w=76, h=108): return inked(path(canvas(w, h), [(20, 20), (54, 54), (20, 88)], 17), w, h, 7)
def corner(w=88): return inked(path(canvas(w, w), [(20, 68), (20, 20), (68, 20)], 11), w, w, 5)
def ring(w=256): m = canvas(w, w); cv2.circle(m, P((w / 2, w / 2)), int(112 * S), 255, int(10 * S)); return inked(m, w, w, 5)

parts = {'Dot': dot(), 'Halo': halo(), 'Way': chevron(), 'Corner': corner(), 'Ring': ring()}
W, H = 512, 256
atlas = np.zeros((H, W, 4), np.uint8); atlas[..., :3] = INK
spots = {'Ring': (0, 0), 'Halo': (258, 0), 'Corner': (424, 0), 'Dot': (258, 142), 'Way': (424, 142)}
for k, (x, y) in spots.items():
    p = parts[k]; atlas[y:y + p.shape[0], x:x + p.shape[1]] = p
    print('%s: Cut("%s", %d, %d, %d, %d)' % (k, k, x, H - y - p.shape[0], p.shape[1], p.shape[0]))
cv2.imwrite(sys.argv[1], cv2.cvtColor(atlas, cv2.COLOR_RGBA2BGRA), [cv2.IMWRITE_PNG_COMPRESSION, 9])
if len(sys.argv) > 2:
    a = atlas[..., 3:] / 255.; bg = np.full((H, W, 3), (92, 104, 122), float); cv2.imwrite(sys.argv[2], (atlas[..., :3] * a + bg * (1 - a))[..., ::-1])
