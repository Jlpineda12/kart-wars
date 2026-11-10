#!/usr/bin/env python3
"""
Kart Wars Colombia — 2K (2048x2048) Seamless Race Road Surface Textures
=======================================================================
Generates 6 additional stylized cel-painterly 2K seamless road surface texture sets
(complementing cobblestone_2k, wood_planks_2k, and cano_cristales_bed_2k) for both
Blender modular road props (`00_Carreteras_Biomas`) and Unity 10-Map procedural tracks:
  1. road_asfalto_colombia_2k  (Stylized race tarmac with crisp yellow center & white edge lines)
  2. road_tierra_2k            (Trocha Cafetera / packed Andean red-brown dirt road + tire ruts)
  3. road_arena_2k             (Packed Caribbean & Guajira golden racing sand + ripples & shells)
  4. road_nieve_hielo_2k       (Nevado del Ruiz compacted snow + crystalline cyan glacier ice veins)
  5. road_basalto_2k           (Volcanic basalt stone slabs + subtle glowing amber magma fissures)
  6. road_halita_sal_2k        (Zipaquirá carved purple-violet halite salt blocks + glowing veins)
"""

import os
import sys
import math
import numpy as np
from PIL import Image

BLENDER_DIR = "/Users/luiispineda/Kart Wars/Blender"
if BLENDER_DIR not in sys.path:
    sys.path.insert(0, BLENDER_DIR)

from generate_all_colombia_2k_textures import (
    N, periodic_noise, periodic_fbm, periodic_voronoi, save_set
)


def make_road_asfalto():
    print("  [1/6] Generating road_asfalto_colombia_2k...")
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    n_base = periodic_fbm(N, 8, 8, octaves=4, seed=201)
    n_fine = periodic_fbm(N, 32, 32, octaves=2, seed=207)

    # Clean cel-stylized dark slate asphalt (never noisy static)
    shade = np.where(n_base > 0.58, 1.07, np.where(n_base < 0.36, 0.93, 1.00))
    # Subtle darker rubber racing grooves at U ~ 0.30 and 0.70
    groove = np.exp(-((xx - 0.30) / 0.11) ** 2) + np.exp(-((xx - 0.70) / 0.11) ** 2)
    shade = shade * (1.0 - 0.08 * groove)

    r = 56.0 * shade + 8.0 * (n_fine - 0.5)
    g = 60.0 * shade + 8.0 * (n_fine - 0.5)
    b = 68.0 * shade + 9.0 * (n_fine - 0.5)

    # Crisp Colombian double yellow center line (dashed/solid) + white shoulder lines
    center_double = ((np.abs(xx - 0.487) < 0.0085) | (np.abs(xx - 0.513) < 0.0085)).astype(np.float32)
    edge_white = ((np.abs(xx - 0.055) < 0.011) | (np.abs(xx - 0.945) < 0.011)).astype(np.float32)
    paint_wear = np.where(periodic_fbm(N, 12, 24, octaves=3, seed=213) > 0.16, 1.0, 0.82)

    yel_m = center_double * paint_wear
    wht_m = edge_white * paint_wear

    r = r * (1.0 - yel_m) + 246.0 * yel_m
    g = g * (1.0 - yel_m) + 196.0 * yel_m
    b = b * (1.0 - yel_m) + 34.0 * yel_m

    r = r * (1.0 - wht_m) + 238.0 * wht_m
    g = g * (1.0 - wht_m) + 240.0 * wht_m
    b = b * (1.0 - wht_m) + 244.0 * wht_m

    rgb = np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)
    hgt = np.clip(0.5 + 0.18 * (n_fine - 0.5) + 0.08 * (yel_m + wht_m), 0.0, 1.0)
    rgh = np.clip(0.76 - 0.12 * groove - 0.15 * (yel_m + wht_m), 0.35, 0.92)
    save_set("road_asfalto_colombia_2k", Image.fromarray(rgb, "RGB"), hgt, rgh, normal_strength=1.5)


