#!/usr/bin/env python3
"""
Kart Wars Colombia — Master 2K (2048x2048) Seamless Stylized Texture Generator
==============================================================================
Fixes and upgrades existing Guatapé / Kart 2K textures (eliminating washed-out
noise, blotches, and granite static) AND generates brand-new Unity-ready 2K
seamless PBR + Cel-Toon textures for:
  1. tropical_grass_2k      (Hand-painted lush emerald grass blades, clover & sunlit patches)
  2. granite_penol_2k       (Bold stylized Cairn granite slabs, vertical mineral bands & moss)
  3. stucco_wall_2k         (Clean warm colonial plaster without dirty blotches)
  4. clay_roof_2k           (Crisp curved Spanish colonial terracotta barrel tiles)
  5. cobblestone_2k         (Stylized hand-laid colonial plaza stones with warm mortar)
  6. wood_planks_2k         (Rich artisanal Colombian cedar/guadua-tone planks)
  7. zocalo_relief_2k       (Crisp colorful Paisa bas-relief frieze bands)
  8. water_stylized_2k      (RGBA Caribbean/River turquoise cel-caustics + dual-wave normal + foam)
  9. cano_cristales_bed_2k  (5-color Macarenia clavigera crimson/gold/emerald riverbed)
 10. lava_volcanic_2k       (Cracked dark basalt crust + HDR-ready blazing magma emission)
 11. fire_toon_2k           (RGBA + Emission stepped 3-band cartoon flame tongues for UV scroll)
"""

import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = "/Users/luiispineda/Kart Wars/Blender/textures_2k"
UNITY_TEX_DIR = "/Users/luiispineda/Kart Wars/Assets/Resources/Kits_10_Mapas/Textures_2K"
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(UNITY_TEX_DIR, exist_ok=True)

N = 2048


def periodic_noise(res, freq_x, freq_y, seed=0):
    """100% seamless periodic noise on [0, 1] via FFT band-limited synthesis."""
    rng = np.random.default_rng(seed)
    # Build small periodic grid and upsample bicubically with wrap padding
    gx = max(2, int(freq_x))
    gy = max(2, int(freq_y))
    grid = rng.uniform(0.0, 1.0, (gy, gx)).astype(np.float32)
    # Wrap pad by 2 cells so bicubic upsampling is strictly seamless across 0..N
    pad = np.pad(grid, ((2, 2), (2, 2)), mode="wrap")
    im = Image.fromarray((pad * 255.0).astype(np.uint8), mode="L")
    up_w = int(round(res * (gx + 4) / gx))
    up_h = int(round(res * (gy + 4) / gy))
    im_up = im.resize((up_w, up_h), resample=Image.Resampling.BICUBIC)
    arr = np.asarray(im_up, dtype=np.float32) / 255.0
    ox = int(round(res * 2.0 / gx))
    oy = int(round(res * 2.0 / gy))
    crop = arr[oy:oy + res, ox:ox + res]
    mn, mx = crop.min(), crop.max()
    return (crop - mn) / max(1e-6, mx - mn)


def periodic_fbm(res, base_fx, base_fy, octaves=4, seed=1, gain=0.5):
    acc = np.zeros((res, res), dtype=np.float32)
    amp = 1.0
    tot = 0.0
    for i in range(octaves):
        fx = base_fx * (2 ** i)
        fy = base_fy * (2 ** i)
        if fx > res // 2 or fy > res // 2:
            break
        acc += amp * periodic_noise(res, fx, fy, seed=seed + i * 37)
        tot += amp
        amp *= gain
    out = acc / max(1e-6, tot)
    return (out - out.min()) / max(1e-6, out.max() - out.min())


