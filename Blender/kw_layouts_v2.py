# Kart Wars — layout generator v2 for the 10 Colombian circuits (Nov 2, 2026, second pass).
# The first pass gave every map the same kind of lap (random corners, 1.4-1.5 km). Here every map
# has its own RECIPE of motifs in a fixed order (the character of the place) and 2.8 km laps
# (Nov 4: the 3.1-4 km laps of the second pass were too long; every recipe has a "leap" straight
# for the turbo jump):
#   hairpin, switchbacks (stacked hairpins up a hill), esses (river meanders), sweeper (big fast
#   corner), square (city block: straight + 90 deg), carousel (long 180-260 deg bend), chicane,
#   kink (flat-out bend), long (straight), gap (free straight between motifs).
# Each motif ends at a height (m): the climbs follow the motifs (switchbacks climb the hill).
# The search randomises radii / lengths / turn directions, normalises the total turn to +360,
# closes the lap with two stretchable straights and checks: min radius, clearance between parts
# of the lap, max grade, target length (+-4%).
# Writes Blender/kw_layouts_v2.json (control points x, height, z) + previews in Renders/layouts_v2.
# Run: python3 "Blender/kw_layouts_v2.py"
import json, math, random, os
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_JSON = os.path.join(HERE, "kw_layouts_v2.json")
OUT_PNG = os.path.join(HERE, "Renders", "layouts_v2")

ROAD_OUT = 11.0 + 1.2 + 3.6 + 0.7      # centre line -> outside of the wall
CLEAR = 2 * ROAD_OUT + 10.0            # two parts of the lap never closer than this
START_STRAIGHT = 230.0                 # line -> first corner (grid behind, pit boxes after)
APPROACH = 90.0                        # last corner -> line
STEP = 2.0
RECIPES_SCALE = (0.9, 1.25)
WIDE = [False]      # bigger radii when the lap may shrink 20%
MAX_GRADE = 0.085

# recipe: list of (motif, height at its end)
RECIPES = {
    "M01": dict(name="Guatapé & El Peñol", L=2800, recipe=[
        ("sweeper", 0), ("gap", 2), ("esses2", 4), ("switchbacks2", 24), ("gap", 26), ("hairpin", 24),
        ("leap", 14), ("sweeper", 6), ("chicane", 4), ("sweeper", 0)]),
    "M02": dict(name="Caño Cristales", L=2800, recipe=[
        ("esses3", 2), ("sweeper", 6), ("esses2", 12), ("hairpin", 14), ("leap", 8), ("carousel", 3), ("sweeper", 0)]),
    "M03": dict(name="Cartagena", L=2800, recipe=[
        ("square", 0), ("square", 2), ("square", 4), ("chicane", 4), ("leap", 8), ("carousel", 16),
        ("square", 10), ("square", 4), ("square", 0)]),
    "M04": dict(name="Nevado del Ruiz", L=2800, recipe=[
        ("sweeper", 2), ("carousel", 8), ("switchbacks2", 20), ("hairpin", 20), ("leap", 10), ("chicane", 4), ("sweeper", 0)]),
    "M05": dict(name="Valle de Cocora", L=2800, recipe=[
        ("sweeper", 4), ("esses2", 12), ("hairpin", 18), ("gap", 22), ("sweeper", 20), ("leap", 10),
        ("square", 6), ("esses2", 2), ("kink", 0)]),
    "M06": dict(name="Tatacoa", L=2800, recipe=[
        ("leap", 0), ("sweeper", 4), ("chicane", 6), ("long", 10), ("carousel", 14), ("esses2", 10),
        ("square", 6), ("hairpin", 4), ("kink", 0)]),
    "M07": dict(name="Amazonas", L=2800, recipe=[
        ("esses3", 2), ("hairpin", 4), ("esses2", 8), ("leap", 6), ("carousel", 10), ("hairpin", 6),
        ("esses2", 2), ("sweeper", 0)]),
    "M08": dict(name="Comuna 13", L=2800, recipe=[
        ("square", 2), ("switchbacks2", 18), ("gap", 20), ("sweeper", 14), ("leap", 6), ("square", 2), ("chicane", 0)]),
    "M09": dict(name="Zipaquirá", L=2800, recipe=[
        ("square", 2), ("carousel", 10), ("chicane", 12), ("square", 14), ("esses2", 10), ("hairpin", 8),
        ("leap", 2), ("square", 0)]),
    "M10": dict(name="Llanos & Cabo de la Vela", L=2800, recipe=[
        ("leap", 0), ("sweeper", 2), ("kink", 4), ("carousel", 8), ("hairpin", 12), ("gap", 10), ("sweeper", 4), ("chicane", 2), ("sweeper", 0)]),
}