def make_road_tierra():
    print("  [2/6] Generating road_tierra_2k...")
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    n_macro = periodic_fbm(N, 6, 8, octaves=4, seed=301)
    n_mid = periodic_fbm(N, 22, 22, octaves=3, seed=305)
    n_peb = periodic_voronoi(N, 36, 36, seed=309, edge_dist=False)
    n_rut_wobble = periodic_fbm(N, 4, 10, octaves=3, seed=315) * 0.025

    # Compacted racing tire tracks along V (U ~ 0.28, 0.72)
    x_w = xx + n_rut_wobble - 0.012
    tread = 0.5 + 0.5 * np.sin(yy * 2.0 * math.pi * 64.0)
    rut_mask = np.exp(-((x_w - 0.28) / 0.095) ** 2) + np.exp(-((x_w - 0.72) / 0.095) ** 2)
    rut_mask = np.clip(rut_mask, 0.0, 1.0)

    # Rich warm Colombian Andean / Coffee-country terracotta-sienna dirt (stepped 3-band cel tones)
    band = np.where(n_macro > 0.60, 1.11, np.where(n_macro < 0.36, 0.89, 1.00))
    # Irregular organic gravel flecks (warped by n_mid so zero round polka dots!)
    pebbles = ((n_peb + 0.28 * (n_mid - 0.5) < 0.095) & (n_mid > 0.54)).astype(np.float32) * (1.0 - 0.80 * rut_mask)

    r = (158.0 * band + 14.0 * (n_mid - 0.5) - 24.0 * rut_mask) * (1.0 - pebbles) + 184.0 * pebbles
    g = (98.0 * band + 10.0 * (n_mid - 0.5) - 16.0 * rut_mask) * (1.0 - pebbles) + 144.0 * pebbles
    b = (60.0 * band + 7.0 * (n_mid - 0.5) - 10.0 * rut_mask) * (1.0 - pebbles) + 110.0 * pebbles

    # Grassy/earthy outer shoulder tint near U=0 and U=1
    edge = np.clip(1.0 - np.minimum(xx, 1.0 - xx) / 0.08, 0.0, 1.0)
    r = r * (1.0 - 0.38 * edge) + 102.0 * (0.38 * edge)
    g = g * (1.0 - 0.38 * edge) + 96.0 * (0.38 * edge)
    b = b * (1.0 - 0.38 * edge) + 50.0 * (0.38 * edge)

    rgb = np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)
    hgt = np.clip(0.52 + 0.22 * (n_macro - 0.5) - 0.16 * rut_mask + 0.06 * rut_mask * tread + 0.14 * pebbles, 0.0, 1.0)
    rgh = np.clip(0.86 - 0.14 * rut_mask, 0.55, 0.96)
    save_set("road_tierra_2k", Image.fromarray(rgb), hgt, rgh, normal_strength=2.4)