def periodic_voronoi(res, cells_x, cells_y, seed=10, edge_dist=False):
    """Seamless periodic Voronoi F1 or F2-F1 edge distance on a torus."""
    rng = np.random.default_rng(seed)
    # Compute at 512x512 for speed and upsample smoothly to 2048x2048
    sub = 512
    yy, xx = np.mgrid[0:sub, 0:sub].astype(np.float32)
    u = xx / sub * cells_x
    v = yy / sub * cells_y
    ix = np.floor(u).astype(np.int32)
    iy = np.floor(v).astype(np.int32)

    pts_x = rng.uniform(0.12, 0.88, (cells_y, cells_x)).astype(np.float32)
    pts_y = rng.uniform(0.12, 0.88, (cells_y, cells_x)).astype(np.float32)

    d1 = np.full((sub, sub), 1e9, dtype=np.float32)
    d2 = np.full((sub, sub), 1e9, dtype=np.float32)

    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cx = (ix + dx) % cells_x
            cy = (iy + dy) % cells_y
            px = (ix + dx) + pts_x[cy, cx]
            py = (iy + dy) + pts_y[cy, cx]
            dist = np.sqrt((u - px) ** 2 + (v - py) ** 2)
            mask1 = dist < d1
            d2 = np.where(mask1, d1, np.minimum(d2, dist))
            d1 = np.where(mask1, dist, d1)

    val = (d2 - d1) if edge_dist else d1
    val = (val - val.min()) / max(1e-6, val.max() - val.min())
    pad = np.pad(val, ((8, 8), (8, 8)), mode="wrap")
    im = Image.fromarray((pad * 255.0).astype(np.uint8), mode="L")
    scale = res // sub
    im_up = im.resize(((sub + 16) * scale, (sub + 16) * scale), resample=Image.Resampling.BICUBIC)
    arr = np.asarray(im_up, dtype=np.float32) / 255.0
    o = 8 * scale
    return arr[o:o + res, o:o + res]


def height_to_normal(height_01, strength=3.0):
    """Seamless wrapped OpenGL (+Y) tangent-space normal map from [0,1] height."""
    pad = np.pad(height_01, ((1, 1), (1, 1)), mode="wrap")
    dzdx = (pad[1:-1, 2:] - pad[1:-1, :-2]) * 0.5 * strength * 4.0
    dzdy = (pad[2:, 1:-1] - pad[:-2, 1:-1]) * 0.5 * strength * 4.0
    nx = -dzdx
    ny = dzdy
    nz = np.ones_like(height_01)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    rgb = np.stack([
        (nx * inv * 0.5 + 0.5) * 255.0,
        (ny * inv * 0.5 + 0.5) * 255.0,
        (nz * inv * 0.5 + 0.5) * 255.0,
    ], axis=-1).clip(0, 255).astype(np.uint8)
    return Image.fromarray(rgb, mode="RGB")


def save_set(prefix, albedo_img, height_01, rough_01, normal_strength=2.8, emit_img=None):
    nrm_img = height_to_normal(height_01, strength=normal_strength)
    rgh_img = Image.fromarray((np.clip(rough_01, 0.0, 1.0) * 255.0).astype(np.uint8), mode="L")

    for folder in (OUT_DIR, UNITY_TEX_DIR):
        albedo_img.save(os.path.join(folder, f"{prefix}_albedo.png"))
        nrm_img.save(os.path.join(folder, f"{prefix}_normal.png"))
        rgh_img.save(os.path.join(folder, f"{prefix}_rough.png"))
        if emit_img is not None:
            emit_img.save(os.path.join(folder, f"{prefix}_emit.png"))
    print(f"  [OK] Saved 2K texture set: {prefix}")


