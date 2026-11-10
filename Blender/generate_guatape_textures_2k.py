import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = "/Users/luiispineda/Kart Wars/Blender/textures_2k"
os.makedirs(OUT_DIR, exist_ok=True)
N = 2048  # True 2K (2048x2048) high-definition seamless textures


def periodic_fbm(size, base_freq=4, octaves=5, persistence=0.5, aniso=(1.0, 1.0), seed=42):
    """Generates 100% seamless tileable multi-octave Fractal Brownian Motion noise via 2D FFT."""
    rng = np.random.default_rng(seed)
    # Build frequency grid
    fy = np.fft.fftfreq(size)[:, None] * size
    fx = np.fft.fftfreq(size)[None, :] * size
    
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 1.0
    freq = float(base_freq)
    for _ in range(octaves):
        # Band-pass Gaussian ring around current octave frequency
        rx = (fx / (freq * aniso[0] + 1e-6)) ** 2
        ry = (fy / (freq * aniso[1] + 1e-6)) ** 2
        r2 = rx + ry
        envelope = np.exp(-r2 * 0.5) * (1.0 - np.exp(-r2 * 4.0))
        phase = rng.uniform(0, 2 * np.pi, (size, size))
        spec = envelope * (np.cos(phase) + 1j * np.sin(phase))
        layer = np.fft.ifft2(spec).real.astype(np.float32)
        std = layer.std()
        if std > 1e-8:
            layer /= std
        acc += layer * amp
        amp *= persistence
        freq *= 2.0
    mn, mx = acc.min(), acc.max()
    return (acc - mn) / (mx - mn + 1e-8)