def make_road_arena():
    print("  [3/6] Generating road_arena_2k...")
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    n_dune = periodic_fbm(N, 5, 7, octaves=4, seed=401)
    n_grain = periodic_fbm(N, 26, 26, octaves=3, seed=409)

    # Wind-swept seamless sand ripples
    ripple_phase = (yy * 24.0 + xx * 3.0 + 0.55 * n_dune) * 2.0 * math.pi
    ripples = 0.5 + 0.5 * np.sin(ripple_phase)

    # Compacted racing groove in center where karts pack the sand smooth
    pack = np.exp(-((xx - 0.32) / 0.12) ** 2) + np.exp(-((xx - 0.68) / 0.12) ** 2)
    pack = np.clip(pack, 0.0, 1.0)
    ripples_eff = ripples * (1.0 - 0.65 * pack) + 0.5 * (0.65 * pack)

    # Golden Caribbean / Cabo de la Vela sunlit sand palette
    band = np.where(n_dune > 0.60, 1.07, np.where(n_dune < 0.34, 0.93, 1.00))
    r = (234.0 * band + 15.0 * (ripples_eff - 0.5) - 14.0 * pack)
    g = (198.0 * band + 14.0 * (ripples_eff - 0.5) - 13.0 * pack)
    b = (138.0 * band + 10.0 * (ripples_eff - 0.5) - 10.0 * pack)

    # Tiny irregular shell/coral sparkles on outer sand shoulders only
    v_sh = periodic_voronoi(N, 40, 40, seed=419, edge_dist=False)
    shells = ((v_sh + 0.25 * (n_grain - 0.5) < 0.07) & (n_grain > 0.62)).astype(np.float32) * (1.0 - 0.85 * pack)
    r = r * (1.0 - 0.55 * shells) + 252.0 * (0.55 * shells)
    g = g * (1.0 - 0.55 * shells) + 240.0 * (0.55 * shells)
    b = b * (1.0 - 0.55 * shells) + 218.0 * (0.55 * shells)

    rgb = np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)
    hgt = np.clip(0.50 + 0.22 * (ripples_eff - 0.5) + 0.10 * (n_grain - 0.5) - 0.08 * pack, 0.0, 1.0)
    rgh = np.clip(0.80 - 0.12 * pack, 0.52, 0.92)
    save_set("road_arena_2k", Image.fromarray(rgb), hgt, rgh, normal_strength=2.0)


def make_road_nieve_hielo():
    print("  [4/6] Generating road_nieve_hielo_2k...")
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    n_snow = periodic_fbm(N, 6, 8, octaves=4, seed=501)
    v_cracks = periodic_voronoi(N, 12, 12, seed=509, edge_dist=True)

    # Exposed crystalline cyan glacier ice lane in center + snowy banks on outer shoulders
    ice_lane = np.clip(np.exp(-((xx - 0.50) / 0.28) ** 2) * (0.65 + 0.55 * (1.0 - n_snow)), 0.0, 1.0)
    vein = np.clip((0.14 - v_cracks) / 0.14, 0.0, 1.0) * ice_lane

    # Crisp cool-white Andean snow + turquoise-cyan glacier ice + bright ice fracture lines
    snow_r, snow_g, snow_b = 234.0, 244.0, 253.0
    ice_r, ice_g, ice_b = 132.0, 206.0, 242.0

    shade = np.where(n_snow > 0.58, 1.04, np.where(n_snow < 0.35, 0.94, 1.00))
    r = (snow_r * (1.0 - ice_lane) + ice_r * ice_lane) * shade
    g = (snow_g * (1.0 - ice_lane) + ice_g * ice_lane) * shade
    b = (snow_b * (1.0 - ice_lane) + ice_b * ice_lane) * shade

    r = r * (1.0 - 0.7 * vein) + 245.0 * (0.7 * vein)
    g = g * (1.0 - 0.7 * vein) + 252.0 * (0.7 * vein)
    b = b * (1.0 - 0.7 * vein) + 255.0 * (0.7 * vein)

    rgb = np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)
    hgt = np.clip(0.55 + 0.22 * (n_snow - 0.5) * (1.0 - 0.5 * ice_lane) - 0.18 * vein, 0.0, 1.0)
    rgh = np.clip(0.74 * (1.0 - ice_lane) + 0.22 * ice_lane, 0.18, 0.88)
    save_set("road_nieve_hielo_2k", Image.fromarray(rgb, "RGB"), hgt, rgh, normal_strength=2.1)