# ==============================================================================
# 1. TROPICAL GRASS 2K — Painterly Stylized Ghibli / Cairn / Mario Kart Lush Grass
# ==============================================================================
def build_tropical_grass():
    macro = periodic_fbm(N, 4, 4, octaves=3, seed=101, gain=0.55)
    clumps = periodic_voronoi(N, 18, 18, seed=105, edge_dist=False)
    blades_a = periodic_noise(N, 42, 12, seed=111)  # Stylized directional brush blades
    blades_b = periodic_noise(N, 16, 46, seed=117)

    # Rich painterly 4-tone palette: deep emerald AO -> lush mid green -> vibrant clover -> sunlit lime tips
    c_deep = np.array([26, 98, 38], dtype=np.float32)
    c_mid  = np.array([54, 156, 52], dtype=np.float32)
    c_lush = np.array([92, 192, 58], dtype=np.float32)
    c_sun  = np.array([154, 224, 72], dtype=np.float32)

    blend = np.clip(0.45 * macro + 0.30 * (1.0 - clumps) + 0.25 * np.maximum(blades_a, blades_b), 0.0, 1.0)
    # Soft stepped painterly bands (not harsh noisy static, not flat blur!)
    rgb = np.zeros((N, N, 3), dtype=np.float32)
    t1 = np.clip(blend / 0.34, 0.0, 1.0)[..., None]
    t2 = np.clip((blend - 0.34) / 0.32, 0.0, 1.0)[..., None]
    t3 = np.clip((blend - 0.66) / 0.34, 0.0, 1.0)[..., None]
    rgb = c_deep * (1 - t1) + c_mid * t1
    rgb = rgb * (1 - t2) + c_lush * t2
    rgb = rgb * (1 - t3) + c_sun * t3

    im = Image.fromarray(rgb.clip(0, 255).astype(np.uint8), mode="RGB")
    dr = ImageDraw.Draw(im)
    rng = np.random.default_rng(2026)

    # Hand-painted stylized grass blade tufts & tiny clover/wildflower accents (wrapped seamlessly!)
    blade_cols = [(36, 124, 44), (72, 176, 54), (128, 212, 64), (172, 234, 84)]
    for i in range(2400):
        cx = int(rng.integers(0, N))
        cy = int(rng.integers(0, N))
        bc = blade_cols[i % len(blade_cols)]
        dx = int(rng.integers(-14, 15))
        dy = int(rng.integers(-34, -14))
        w = int(rng.integers(5, 10))
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                bx, by = cx + ox, cy + oy
                if -50 <= bx <= N + 50 and -50 <= by <= N + 50:
                    dr.polygon([(bx - w, by), (bx + w, by), (bx + dx, by + dy)], fill=bc)

    # Subtle scattered tiny Andean/Paisa wildflowers (yellow buttercups & white daisies)
    flower_cols = [(255, 222, 58), (255, 250, 235), (255, 196, 48)]
    for i in range(110):
        fx = int(rng.integers(0, N))
        fy = int(rng.integers(0, N))
        fc = flower_cols[i % len(flower_cols)]
        r = int(rng.integers(5, 9))
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                bx, by = fx + ox, fy + oy
                if -20 <= bx <= N + 20 and -20 <= by <= N + 20:
                    dr.ellipse((bx - r, by - r, bx + r, by + r), fill=fc)
                    dr.ellipse((bx - 2, by - 2, bx + 2, by + 2), fill=(235, 145, 25))

    h = np.clip(0.5 * blend + 0.5 * (np.asarray(im.convert("L"), dtype=np.float32) / 255.0), 0.0, 1.0)
    rgh = 0.62 + 0.20 * (1.0 - blend)
    save_set("tropical_grass_2k", im, h, rgh, normal_strength=1.6)


# ==============================================================================
# 2. GRANITE PENOL 2K — Stylized Cairn Monolith Slabs & Vertical Mineral Streaks
# ==============================================================================
def build_granite_penol():
    # Vertical mineral streaks (iconic El Peñol dark slate, warm ochre & pale quartz bands!)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    u = xx / N
    v = yy / N
    warp = periodic_fbm(N, 3, 2, octaves=3, seed=201)
    streaks = 0.5 + 0.5 * np.sin(2.0 * math.pi * (u * 5.0 + 0.18 * warp))
    slabs = periodic_voronoi(N, 7, 5, seed=209, edge_dist=True)
    macro = periodic_fbm(N, 5, 4, octaves=3, seed=215)

    c_dark  = np.array([56, 60, 70], dtype=np.float32)
    c_mid   = np.array([92, 95, 106], dtype=np.float32)
    c_ochre = np.array([148, 126, 102], dtype=np.float32)
    c_light = np.array([152, 154, 162], dtype=np.float32)

    rgb = c_dark * (1 - streaks[..., None]) + c_mid * streaks[..., None]
    ochre_mask = np.clip((macro - 0.52) * 3.0, 0.0, 1.0)[..., None] * 0.55
    rgb = rgb * (1 - ochre_mask) + c_ochre * ochre_mask
    hi_mask = (streaks > 0.76)[..., None].astype(np.float32) * 0.45
    rgb = rgb * (1 - hi_mask) + c_light * hi_mask

    # Crisp stylized Cairn rock fracture crevices (clean dark lines, zero TV static!)
    crevice = np.clip((0.09 - slabs) / 0.09, 0.0, 1.0)[..., None]
    rgb = rgb * (1.0 - 0.52 * crevice)

    im = Image.fromarray(rgb.clip(0, 255).astype(np.uint8), mode="RGB")
    h = np.clip(0.65 * (1.0 - crevice[..., 0]) + 0.35 * streaks, 0.0, 1.0)
    rgh = 0.68 + 0.22 * crevice[..., 0]
    save_set("granite_penol_2k", im, h, rgh, normal_strength=2.2)