def motif(name, rng):
    """Returns list of segs. Seg = ['S', L, stretch] | ['A', R, deg, adjustable, (lo, hi)]."""
    U = rng.uniform
    sg = lambda: 1 if rng.random() < 0.62 else -1
    out = []
    if name == "gap":
        out.append(['S', U(30, 130), True])
    elif name == "long":
        out.append(['S', U(200, 320), True])
    elif name == "leap":
        out.append(['S', U(290, 340), False])      # the turbo jump always has its straight
    elif name == "kink":
        out += [['A', U(160, 260), sg() * U(14, 32), True, (10, 40)], ['S', U(60, 160), True]]
    elif name == "sweeper":
        out += [['A', U(95, 175), U(45, 120), True, (25, 190)], ['S', U(40, 140), True]]
    elif name == "carousel":
        out += [['A', U(62, 92), U(170, 240), True, (130, 280)], ['S', U(50, 120), True]]
    elif name == "hairpin":
        out += [['A', U(44, 52) if WIDE[0] else U(40, 50), sg() * U(165, 182), False, None], ['S', U(60, 140), True]]
    elif name == "chicane":
        s = sg(); a = U(30, 48); R = U(40, 55)
        out += [['A', R, s * a, False, None], ['S', U(0, 14), False], ['A', R, -s * a, False, None], ['S', U(40, 100), True]]
    elif name == "square":
        out += [['S', U(90, 230), True], ['A', U(44, 50) if WIDE[0] else U(40, 48), sg() * 90.0, True, (60, 125)]]
    elif name.startswith("esses"):
        k = int(name[-1]); s = sg()
        for i in range(k * 2):
            out += [['A', U(46, 72), s * U(45, 88), False, None], ['S', U(4, 26), False]]
            s = -s
        out.append(['S', U(40, 110), True])
    elif name.startswith("switchbacks"):
        k = int(name[-1]); s = sg()
        out.append(['S', U(60, 110), False])
        for i in range(k):
            out += [['A', U(44, 50) if WIDE[0] else U(40, 48), s * U(172, 182), False, None], ['S', U(110, 170), False]]
            s = -s
    return out


def walk(segs):
    x = z = 0.0; th = 0.0
    pts = [(x, z)]; hd = [th]; rad = [0.0]
    for s in segs:
        if s[0] == 'S':
            n = max(1, int(round(s[1] / STEP)))
            for _ in range(n):
                x += math.sin(th) * s[1] / n; z += math.cos(th) * s[1] / n
                pts.append((x, z)); hd.append(th); rad.append(0.0)
        else:
            R, deg = s[1], s[2]
            length = R * math.radians(abs(deg)); n = max(2, int(round(length / STEP)))
            for _ in range(n):
                th2 = th + math.radians(deg) / n
                c = 2 * R * math.sin(abs(math.radians(deg) / n) / 2)
                mid = (th + th2) / 2
                x += math.sin(mid) * c; z += math.cos(mid) * c
                th = th2
                pts.append((x, z)); hd.append(th); rad.append(R)
    return pts, hd


