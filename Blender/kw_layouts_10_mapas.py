# Kart Wars — layout generator for the 10 Colombian circuits (Nov 2, 2026).
# Turtle tracks (straights + arcs, auto-closed), random search per map style, checked for:
#   - lap length in the target window, every corner radius >= rmin (22 m wide road + verges),
#   - clearance between parts of the lap (walls never touch), long start straight for the pits,
#   - one "near pass" (two parts 45-110 m apart, far along the lap) so the shortcut finder has a spot.
# Writes Blender/kw_layouts_10_mapas.json (control points x, height, z per map) + preview PNGs.
# Run: python3 "Blender/kw_layouts_10_mapas.py"
import json, math, random, os
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_JSON = os.path.join(HERE, "kw_layouts_10_mapas.json")
OUT_PNG = os.path.join(HERE, "Renders", "layouts")

ROAD_OUT = 11.0 + 1.2 + 3.6 + 0.7      # centre line -> outside of the wall
CLEAR = 2 * ROAD_OUT + 8.0             # two parts of the lap never closer than this
START_STRAIGHT = 200.0                 # line -> first corner (grid behind, pit boxes after)
APPROACH = 80.0                        # last corner -> line

# style: radius range, arc angle range, straight range, segment count, S-bend chance,
# target lap (m), heights (lap fraction, metres) keyframes
STYLES = {
    "M01": dict(name="Guatapé & El Peñol", r=(42, 120), a=(40, 140), s=(30, 160), n=(9, 13), sb=0.4, L=1450,
                h=[(0.2, 0), (0.32, 12), (0.45, 22), (0.55, 18), (0.68, 6), (0.8, 2)]),
    "M02": dict(name="Caño Cristales", r=(36, 80), a=(35, 120), s=(20, 90), n=(12, 16), sb=0.5, L=1400,
                h=[(0.2, 0), (0.3, 6), (0.42, 14), (0.55, 10), (0.7, 4), (0.82, 1)]),
    "M03": dict(name="Cartagena", r=(34, 70), a=(60, 110), s=(40, 170), n=(10, 13), sb=0.4, L=1400,
                h=[(0.2, 0), (0.35, 8), (0.5, 8), (0.62, 14), (0.75, 4)]),
    "M04": dict(name="Nevado del Ruiz", r=(34, 110), a=(40, 175), s=(30, 150), n=(10, 14), sb=0.45, L=1480,
                h=[(0.18, 0), (0.28, 10), (0.4, 26), (0.5, 32), (0.6, 22), (0.72, 9), (0.84, 2)]),
    "M05": dict(name="Valle de Cocora", r=(45, 130), a=(35, 130), s=(30, 140), n=(10, 13), sb=0.45, L=1440,
                h=[(0.2, 0), (0.3, 10), (0.4, 20), (0.5, 12), (0.6, 22), (0.72, 8), (0.84, 2)]),
    "M06": dict(name="Tatacoa", r=(55, 150), a=(35, 120), s=(60, 220), n=(8, 11), sb=0.35, L=1500,
                h=[(0.2, 0), (0.35, 6), (0.5, 14), (0.62, 8), (0.75, 3)]),
    "M07": dict(name="Amazonas", r=(36, 90), a=(35, 140), s=(20, 100), n=(12, 16), sb=0.5, L=1420,
                h=[(0.2, 0), (0.3, 4), (0.45, 12), (0.58, 6), (0.7, 10), (0.82, 2)]),
    "M08": dict(name="Comuna 13", r=(34, 75), a=(50, 150), s=(30, 130), n=(11, 14), sb=0.45, L=1400,
                h=[(0.18, 0), (0.3, 12), (0.42, 26), (0.52, 30), (0.62, 20), (0.74, 8), (0.84, 1)]),
    "M09": dict(name="Zipaquirá", r=(34, 80), a=(45, 160), s=(30, 120), n=(11, 14), sb=0.45, L=1400,
                h=[(0.2, 0), (0.32, -2), (0.45, -8), (0.58, -10), (0.7, -4), (0.84, 0)]),
    "M10": dict(name="Llanos & Cabo de la Vela", r=(60, 170), a=(30, 110), s=(70, 240), n=(8, 11), sb=0.355, L=1520,
                h=[(0.2, 0), (0.4, 4), (0.55, 10), (0.7, 4), (0.85, 0)]),
}