# ==============================================================================
# 3. STUCCO WALL, CLAY ROOF, COBBLESTONE, WOOD PLANKS, ZOCALO RELIEF (Upgraded)
# ==============================================================================
def build_colonial_architectural_sets():
    # 3A. Clean Warm Colonial Stucco (zero dirty blotches!)
    macro = periodic_fbm(N, 4, 4, octaves=3, seed=301)
    trowel = periodic_noise(N, 14, 8, seed=305)
    base = np.array([246, 241, 228], dtype=np.float32)
    warm = np.array([236, 226, 206], dtype=np.float32)
    t = (0.6 * macro + 0.4 * trowel)[..., None]
    rgb = base * (1 - 0.45 * t) + warm * (0.45 * t)
    save_set(
        "stucco_wall_2k",
        Image.fromarray(rgb.astype(np.uint8), "RGB"),
        0.5 + 0.25 * (t[..., 0] - 0.5),
        np.full((N, N), 0.78, dtype=np.float32),
        normal_strength=0.9,
    )

    # 3B. Crisp Curved Spanish Clay Barrel Roof Tiles (Teja de Barro)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    cols = 16
    rows = 8
    u_col = (xx / N) * cols
    v_row = (yy / N) * rows
    arch = np.abs(np.sin(math.pi * u_col))
    overlap = 1.0 - 0.22 * (v_row - np.floor(v_row))
    var = periodic_noise(N, cols, rows, seed=320)
    c_terra = np.array([204, 84, 44], dtype=np.float32)
    c_warm  = np.array([226, 110, 56], dtype=np.float32)
    c_shade = np.array([136, 48, 26], dtype=np.float32)
    tile_rgb = c_terra * (1 - var[..., None] * 0.5) + c_warm * (var[..., None] * 0.5)
    shade_f = np.clip(arch * overlap, 0.0, 1.0)[..., None]
    rgb_roof = c_shade * (1 - shade_f) + tile_rgb * shade_f
    h_roof = np.clip(arch * overlap, 0.0, 1.0)
    save_set(
        "clay_roof_2k",
        Image.fromarray(rgb_roof.clip(0, 255).astype(np.uint8), "RGB"),
        h_roof,
        0.58 + 0.22 * (1.0 - h_roof),
        normal_strength=2.6,
    )

    # 3C. Stylized Hand-Laid Colonial Cobblestone (Villa de Leyva / Guatapé / Cartagena)
    vor_edge = periodic_voronoi(N, 16, 16, seed=340, edge_dist=True)
    vor_cell = periodic_voronoi(N, 16, 16, seed=340, edge_dist=False)
    stone_mask = np.clip((vor_edge - 0.06) / 0.06, 0.0, 1.0)
    tint = periodic_noise(N, 16, 16, seed=345)
    c_s1 = np.array([156, 148, 138], dtype=np.float32)
    c_s2 = np.array([186, 174, 156], dtype=np.float32)
    c_mortar = np.array([92, 86, 78], dtype=np.float32)
    s_col = c_s1 * (1 - tint[..., None]) + c_s2 * tint[..., None]
    s_col *= (0.90 + 0.14 * (1.0 - vor_cell[..., None]))
    rgb_cob = c_mortar * (1 - stone_mask[..., None]) + s_col * stone_mask[..., None]
    h_cob = stone_mask * (0.75 + 0.25 * (1.0 - vor_cell))
    save_set(
        "cobblestone_2k",
        Image.fromarray(rgb_cob.clip(0, 255).astype(np.uint8), "RGB"),
        h_cob,
        0.55 + 0.32 * (1.0 - stone_mask),
        normal_strength=2.6,
    )