def make_road_basalto():
    print("  [5/6] Generating road_basalto_2k...")
    v_edge = periodic_voronoi(N, 14, 14, seed=601, edge_dist=True)
    n_ash = periodic_fbm(N, 8, 8, octaves=4, seed=611)
    n_grain = periodic_fbm(N, 24, 24, octaves=2, seed=617)

    crack = np.clip((0.085 - v_edge) / 0.085, 0.0, 1.0)
    bevel = np.clip((0.18 - v_edge) / 0.18, 0.0, 1.0) * (1.0 - crack)
    # Subtle ember glow inside deeper volcanic cracks
    ember = np.clip((0.038 - v_edge) / 0.038, 0.0, 1.0) * np.clip(n_ash * 1.4, 0.0, 1.0)

    slab_tone = np.where(n_ash > 0.60, 1.12, np.where(n_ash < 0.34, 0.90, 1.00)) + 0.08 * bevel
    r = (64.0 * slab_tone + 6.0 * (n_grain - 0.5)) * (1.0 - crack) + 32.0 * crack
    g = (62.0 * slab_tone + 6.0 * (n_grain - 0.5)) * (1.0 - crack) + 28.0 * crack
    b = (70.0 * slab_tone + 7.0 * (n_grain - 0.5)) * (1.0 - crack) + 30.0 * crack

    r = np.clip(r + 225.0 * ember, 0, 255)
    g = np.clip(g + 92.0 * ember, 0, 255)
    b = np.clip(b + 16.0 * ember, 0, 255)

    rgb = np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)
    emit_rgb = np.stack([255.0 * ember, 104.0 * ember, 18.0 * ember], axis=-1).clip(0, 255).astype(np.uint8)
    hgt = np.clip(0.65 - 0.45 * crack + 0.12 * (n_ash - 0.5), 0.0, 1.0)
    rgh = np.clip(0.72 + 0.15 * crack - 0.30 * ember, 0.30, 0.92)
    save_set(
        "road_basalto_2k",
        Image.fromarray(rgb),
        hgt,
        rgh,
        normal_strength=3.0,
        emit_img=Image.fromarray(emit_rgb),
    )


def make_road_halita_sal():
    print("  [6/6] Generating road_halita_sal_2k...")
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    n_crys = periodic_fbm(N, 8, 12, octaves=4, seed=701)
    v_vein = periodic_voronoi(N, 16, 16, seed=709, edge_dist=True)

    # Carved salt block joints + crystalline cyan/magenta halite veins (Zipaquirá Salt Cathedral)
    gx = np.abs(((xx * 8.0) % 1.0) - 0.5)
    gy = np.abs(((yy * 8.0 + 0.5 * (np.floor(xx * 8.0) % 2.0)) % 1.0) - 0.5)
    joint = ((gx > 0.465) | (gy > 0.465)).astype(np.float32)
    glow_vein = np.clip((0.06 - v_vein) / 0.06, 0.0, 1.0) * (1.0 - 0.5 * joint)

    band = np.where(n_crys > 0.58, 1.12, np.where(n_crys < 0.34, 0.88, 1.00))
    r = 104.0 * band * (1.0 - 0.35 * joint) + 125.0 * glow_vein
    g = 82.0 * band * (1.0 - 0.35 * joint) + 215.0 * glow_vein
    b = 148.0 * band * (1.0 - 0.35 * joint) + 250.0 * glow_vein

    rgb = np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)
    emit_rgb = np.stack([88.0 * glow_vein, 185.0 * glow_vein, 245.0 * glow_vein], axis=-1).clip(0, 255).astype(np.uint8)
    hgt = np.clip(0.60 - 0.25 * joint + 0.16 * (n_crys - 0.5) + 0.12 * glow_vein, 0.0, 1.0)
    rgh = np.clip(0.52 + 0.22 * joint - 0.20 * glow_vein, 0.24, 0.85)
    save_set(
        "road_halita_sal_2k",
        Image.fromarray(rgb, "RGB"),
        hgt,
        rgh,
        normal_strength=2.5,
        emit_img=Image.fromarray(emit_rgb, "RGB"),
    )


if __name__ == "__main__":
    print("=== GENERATING 6 x 2K SEAMLESS RACE ROAD SURFACE TEXTURE SETS ===")
    make_road_asfalto()
    make_road_tierra()
    make_road_arena()
    make_road_nieve_hielo()
    make_road_basalto()
    make_road_halita_sal()
    print("=== ALL 6 x 2K RACE ROAD TEXTURES SAVED TO BLENDER + UNITY RESOURCES! ===")