def walk(segs, step=2.0):
    """segs: [('S', L) | ('A', R, deg)] ; deg > 0 = right turn. Returns points, headings."""
    x = z = 0.0; th = 0.0
    pts = [(x, z)]; hd = [th]
    for s in segs:
        if s[0] == 'S':
            n = max(1, int(round(s[1] / step)))
            for _ in range(n):
                x += math.sin(th) * s[1] / n; z += math.cos(th) * s[1] / n
                pts.append((x, z)); hd.append(th)
        else:
            R, deg = s[1], s[2]
            length = R * math.radians(abs(deg)); n = max(2, int(round(length / step)))
            for _ in range(n):
                th2 = th + math.radians(deg) / n
                # chord of the small arc
                c = 2 * R * math.sin(abs(math.radians(deg) / n) / 2)
                mid = (th + th2) / 2
                x += math.sin(mid) * c; z += math.cos(mid) * c
                th = th2
                pts.append((x, z)); hd.append(th)
    return pts, hd


def try_layout(st, rng):
    n = rng.randint(*st["n"])
    body = []
    for k in range(n):
        if k > 0 and rng.random() < 0.75:
            body.append(['S', rng.uniform(*st["s"])])
        R = rng.uniform(*st["r"]); a = rng.uniform(*st["a"])
        if rng.random() < st["sb"]: a = -a * 0.7
        body.append(['A', R, a])
    body.append(['S', 60.0])
    # total turn = +360 (clockwise lap): rescale the right turns
    tot = sum(s[2] for s in body if s[0] == 'A')
    pos_sum = sum(s[2] for s in body if s[0] == 'A' and s[2] > 0)
    if pos_sum <= 0: return None
    need = 360.0 - (tot - pos_sum)
    if need <= 0: return None
    f = need / pos_sum
    for s in body:
        if s[0] == 'A' and s[2] > 0:
            s[2] *= f
            if s[2] > 185 or s[2] < 15: return None
    segs = [['S', START_STRAIGHT]] + body + [['S', APPROACH]]
    # heading of every straight (only the body straights may stretch)
    th = 0.0; heads = []
    for i, s in enumerate(segs):
        if s[0] == 'S': heads.append((i, th))
        else: th += math.radians(s[2])
    cand = [(i, t) for i, t in heads if 0 < i < len(segs) - 1]
    if len(cand) < 2: return None
    pts, _ = walk(segs)
    ex, ez = pts[-1]
    best = None
    for ia in range(len(cand)):
        for ib in range(ia + 1, len(cand)):
            (i1, t1), (i2, t2) = cand[ia], cand[ib]
            det = math.sin(t1) * math.cos(t2) - math.cos(t1) * math.sin(t2)
            if abs(det) < 0.35: continue
            # solve d1*h1 + d2*h2 = -(ex, ez)
            bx, bz = -ex, -ez
            d1 = (bx * math.cos(t2) - bz * math.sin(t2)) / det
            d2 = (math.sin(t1) * bz - math.cos(t1) * bx) / det
            L1, L2 = segs[i1][1] + d1, segs[i2][1] + d2
            if L1 < 20 or L2 < 20 or L1 > 320 or L2 > 320: continue
            cost = abs(d1) + abs(d2)
            if best is None or cost < best[0]: best = (cost, i1, L1, i2, L2)
    if best is None: return None
    segs[best[1]][1] = best[2]; segs[best[3]][1] = best[4]
    pts, hd = walk(segs)
    if math.hypot(*pts[-1]) > 0.5: return None
    L = (len(pts) - 1) * 2.0
    if abs(L - st["L"]) > st["L"] * 0.05: return None
    # clearance between parts of the lap
    m = len(pts) - 1
    near = 0
    for i in range(0, m, 3):
        xi, zi = pts[i]
        for j in range(i + 60, m, 3):
            if m - (j - i) < 60: continue
            d = math.hypot(pts[j][0] - xi, pts[j][1] - zi)
            if d < CLEAR: return None
            if d < 110 and (j - i) * 2 > 150: near += 1
    turn = sum(abs(x[2]) for x in segs if x[0] == 'A')
    return dict(segs=segs, pts=pts[:-1], L=L, near=near, turn=turn)