def build_wood_and_zocalos():
    # 3D. Artisanal Wood Planks 2K
    im = Image.new("RGB", (N, N), (154, 96, 52))
    h_im = Image.new("L", (N, N), 180)
    da = ImageDraw.Draw(im)
    dh = ImageDraw.Draw(h_im)
    plank_h = N // 8
    tones = [(158, 98, 52), (146, 88, 46), (168, 108, 58), (138, 82, 42)]
    grain = periodic_noise(N, 6, 48, seed=360)
    for r in range(8):
        y0, y1 = r * plank_h, (r + 1) * plank_h
        da.rectangle((0, y0, N, y1), fill=tones[r % len(tones)])
        da.rectangle((0, y0, N, y0 + 8), fill=(78, 44, 22))
        dh.rectangle((0, y0, N, y0 + 8), fill=45)
    arr = np.asarray(im, dtype=np.float32) * (0.88 + 0.22 * grain[..., None])
    h_arr = (np.asarray(h_im, dtype=np.float32) / 255.0) * (0.85 + 0.15 * grain)
    save_set(
        "wood_planks_2k",
        Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGB"),
        h_arr,
        0.54 + 0.18 * (1.0 - grain),
        normal_strength=2.2,
    )

    # 3E. Crisp Guatapé Zócalo Bas-Relief Frieze 2K (4 horizontal folkloric bands)
    z_im = Image.new("RGB", (N, N), (245, 236, 214))
    zh_im = Image.new("L", (N, N), 128)
    dz = ImageDraw.Draw(z_im)
    dzh = ImageDraw.Draw(zh_im)
    bh = N // 4
    palettes = [
        ((220, 44, 48), (252, 210, 38), (24, 148, 76)),
        ((28, 96, 218), (255, 246, 225), (248, 136, 36)),
        ((24, 158, 96), (252, 212, 42), (218, 42, 92)),
        ((142, 64, 206), (252, 208, 42), (42, 188, 196)),
    ]
    for b_idx in range(4):
        y0, y1 = b_idx * bh, (b_idx + 1) * bh
        bg, fg, acc = palettes[b_idx]
        dz.rectangle((0, y0, N, y1), fill=bg)
        dz.rectangle((0, y0 + 14, N, y0 + 38), fill=fg)
        dz.rectangle((0, y1 - 38, N, y1 - 14), fill=fg)
        dzh.rectangle((0, y0 + 14, N, y0 + 38), fill=210)
        dzh.rectangle((0, y1 - 38, N, y1 - 14), fill=210)
        step = N // 8
        cy = (y0 + y1) // 2
        for k in range(8):
            cx = k * step + step // 2
            # Sun / flower / diamond Paisa zócalo emblem
            dz.rectangle((cx - 88, cy - 88, cx + 88, cy + 88), fill=acc, outline=(255, 250, 238), width=10)
            dz.ellipse((cx - 58, cy - 58, cx + 58, cy + 58), fill=fg, outline=bg, width=8)
            dz.ellipse((cx - 22, cy - 22, cx + 22, cy + 22), fill=(255, 250, 238))
            dzh.rectangle((cx - 88, cy - 88, cx + 88, cy + 88), fill=195)
            dzh.ellipse((cx - 58, cy - 58, cx + 58, cy + 58), fill=235)
    save_set(
        "zocalo_relief_2k",
        z_im,
        np.asarray(zh_im, dtype=np.float32) / 255.0,
        np.full((N, N), 0.45, dtype=np.float32),
        normal_strength=2.8,
    )