def try_layout(rec, rng):
    segs = [['S', START_STRAIGHT, False]]
    ends = []          # (seg index after the motif, height)
    groups = []
    for name, h in rec["recipe"]:
        g = motif(name, rng)
        groups.append(g)
        segs += g
        ends.append((len(segs), h))
    segs.append(['S', APPROACH, False])
    # mirror whole motifs (fixed corners only) so the fixed turn leaves the adjustable corners
    # a total they can reach (switchbacks / hairpins otherwise make most draws unclosable)
    def fixed(): return sum(s[2] for s in segs if s[0] == 'A' and not s[3])
    adj_mid = sum((s[4][0] + s[4][1]) * 0.5 for s in segs if s[0] == 'A' and s[3])
    order = list(range(len(groups))); rng.shuffle(order)
    for _ in range(2):
        for gi in order:
            fx = [s for s in groups[gi] if s[0] == 'A' and not s[3]]
            if not fx: continue
            before = abs(fixed() + adj_mid * 0.75 - 360)
            for s in fx: s[2] = -s[2]
            if abs(fixed() + adj_mid * 0.75 - 360) >= before:
                for s in fx: s[2] = -s[2]
    # total turn +360 (clockwise lap): scale the adjustable right turns
    arcs = [s for s in segs if s[0] == 'A']
    tot = sum(s[2] for s in arcs)
    adj = [s for s in arcs if s[3] and s[2] > 0]
    adj_sum = sum(s[2] for s in adj)
    if adj_sum <= 0: return None
    need = 360.0 - (tot - adj_sum)
    if need <= 0: return None
    f = need / adj_sum
    for s in adj:
        s[2] *= f
        if not (s[4][0] <= s[2] <= s[4][1]): return None
    # close the lap with two stretchable straights
    th = 0.0; heads = []
    for i, s in enumerate(segs):
        if s[0] == 'S':
            if s[2]: heads.append((i, th))
        else: th += math.radians(s[2])
    if len(heads) < 2: return None
    pts, _ = walk(segs)
    ex, ez = pts[-1]
    best = None
    for ia in range(len(heads)):
        for ib in range(ia + 1, len(heads)):
            (i1, t1), (i2, t2) = heads[ia], heads[ib]
            det = math.sin(t1) * math.cos(t2) - math.cos(t1) * math.sin(t2)
            if abs(det) < 0.3: continue
            bx, bz = -ex, -ez
            d1 = (bx * math.cos(t2) - bz * math.sin(t2)) / det
            d2 = (math.sin(t1) * bz - math.cos(t1) * bx) / det
            L1, L2 = segs[i1][1] + d1, segs[i2][1] + d2
            if L1 < 25 or L2 < 25 or L1 > 820 or L2 > 820: continue
            cost = abs(d1) + abs(d2)
            if best is None or cost < best[0]: best = (cost, i1, L1, i2, L2)
    if best is None: return None
    segs[best[1]][1] = best[2]; segs[best[3]][1] = best[4]
    pts, hd = walk(segs)
    if math.hypot(*pts[-1]) > 0.6: return None
    L = (len(pts) - 1) * STEP
    # scale the whole lap to the target length (closure is kept; radii stay >= ~35 m)
    k = rec["L"] / L
    if k < RECIPES_SCALE[0] or k > RECIPES_SCALE[1]: return None
    for s in segs: s[1] *= k
    pts, hd = walk(segs)
    L = (len(pts) - 1) * STEP
    # sample index at the end of every motif -> height keyframes
    seg_start = [0]
    for s in segs:
        if s[0] == 'S': n = max(1, int(round(s[1] / STEP)))
        else: n = max(2, int(round(s[1] * math.radians(abs(s[2])) / STEP)))
        seg_start.append(seg_start[-1] + n)
    keys = [(0, 0.0), (seg_start[1], 0.0)] + [(seg_start[e], float(h)) for e, h in ends] + [(len(pts) - 1, 0.0)]
    P = np.array(pts[:-1]); m = len(P)
    # clearance between parts of the lap (numpy, every 3rd sample)
    idx = np.arange(0, m, 3); Q = P[idx]
    D = np.hypot(Q[:, None, 0] - Q[None, :, 0], Q[:, None, 1] - Q[None, :, 1])
    gap = np.abs(idx[:, None] - idx[None, :]); gap = np.minimum(gap, m - gap)
    far = gap > 70
    if np.any(D[far] < CLEAR): return None
    near = int(np.sum((D < 120) & (gap > 110))) // 2
    turn = sum(abs(s[2]) for s in segs if s[0] == 'A')
    return dict(segs=segs, pts=pts[:-1], L=L, keys=keys, near=near, turn=turn)


def heights(lay):
    m = len(lay["pts"]); keys = lay["keys"]
    hs = np.zeros(m)
    for (ia, ha), (ib, hb) in zip(keys, keys[1:]):
        for i in range(ia, min(ib, m)):
            t = 0 if ib == ia else (i - ia) / (ib - ia)
            t = 0.5 - 0.5 * math.cos(math.pi * t)
            hs[i] = ha + (hb - ha) * t
    return hs