def height_to_normal_gl(height, strength=3.0):
    """Converts a seamless [0..1] float heightmap into an OpenGL RGB Normal Map uint8 array."""
    # Periodic central differences via np.roll so normal map is 100% seamless
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, 1, axis=0) - np.roll(height, -1, axis=0)) * 0.5 * strength  # +Y up in OpenGL
    nx = -dx
    ny = -dy
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len
    rgb = np.stack([(nx * 0.5 + 0.5), (ny * 0.5 + 0.5), (nz * 0.5 + 0.5)], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def save_pbr_set(prefix, albedo_f32, height_f32, rough_f32, normal_strength=4.0):
    alb_u8 = np.clip(albedo_f32 * 255.0, 0, 255).astype(np.uint8)
    nrm_u8 = height_to_normal_gl(height_f32, strength=normal_strength)
    rgh_u8 = np.clip(rough_f32 * 255.0, 0, 255).astype(np.uint8)

    Image.fromarray(alb_u8, mode="RGB").save(os.path.join(OUT_DIR, f"{prefix}_albedo.png"))
    Image.fromarray(nrm_u8, mode="RGB").save(os.path.join(OUT_DIR, f"{prefix}_normal.png"))
    Image.fromarray(rgh_u8, mode="L").save(os.path.join(OUT_DIR, f"{prefix}_rough.png"))
    print(f"Saved 2K PBR set: {prefix}")


# ==============================================================================
# 1. COBBLESTONE GUATAPE 2K (Hand-laid colonial stone pavers + mortar)
# ==============================================================================
def gen_cobblestone():
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    warp_x = periodic_fbm(N, base_freq=5, octaves=3, seed=101) * 0.025
    warp_y = periodic_fbm(N, base_freq=5, octaves=3, seed=102) * 0.025
    ux = (xx + warp_x) % 1.0
    uy = (yy + warp_y) % 1.0

    rows = 12
    cols = 8
    ry = uy * rows
    row_id = np.floor(ry).astype(np.int32) % rows
    fy = ry - np.floor(ry)

    # Stagger every other row like real running-bond colonial pavers
    stagger = (row_id % 2) * 0.5
    cx = (ux * cols + stagger)
    col_id = np.floor(cx).astype(np.int32) % cols
    fx = cx - np.floor(cx)

    # Distance from stone edge -> rounded beveled stone cushion
    edge_x = np.minimum(fx, 1.0 - fx) * 2.0
    edge_y = np.minimum(fy, 1.0 - fy) * 2.0
    mortar_mask = np.clip(np.minimum(edge_x / 0.16, edge_y / 0.20), 0.0, 1.0)
    stone_dome = np.power(mortar_mask, 0.45)

    # Per-stone random ID color & height jitter
    rng = np.random.default_rng(105)
    stone_hue = rng.uniform(-1.0, 1.0, (rows, cols)).astype(np.float32)
    stone_val = rng.uniform(0.84, 1.12, (rows, cols)).astype(np.float32)
    sh = stone_hue[row_id, col_id]
    sv = stone_val[row_id, col_id]

    brush = periodic_fbm(N, base_freq=14, octaves=4, aniso=(1.6, 0.9), seed=106)
    micro = periodic_fbm(N, base_freq=42, octaves=3, seed=107)

    # Warm colonial sandstone/granite paver palette + painterly edge rim
    stone_r = (0.74 + 0.08 * sh) * sv + (brush - 0.5) * 0.10
    stone_g = (0.65 + 0.05 * sh) * sv + (brush - 0.5) * 0.09
    stone_b = (0.53 - 0.04 * sh) * sv + (brush - 0.5) * 0.08

    # Subtle hand-painted highlight near stone bevel edge
    rim = np.exp(-((mortar_mask - 0.78) ** 2) / 0.008) * 0.10
    stone_r += rim
    stone_g += rim * 0.9
    stone_b += rim * 0.7

    mortar_col = np.stack([
        0.34 + 0.08 * micro,
        0.29 + 0.07 * micro,
        0.25 + 0.06 * micro
    ], axis=-1)
    stone_col = np.stack([stone_r, stone_g, stone_b], axis=-1)

    m3 = (mortar_mask > 0.22).astype(np.float32)[..., None]
    blend = np.clip((mortar_mask[..., None] - 0.15) / 0.20, 0.0, 1.0)
    albedo = mortar_col * (1.0 - blend) + stone_col * blend

    height = stone_dome * (0.75 + 0.15 * brush + 0.10 * micro)
    rough = (1.0 - blend[..., 0]) * 0.94 + blend[..., 0] * (0.48 + 0.22 * (1.0 - brush))
    save_pbr_set("cobblestone_2k", albedo, height, rough, normal_strength=7.5)


# ==============================================================================
# 2. PIEDRA DEL PEÑOL STRIATED GRANITE 2K (Charcoal/Ochre Batholith + Streaks)
# ==============================================================================
def gen_granite_penol():
    # Vertical runoff streaks (anisotropic along Y) + Cairn angular facets
    streaks = periodic_fbm(N, base_freq=7, octaves=5, aniso=(3.8, 0.35), seed=201)
    facets = periodic_fbm(N, base_freq=9, octaves=4, aniso=(1.2, 0.8), seed=202)
    cracks_raw = periodic_fbm(N, base_freq=16, octaves=4, aniso=(2.2, 0.7), seed=203)
    grain = periodic_fbm(N, base_freq=55, octaves=3, seed=204)

    # Sharp fissure creases where cracks_raw crosses 0.5
    fissure = 1.0 - np.exp(-((cracks_raw - 0.5) ** 2) / 0.0018)
    # Quantize facets slightly for stylized Cairn rock planes while keeping rich detail
    cairn_planes = np.floor(facets * 7.0) / 7.0 * 0.45 + facets * 0.55

    # Base dark slate-granite + warm ochre iron streaks + pale quartz bands
    base_r = 0.21 + 0.16 * cairn_planes + 0.06 * grain
    base_g = 0.22 + 0.15 * cairn_planes + 0.06 * grain
    base_b = 0.26 + 0.14 * cairn_planes + 0.06 * grain

    # Warm ochre mineral band (famous golden-brown streak on El Peñol!)
    ochre_mask = np.clip((streaks - 0.56) * 3.2, 0.0, 1.0)
    base_r = base_r * (1.0 - ochre_mask) + (0.58 + 0.14 * cairn_planes) * ochre_mask
    base_g = base_g * (1.0 - ochre_mask) + (0.43 + 0.11 * cairn_planes) * ochre_mask
    base_b = base_b * (1.0 - ochre_mask) + (0.30 + 0.08 * cairn_planes) * ochre_mask

    # Dark wet vertical water-seepage streaks
    wet_mask = np.clip((0.36 - streaks) * 3.5, 0.0, 1.0)
    base_r *= (1.0 - 0.48 * wet_mask)
    base_g *= (1.0 - 0.46 * wet_mask)
    base_b *= (1.0 - 0.40 * wet_mask)

    # Darken inside rock fissures (Ambient Occlusion baked into Albedo)
    ao = 0.45 + 0.55 * fissure
    albedo = np.stack([base_r * ao, base_g * ao, base_b * ao], axis=-1)

    height = (0.50 * cairn_planes + 0.25 * streaks + 0.15 * grain) * (0.35 + 0.65 * fissure)
    rough = np.clip(0.82 - 0.42 * wet_mask + 0.12 * (1.0 - fissure) - 0.08 * cairn_planes, 0.25, 0.96)
    save_pbr_set("granite_penol_2k", albedo, height, rough, normal_strength=8.5)


# ==============================================================================
# 3. CLAY ROOF TILES 2K (Teja de Barro Antioqueña)
# ==============================================================================
def gen_clay_roof():
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    cols = 16
    rows = 8
    cx = xx * cols
    col_id = np.floor(cx).astype(np.int32) % cols
    fx = cx - np.floor(cx)

    ry = yy * rows
    row_id = np.floor(ry).astype(np.int32) % rows
    fy = ry - np.floor(ry)

    # Curved barrel-tile profile along X + overlapping step shadow along Y
    barrel = 0.5 + 0.5 * np.cos((fx - 0.5) * 2.0 * np.pi)
    overlap_lip = np.clip(fy / 0.14, 0.0, 1.0)
    tile_h = barrel * 0.78 + fy * 0.22

    rng = np.random.default_rng(303)
    tile_tint = rng.uniform(-1.0, 1.0, (rows, cols)).astype(np.float32)[row_id, col_id]
    brush = periodic_fbm(N, base_freq=18, octaves=4, aniso=(0.8, 2.2), seed=304)
    moss = np.clip((periodic_fbm(N, base_freq=9, octaves=4, seed=305) - 0.72) * 4.0, 0.0, 1.0)

    r = 0.76 + 0.11 * tile_tint + 0.10 * (barrel - 0.5) + (brush - 0.5) * 0.08
    g = 0.33 + 0.06 * tile_tint + 0.06 * (barrel - 0.5) + (brush - 0.5) * 0.06
    b = 0.18 + 0.03 * tile_tint + 0.03 * (barrel - 0.5) + (brush - 0.5) * 0.04

    # Aged olive moss flecks in tile valleys
    moss_amt = moss * (1.0 - barrel) * 0.65
    r = r * (1.0 - moss_amt) + 0.30 * moss_amt
    g = g * (1.0 - moss_amt) + 0.44 * moss_amt
    b = b * (1.0 - moss_amt) + 0.18 * moss_amt

    # Ambient occlusion under tile overlap lips and valleys
    ao = (0.55 + 0.45 * overlap_lip) * (0.72 + 0.28 * barrel)
    albedo = np.stack([r * ao, g * ao, b * ao], axis=-1)
    height = tile_h * (0.7 + 0.3 * overlap_lip) + brush * 0.06
    rough = 0.68 + 0.20 * (1.0 - barrel) + 0.10 * brush
    save_pbr_set("clay_roof_2k", albedo, height, rough, normal_strength=8.0)


# ==============================================================================
# 4. COLONIAL STUCCO PLASTER 2K (Tintable Hand-Painted Wall Plaster)
# ==============================================================================
def gen_stucco_wall():
    trowel_a = periodic_fbm(N, base_freq=8, octaves=4, aniso=(1.8, 0.8), seed=401)
    trowel_b = periodic_fbm(N, base_freq=15, octaves=4, aniso=(0.8, 1.7), seed=402)
    fine = periodic_fbm(N, base_freq=48, octaves=3, seed=403)

    plaster = 0.5 * trowel_a + 0.35 * trowel_b + 0.15 * fine
    # Keep bright warm neutral [0.85..1.0] so shader color tinting stays super vibrant!
    r = 0.90 + 0.10 * plaster
    g = 0.89 + 0.10 * plaster
    b = 0.86 + 0.11 * plaster
    albedo = np.stack([r, g, b], axis=-1)
    height = plaster
    rough = 0.74 + 0.18 * (1.0 - plaster)
    save_pbr_set("stucco_wall_2k", albedo, height, rough, normal_strength=3.8)


# ==============================================================================
# 5. GUATAPÉ ZÓCALO BAS-RELIEF FRIEZE 2K (Sculpted Cultural Motifs!)
# ==============================================================================
def gen_zocalo_relief():
    # Draw crisp high-resolution vector bas-relief height & vibrant paint in Pillow
    alb_img = Image.new("RGB", (N, N), (28, 118, 132))  # Rich Guatapé teal background
    hgt_img = Image.new("L", (N, N), 90)

    da = ImageDraw.Draw(alb_img)
    dh = ImageDraw.Draw(hgt_img)

    # Top and bottom architectural molding bands (seamless horizontally)
    for y0, y1, col, hval in [
        (0, 140, (235, 180, 48), 220),
        (140, 210, (198, 52, 46), 175),
        (N - 210, N - 140, (198, 52, 46), 175),
        (N - 140, N, (235, 180, 48), 220),
    ]:
        da.rectangle([0, y0, N, y1], fill=col)
        dh.rectangle([0, y0, N, y1], fill=hval)

    # 4 Ornate Recessed Zócalo Panels across the 2048px width
    panel_w = N // 4
    motifs = ["sun", "flower", "diamond", "boat"]
    panel_bgs = [(245, 236, 212), (250, 214, 92), (242, 238, 224), (218, 242, 238)]
    frame_cols = [(214, 54, 48), (32, 92, 188), (34, 148, 78), (142, 58, 178)]

    for i in range(4):
        x0 = i * panel_w + 36
        x1 = (i + 1) * panel_w - 36
        y0, y1 = 260, N - 260
        cx, cy = (x0 + x1) // 2, (y0 + y1) // 2

        # Raised outer frame
        da.rounded_rectangle([x0, y0, x1, y1], radius=36, fill=frame_cols[i], outline=(255, 235, 175), width=14)
        dh.rounded_rectangle([x0, y0, x1, y1], radius=36, fill=215, outline=245, width=14)

        # Recessed inner tablet
        da.rounded_rectangle([x0 + 44, y0 + 44, x1 - 44, y1 - 44], radius=22, fill=panel_bgs[i])
        dh.rounded_rectangle([x0 + 44, y0 + 44, x1 - 44, y1 - 44], radius=22, fill=115)

        motif = motifs[i]
        if motif == "sun":
            # Radiant Andean Sun Zócalo
            for a in range(0, 360, 20):
                rad = math.radians(a)
                rx = cx + int(math.cos(rad) * 185)
                ry = cy + int(math.sin(rad) * 420)
                da.line([(cx, cy), (rx, ry)], fill=(230, 92, 36), width=22)
                dh.line([(cx, cy), (rx, ry)], fill=235, width=22)
            da.ellipse([cx - 115, cy - 240, cx + 115, cy + 240], fill=(255, 188, 38), outline=(195, 48, 38), width=16)
            dh.ellipse([cx - 115, cy - 240, cx + 115, cy + 240], fill=250, outline=210, width=16)
        elif motif == "flower":
            # 8-Petal Antioqueño Garden Flower Zócalo
            for a in range(0, 360, 45):
                rad = math.radians(a)
                px = cx + int(math.cos(rad) * 110)
                py = cy + int(math.sin(rad) * 240)
                da.ellipse([px - 62, py - 125, px + 62, py + 125], fill=(228, 52, 92), outline=(255, 245, 220), width=10)
                dh.ellipse([px - 62, py - 125, px + 62, py + 125], fill=235)
            da.ellipse([cx - 68, cy - 135, cx + 68, cy + 135], fill=(42, 165, 88), outline=(255, 220, 65), width=14)
            dh.ellipse([cx - 68, cy - 135, cx + 68, cy + 135], fill=252)
        elif motif == "diamond":
            # Concentric Stepped Wayuu / Colonial Geometric Diamonds
            for r_step, col, hv in [
                (175, (32, 98, 192), 195),
                (130, (248, 192, 42), 220),
                (85, (218, 48, 52), 242),
                (42, (255, 248, 225), 255),
            ]:
                pts = [(cx, cy - r_step * 2.4), (cx + r_step, cy), (cx, cy + r_step * 2.4), (cx - r_step, cy)]
                da.polygon(pts, fill=col)
                dh.polygon(pts, fill=hv)
        elif motif == "boat":
            # Guatapé Lake & Sailboat Zócalo
            da.rectangle([x0 + 52, cy + 120, x1 - 52, y1 - 52], fill=(38, 168, 196))
            dh.rectangle([x0 + 52, cy + 120, x1 - 52, y1 - 52], fill=165)
            hull = [(cx - 135, cy + 80), (cx + 135, cy + 80), (cx + 95, cy + 230), (cx - 95, cy + 230)]
            da.polygon(hull, fill=(198, 62, 38), outline=(255, 220, 95), width=12)
            dh.polygon(hull, fill=238)
            sail = [(cx - 10, cy - 340), (cx + 125, cy + 50), (cx - 10, cy + 50)]
            da.polygon(sail, fill=(255, 204, 52))
            dh.polygon(sail, fill=245)

    # Smooth bevel blur on heightmap so carved bas-relief edges catch rich specular/normal light!
    hgt_img = hgt_img.filter(ImageFilter.GaussianBlur(radius=6.0))
    brush = periodic_fbm(N, base_freq=20, octaves=3, seed=505)

    alb_f = np.asarray(alb_img, dtype=np.float32) / 255.0
    alb_f = np.clip(alb_f * (0.90 + 0.18 * brush[..., None]), 0.0, 1.0)
    hgt_f = np.asarray(hgt_img, dtype=np.float32) / 255.0 + brush * 0.04
    rgh_f = 0.42 + 0.28 * (1.0 - brush)
    save_pbr_set("zocalo_relief_2k", alb_f, hgt_f, rgh_f, normal_strength=9.0)


# ==============================================================================
# 6. TROPICAL WOOD PLANKS 2K (Docks, Balconies, Stairs, Boats)
# ==============================================================================
def gen_wood_planks():
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    planks = 8
    px = xx * planks
    p_id = np.floor(px).astype(np.int32) % planks
    fx = px - np.floor(px)

    groove = np.clip(np.minimum(fx, 1.0 - fx) * 2.0 / 0.09, 0.0, 1.0)
    grain = periodic_fbm(N, base_freq=12, octaves=5, aniso=(4.5, 0.35), seed=601)
    rings = 0.5 + 0.5 * np.sin((grain * 14.0 + xx * 6.0) * np.pi)

    rng = np.random.default_rng(602)
    plank_val = rng.uniform(0.84, 1.14, planks).astype(np.float32)[p_id]

    wood_f = (0.55 * grain + 0.45 * rings)
    r = (0.54 + 0.20 * wood_f) * plank_val * (0.35 + 0.65 * groove)
    g = (0.33 + 0.14 * wood_f) * plank_val * (0.35 + 0.65 * groove)
    b = (0.18 + 0.08 * wood_f) * plank_val * (0.35 + 0.65 * groove)

    albedo = np.stack([r, g, b], axis=-1)
    height = groove * (0.72 + 0.28 * wood_f)
    rough = (1.0 - groove) * 0.95 + groove * (0.48 + 0.24 * (1.0 - wood_f))
    save_pbr_set("wood_planks_2k", albedo, height, rough, normal_strength=6.5)


# ==============================================================================
# 7. TROPICAL GRASS & MOSS 2K (Painterly Cairn / Blender Studio Foliage)
# ==============================================================================
def gen_tropical_grass():
    clumps = periodic_fbm(N, base_freq=7, octaves=4, seed=701)
    blades = periodic_fbm(N, base_freq=28, octaves=4, aniso=(1.4, 0.8), seed=702)
    micro = periodic_fbm(N, base_freq=64, octaves=2, seed=703)

    mix = 0.55 * clumps + 0.30 * blades + 0.15 * micro
    r = 0.22 + 0.28 * mix
    g = 0.46 + 0.34 * mix
    b = 0.15 + 0.14 * mix

    # Occasional warm golden wildflower flecks
    flowers = np.clip((micro - 0.86) * 8.0, 0.0, 1.0) * np.clip((clumps - 0.55) * 3.0, 0.0, 1.0)
    r = r * (1.0 - flowers) + 0.96 * flowers
    g = g * (1.0 - flowers) + 0.78 * flowers
    b = b * (1.0 - flowers) + 0.22 * flowers

    albedo = np.stack([r, g, b], axis=-1)
    height = 0.45 * clumps + 0.40 * blades + 0.15 * micro
    rough = 0.56 + 0.28 * (1.0 - blades)
    save_pbr_set("tropical_grass_2k", albedo, height, rough, normal_strength=5.5)


if __name__ == "__main__":
    gen_cobblestone()
    gen_granite_penol()
    gen_clay_roof()
    gen_stucco_wall()
    gen_zocalo_relief()
    gen_wood_planks()
    gen_tropical_grass()
    print("ALL 7 HIGH-QUALITY 2K (2048x2048) PBR TEXTURE SETS GENERATED!")