def heights(st, m):
    keys = [(0.0, 0.0), (0.16, 0.0)] + st["h"] + [(0.9, 0.0), (1.0, 0.0)]
    keys.sort()
    hs = []
    for i in range(m):
        f = i / m
        for (fa, ha), (fb, hb) in zip(keys, keys[1:]):
            if fa <= f <= fb:
                t = 0 if fb == fa else (f - fa) / (fb - fa)
                t = 0.5 - 0.5 * math.cos(math.pi * t)
                hs.append(ha + (hb - ha) * t); break
    return hs


def control_points(lay, st):
    """Control points along the turtle path: dense in corners, sparse on straights."""
    pts = lay["pts"]; m = len(pts)
    hs = heights(st, m)
    # curvature per sample
    def head(i):
        a, b = pts[(i - 1) % m], pts[(i + 1) % m]
        return math.atan2(b[0] - a[0], b[1] - a[1])
    out = []; acc = 0.0; last_h = head(0)
    out.append(0)
    for i in range(1, m):
        h = head(i)
        dh = abs((h - last_h + math.pi) % (2 * math.pi) - math.pi)
        acc += 2.0
        if (dh > math.radians(24) and acc >= 10) or acc >= 44:
            out.append(i); acc = 0.0; last_h = h
    if m - out[-1] < 8: out.pop()
    return [(round(pts[i][0], 2), round(hs[i], 2), round(pts[i][1], 2)) for i in out]


def render(code, lay, cps, path):
    pts = lay["pts"]
    xs = [p[0] for p in pts]; zs = [p[1] for p in pts]
    mnx, mxx, mnz, mxz = min(xs), max(xs), min(zs), max(zs)
    sc = 560 / max(mxx - mnx, mxz - mnz)
    img = Image.new("RGB", (640, 640), (24, 26, 34)); d = ImageDraw.Draw(img)
    P = lambda x, z: (40 + (x - mnx) * sc, 600 - (z - mnz) * sc)
    d.line([P(*p) for p in pts] + [P(*pts[0])], fill=(90, 96, 120), width=max(2, int(22 * sc)))
    d.line([P(*p) for p in pts] + [P(*pts[0])], fill=(240, 200, 60), width=2)
    for c in cps: d.ellipse([P(c[0], c[2])[0] - 3, P(c[0], c[2])[1] - 3, P(c[0], c[2])[0] + 3, P(c[0], c[2])[1] + 3], fill=(255, 80, 80))
    d.rectangle([P(0, 0)[0] - 6, P(0, 0)[1] - 6, P(0, 0)[0] + 6, P(0, 0)[1] + 6], outline=(255, 255, 255))
    d.text((10, 10), f"{code} {STYLES[code]['name']}  {lay['L']:.0f} m  turn={lay['turn']:.0f}  cps={len(cps)}", fill=(255, 255, 255))
    img.save(path)


def main():
    os.makedirs(OUT_PNG, exist_ok=True)
    result = {}
    for code, st in STYLES.items():
        rng = random.Random(hash(code) % 100000 + 2026)
        rng = random.Random(int(code[1:]) * 7919 + 11)
        best = None; tries = 0
        while tries < 70000:
            tries += 1
            lay = try_layout(st, rng)
            if lay is None: continue
            score = abs(lay["L"] - st["L"]) * 0.05 - min(lay["near"], 6) * 2 - lay["turn"] / 30.0
            if best is None or score < best[0]: best = (score, lay)
        if best is None:
            print(code, "NO LAYOUT"); continue
        lay = best[1]
        cps = control_points(lay, st)
        render(code, lay, cps, os.path.join(OUT_PNG, f"{code}.png"))
        result[code] = dict(name=st["name"], length=round(lay["L"]), controlPoints=cps)
        print(code, st["name"], round(lay["L"]), "turn", round(lay["turn"]), "near", lay["near"], "cps", len(cps), "tries", tries)
    json.dump(result, open(OUT_JSON, "w"), indent=1, ensure_ascii=False)


if __name__ == "__main__":
    main()