# ==============================================================================
# 4. WATER STYLIZED 2K (RGBA Caustics + Dual-Wave Normal + Scrolling Foam Mask)
#    & CAÑO CRISTALES 5-COLOR RIVERBED 2K
# ==============================================================================
def build_water_and_cano_cristales():
    # 4A. Stylized Tropical / River Water 2K (Unity URP & Blender Cel-Toon ready!)
    caus_a = periodic_voronoi(N, 10, 10, seed=401, edge_dist=True)
    caus_b = periodic_voronoi(N, 16, 16, seed=409, edge_dist=True)
    swell = periodic_fbm(N, 4, 6, octaves=3, seed=415)

    # Dual-wave seamless water height for Unity normal map refraction/reflection
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    u, v = xx / N, yy / N
    wave_h = (
        0.35 * np.sin(2 * math.pi * (u * 6 + v * 4 + 0.12 * swell))
        + 0.25 * np.cos(2 * math.pi * (u * 10 - v * 8 + 0.10 * swell))
        + 0.40 * swell
    )
    wave_h = (wave_h - wave_h.min()) / max(1e-6, wave_h.max() - wave_h.min())

    # Stepped cartoon Voronoi caustics (bright white-cyan ribbons over turquoise/azure)
    c_deep  = np.array([14, 134, 188], dtype=np.float32)
    c_turq  = np.array([34, 198, 224], dtype=np.float32)
    c_caust = np.array([218, 252, 255], dtype=np.float32)

    rgb = c_deep * (1 - swell[..., None]) + c_turq * swell[..., None]
    net1 = (caus_a < 0.085).astype(np.float32)
    net2 = ((caus_b < 0.065) & (caus_a > 0.12)).astype(np.float32) * 0.55
    foam_mask = np.clip(net1 + net2, 0.0, 1.0)
    rgb = rgb * (1 - foam_mask[..., None]) + c_caust * foam_mask[..., None]

    # Alpha channel: 185 (~0.73) on clear water so Caño Cristales riverbed shines through, 248 on caustic foam!
    alpha = np.clip(182.0 + 68.0 * foam_mask, 0, 255).astype(np.uint8)
    rgba = np.dstack([rgb.clip(0, 255).astype(np.uint8), alpha])
    albedo_water = Image.fromarray(rgba, mode="RGBA")

    # Dedicated scrolling foam emission / mask texture (for waterfalls, rapids & shorelines)
    foam_scroll = periodic_voronoi(N, 8, 14, seed=422, edge_dist=True)
    foam_bands = np.clip(((0.14 - foam_scroll) / 0.14), 0.0, 1.0)
    foam_rgb = np.stack([foam_bands * 235, foam_bands * 250, foam_bands * 255], axis=-1).clip(0, 255).astype(np.uint8)
    foam_emit = Image.fromarray(foam_rgb, mode="RGB")

    rgh_water = 0.07 + 0.55 * foam_mask
    save_set("water_stylized_2k", albedo_water, wave_h, rgh_water, normal_strength=2.0, emit_img=foam_emit)

    # 4B. Caño Cristales 5-Color Riverbed 2K (Macarenia clavigera crimson/magenta, gold sand, emerald moss, river stone)
    bed_macro = periodic_fbm(N, 5, 5, octaves=3, seed=450)
    pebbles = periodic_voronoi(N, 22, 22, seed=455, edge_dist=True)
    plant_swirl = periodic_fbm(N, 3, 9, octaves=3, seed=460)

    c_sand    = np.array([232, 198, 112], dtype=np.float32)
    c_crimson = np.array([218, 34, 82], dtype=np.float32)
    c_magenta = np.array([242, 74, 142], dtype=np.float32)
    c_emerald = np.array([36, 178, 92], dtype=np.float32)

    rgb_bed = c_sand.copy()[None, None, :] * np.ones((N, N, 1), dtype=np.float32)
    m_red = (plant_swirl > 0.44)[..., None].astype(np.float32)
    m_mag = (plant_swirl > 0.68)[..., None].astype(np.float32)
    m_grn = ((bed_macro > 0.60) & (plant_swirl <= 0.44))[..., None].astype(np.float32)

    rgb_bed = rgb_bed * (1 - m_grn) + c_emerald * m_grn
    rgb_bed = rgb_bed * (1 - m_red) + c_crimson * m_red
    rgb_bed = rgb_bed * (1 - m_mag) + c_magenta * m_mag
    crev = np.clip((0.06 - pebbles) / 0.06, 0.0, 1.0)[..., None]
    rgb_bed *= (1.0 - 0.28 * crev)

    save_set(
        "cano_cristales_bed_2k",
        Image.fromarray(rgb_bed.clip(0, 255).astype(np.uint8), "RGB"),
        np.clip(0.6 * (1.0 - crev[..., 0]) + 0.4 * plant_swirl, 0.0, 1.0),
        np.full((N, N), 0.48, dtype=np.float32),
        normal_strength=2.2,
    )