def control_points(lay):
    pts = lay["pts"]; m = len(pts)
    hs = heights(lay)
    def head(i):
        a, b = pts[(i - 1) % m], pts[(i + 1) % m]
        return math.atan2(b[0] - a[0], b[1] - a[1])
    out = [0]; acc = 0.0; last_h = head(0)
    for i in range(1, m):
        h = head(i)
        dh = abs((h - last_h + math.pi) % (2 * math.pi) - math.pi)
        acc += STEP
        if (dh > math.radians(22) and acc >= 10) or acc >= 44:
            out.append(i); acc = 0.0; last_h = h
    if m - out[-1] < 8: out.pop()
    return [(round(pts[i][0], 2), round(float(hs[i]), 2), round(pts[i][1], 2)) for i in out]


def grade_ok(lay):
    hs = heights(lay)
    g = np.abs(np.diff(np.concatenate([hs, hs[:1]]))) / STEP
    return float(g.max()) <= MAX_GRADE, float(g.max())


def render(code, lay, cps, path):
    pts = lay["pts"]; hs = heights(lay)
    xs = [p[0] for p in pts]; zs = [p[1] for p in pts]
    mnx, mxx, mnz, mxz = min(xs), max(xs), min(zs), max(zs)
    sc = 700 / max(mxx - mnx, mxz - mnz)
    img = Image.new("RGB", (800, 800), (24, 26, 34)); d = ImageDraw.Draw(img)
    P = lambda x, z: (50 + (x - mnx) * sc, 750 - (z - mnz) * sc)
    d.line([P(*p) for p in pts] + [P(*pts[0])], fill=(90, 96, 120), width=max(2, int(22 * sc)))
    hmax = max(1.0, float(np.max(np.abs(hs))))
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        t = abs(hs[i]) / hmax
        d.line([P(*a), P(*b)], fill=(int(240 * t + 60 * (1 - t)), int(200 * (1 - t) + 80 * t), 60), width=2)
    d.rectangle([P(0, 0)[0] - 6, P(0, 0)[1] - 6, P(0, 0)[0] + 6, P(0, 0)[1] + 6], outline=(255, 255, 255))
    d.text((10, 10), f"{code} {RECIPES[code]['name']}  {lay['L']:.0f} m  turn={lay['turn']:.0f}  near={lay['near']}  cps={len(cps)}  hmax={hmax:.0f}", fill=(255, 255, 255))
    img.save(path)


def main():
    import sys
    only = sys.argv[1:] or list(RECIPES)
    os.makedirs(OUT_PNG, exist_ok=True)
    result = json.load(open(OUT_JSON)) if os.path.exists(OUT_JSON) else {}
    for code in only:
        rec = RECIPES[code]
        global RECIPES_SCALE
        RECIPES_SCALE = (0.8, 1.35) if code in ("M08",) else (0.84, 1.3)
        WIDE[0] = code in ("M08",)
        rng = random.Random(int(code[1:]) * 104729 + 77)
        best = None; tries = 0; found = 0
        while tries < 150000 and found < 12:
            tries += 1
            lay = try_layout(rec, rng)
            if lay is None: continue
            ok, g = grade_ok(lay)
            if not ok: continue
            found += 1
            score = abs(lay["L"] - rec["L"]) * 0.02 - min(lay["near"], 8) * 1.5 - lay["turn"] / 60.0
            if best is None or score < best[0]: best = (score, lay)
        if best is None:
            print(code, "NO LAYOUT after", tries); continue
        lay = best[1]
        cps = control_points(lay)
        render(code, lay, cps, os.path.join(OUT_PNG, f"{code}.png"))
        result[code] = dict(name=rec["name"], length=round(lay["L"]), controlPoints=cps)
        print(code, rec["name"], round(lay["L"]), "turn", round(lay["turn"]), "near", lay["near"], "cps", len(cps), "tries", tries, "found", found, flush=True)
    json.dump(result, open(OUT_JSON, "w"), indent=1, ensure_ascii=False)


if __name__ == "__main__":
    main()