# ==============================================================================
# 5. VOLCANIC LAVA 2K & CEL-TOON FIRE 2K (Nevado del Ruiz / Galeras / Traps)
# ==============================================================================
def build_lava_and_fire():
    # 5A. Volcanic Lava 2K (Cracked dark basalt plates over incandescent magma veins)
    veins = periodic_voronoi(N, 8, 8, seed=501, edge_dist=True)
    flow = periodic_fbm(N, 4, 8, octaves=3, seed=507)
    score = veins + 0.14 * (flow - 0.5)

    c_white_hot = np.array([255, 246, 150], dtype=np.float32)
    c_orange    = np.array([255, 112, 16], dtype=np.float32)
    c_ruby      = np.array([186, 26, 12], dtype=np.float32)
    c_basalt    = np.array([34, 28, 30], dtype=np.float32)

    rgb_lava = np.broadcast_to(c_basalt, (N, N, 3)).copy()
    emit_lava = np.zeros((N, N, 3), dtype=np.float32)

    m_ruby = (score < 0.24)[..., None]
    m_org  = (score < 0.15)[..., None]
    m_hot  = (score < 0.065)[..., None]

    rgb_lava = np.where(m_ruby, c_ruby, rgb_lava)
    rgb_lava = np.where(m_org, c_orange, rgb_lava)
    rgb_lava = np.where(m_hot, c_white_hot, rgb_lava)

    emit_lava = np.where(m_ruby, c_ruby * 0.75, emit_lava)
    emit_lava = np.where(m_org, c_orange, emit_lava)
    emit_lava = np.where(m_hot, c_white_hot, emit_lava)

    crust_h = np.where(score >= 0.24, 0.75 + 0.25 * flow, 0.20)
    rgh_lava = np.where(score >= 0.24, 0.85, 0.18)
    save_set(
        "lava_volcanic_2k",
        Image.fromarray(rgb_lava.clip(0, 255).astype(np.uint8), "RGB"),
        crust_h.astype(np.float32),
        rgh_lava.astype(np.float32),
        normal_strength=2.8,
        emit_img=Image.fromarray(emit_lava.clip(0, 255).astype(np.uint8), "RGB"),
    )

    # 5B. Stylized Stepped Cel-Toon Fire 2K (UV-scroll ready along V!)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    # PIL y=0 is top (flame tips), y=N is bottom (blazing core)
    v_up = 1.0 - (yy / N)  # 0 at bottom core, 1 at top tips
    tongues = periodic_fbm(N, 7, 4, octaves=3, seed=530)
    flame_val = (1.0 - v_up) + 0.36 * (tongues - 0.5)

    c_core = np.array([255, 248, 136], dtype=np.float32)
    c_mid  = np.array([255, 132, 18], dtype=np.float32)
    c_tip  = np.array([228, 32, 22], dtype=np.float32)
    c_dark = np.array([52, 14, 14], dtype=np.float32)

    rgb_f = np.broadcast_to(c_dark, (N, N, 3)).copy()
    rgb_f = np.where((flame_val > 0.28)[..., None], c_tip, rgb_f)
    rgb_f = np.where((flame_val > 0.52)[..., None], c_mid, rgb_f)
    rgb_f = np.where((flame_val > 0.76)[..., None], c_core, rgb_f)

    alpha_f = np.where(flame_val > 0.28, 255, 0).astype(np.uint8)
    rgba_f = np.dstack([rgb_f.clip(0, 255).astype(np.uint8), alpha_f])
    emit_f = np.where((flame_val > 0.28)[..., None], rgb_f, 0.0).clip(0, 255).astype(np.uint8)

    save_set(
        "fire_toon_2k",
        Image.fromarray(rgba_f, "RGBA"),
        np.clip(flame_val, 0.0, 1.0).astype(np.float32),
        np.full((N, N), 0.25, dtype=np.float32),
        normal_strength=1.0,
        emit_img=Image.fromarray(emit_f, "RGB"),
    )


if __name__ == "__main__":
    print("=== Generating Upgraded & New 2K Seamless Colombian Map Textures ===")
    build_tropical_grass()
    build_granite_penol()
    build_colonial_architectural_sets()
    build_wood_and_zocalos()
    build_water_and_cano_cristales()
    build_lava_and_fire()
    print("=== ALL 11 x 2K SEAMLESS TEXTURE SETS GENERATED SUCCESSFULLY ===")
