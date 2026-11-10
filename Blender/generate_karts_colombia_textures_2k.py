#!/usr/bin/env python3
"""
Generates 2048x2048 (2K) Cultural Texture Atlas (Albedo, Normal, Roughness, Emission)
for the 10 Modular Colombian Karts & 40 Interchangeable Customization Props.
Grid layout: 8 columns x 4 rows = 32 UV tiles (each tile 256 x 512 px).
"""
import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = "/Users/luiispineda/Kart Wars/Blender/textures_2k"
os.makedirs(OUT_DIR, exist_ok=True)

W, H = 2048, 2048
COLS, ROWS = 8, 4
TW, TH = W // COLS, H // ROWS  # 256 x 512 per tile

albedo = Image.new("RGB", (W, H), (40, 40, 45))
rough = Image.new("L", (W, H), 115)
height = Image.new("L", (W, H), 128)
emit = Image.new("RGB", (W, H), (0, 0, 0))

da = ImageDraw.Draw(albedo)
dr = ImageDraw.Draw(rough)
dh = ImageDraw.Draw(height)
de = ImageDraw.Draw(emit)


def tile_box(idx):
    c = idx % COLS
    r = idx // COLS
    # Note: PIL y=0 is top; UV v=1 is top -> row 0 is v in [0.75, 1.0]
    x0, y0 = c * TW, r * TH
    return x0, y0, x0 + TW, y0 + TH


def fill_tile(idx, rgb, r_val=100, h_val=128, e_rgb=(0, 0, 0)):
    b = tile_box(idx)
    da.rectangle(b, fill=rgb)
    dr.rectangle(b, fill=r_val)
    dh.rectangle(b, fill=h_val)
    de.rectangle(b, fill=e_rgb)
    return b


# 0: Millonarios Royal Blue Metallic + White/Gold Championship Trim
x0, y0, x1, y1 = fill_tile(0, (8, 58, 168), r_val=68)
da.rectangle((x0, y0 + 210, x1, y0 + 275), fill=(245, 248, 255))
da.rectangle((x0, y0 + 200, x1, y0 + 210), fill=(238, 190, 45))
da.rectangle((x0, y0 + 275, x1, y0 + 285), fill=(238, 190, 45))
dh.rectangle((x0, y0 + 200, x1, y0 + 285), fill=148)

# 1: Millonarios Shield Blue/White Checkered & Gold Star Motif
x0, y0, x1, y1 = fill_tile(1, (245, 248, 255), r_val=75)
sq = 32
for ix in range(0, TW, sq):
    for iy in range(0, TH // 2, sq):
        if ((ix // sq) + (iy // sq)) % 2 == 0:
            da.rectangle((x0 + ix, y0 + iy, x0 + ix + sq, y0 + iy + sq), fill=(10, 62, 175))
da.rectangle((x0 + 18, y0 + TH // 2 + 18, x1 - 18, y1 - 18), fill=(10, 62, 175), outline=(238, 190, 45), width=8)
da.ellipse((x0 + 68, y0 + TH // 2 + 68, x1 - 68, y1 - 68), fill=(245, 248, 255), outline=(238, 190, 45), width=6)

# 2: Santa Fe Cardinal Crimson Red + White & Gold Racing Claw Stripes
x0, y0, x1, y1 = fill_tile(2, (208, 24, 38), r_val=68)
da.rectangle((x0, y0 + 205, x1, y0 + 280), fill=(248, 248, 250))
for k in range(3):
    yy = y0 + 90 + k * 28
    da.polygon([(x0 + 15, yy), (x1 - 25, yy - 12), (x1 - 15, yy + 4), (x0 + 15, yy + 10)], fill=(242, 192, 48))
    dh.polygon([(x0 + 15, yy), (x1 - 25, yy - 12), (x1 - 15, yy + 4), (x0 + 15, yy + 10)], fill=158)

# 3: Santa Fe Sculpted Lion Mane Deep Crimson & Rich Gold
x0, y0, x1, y1 = fill_tile(3, (178, 20, 32), r_val=82)
for iy in range(y0, y1, 36):
    da.arc((x0 - 20, iy, x1 + 20, iy + 54), 15, 165, fill=(235, 180, 40), width=7)
    dh.arc((x0 - 20, iy, x1 + 20, iy + 54), 15, 165, fill=172, width=7)

# 4: Yipao Cafetero Emerald Willys Green + Paisa Red/Yellow Trim
x0, y0, x1, y1 = fill_tile(4, (24, 128, 62), r_val=88)
da.rectangle((x0, y0 + 215, x1, y0 + 265), fill=(198, 32, 38))
da.rectangle((x0, y0 + 232, x1, y0 + 248), fill=(245, 202, 38))
for ix in range(x0 + 8, x1 - 8, 24):
    da.polygon([(ix, y0 + 240), (ix + 10, y0 + 225), (ix + 20, y0 + 240), (ix + 10, y0 + 255)], fill=(245, 202, 38))
    dh.polygon([(ix, y0 + 240), (ix + 10, y0 + 225), (ix + 20, y0 + 240), (ix + 10, y0 + 255)], fill=160)

# 5: Burlap Coffee Sack Weave (CAFÉ DE COLOMBIA)
x0, y0, x1, y1 = fill_tile(5, (194, 156, 108), r_val=205)
for ix in range(x0, x1, 8):
    da.line([(ix, y0), (ix, y1)], fill=(175, 138, 92), width=2)
    dh.line([(ix, y0), (ix, y1)], fill=152, width=2)
for iy in range(y0, y1, 8):
    da.line([(x0, iy), (x1, iy)], fill=(208, 172, 122), width=2)
    dh.line([(x0, iy), (x1, iy)], fill=106, width=2)
da.rectangle((x0 + 24, y0 + 190, x1 - 24, y0 + 225), fill=(185, 34, 34))
da.rectangle((x0 + 24, y0 + 280, x1 - 24, y0 + 310), fill=(22, 118, 56))

# 6: Polished Copper & Warm Brass (Greca Cafetera, Cornetas, Arpa Llanera)
x0, y0, x1, y1 = fill_tile(6, (214, 134, 68), r_val=48)
da.rectangle((x0, y0 + TH // 2, x1, y1), fill=(236, 186, 62))
for iy in range(y0, y1, 32):
    dh.line([(x0, iy), (x1, iy)], fill=150, width=3)

# 7: Chiva Rumbera Folkloric Fileteado (Colombian Yellow, Blue, Red Geometric Art)
x0, y0, x1, y1 = fill_tile(7, (248, 198, 28), r_val=82)
da.rectangle((x0, y0 + 140, x1, y0 + 250), fill=(16, 74, 184))
da.rectangle((x0, y0 + 250, x1, y0 + 360), fill=(214, 32, 38))
for ix in range(x0 + 16, x1 - 16, 48):
    da.polygon([(ix, y0 + 195), (ix + 20, y0 + 155), (ix + 40, y0 + 195), (ix + 20, y0 + 235)], fill=(248, 198, 28), outline=(255, 255, 255))
    da.ellipse((ix + 6, y0 + 280, ix + 34, y0 + 330), fill=(248, 198, 28), outline=(22, 175, 95), width=4)
    dh.polygon([(ix, y0 + 195), (ix + 20, y0 + 155), (ix + 40, y0 + 195), (ix + 20, y0 + 235)], fill=162)

# 8: Natural Warm Wood Planks & Woven Bamboo
x0, y0, x1, y1 = fill_tile(8, (148, 92, 48), r_val=155)
for ix in range(x0, x1, 32):
    da.line([(ix, y0), (ix, y1)], fill=(96, 56, 26), width=3)
    dh.line([(ix, y0), (ix, y1)], fill=90, width=3)
for iy in range(y0, y1, 14):
    da.line([(x0, iy), (x1, iy)], fill=(162, 104, 56), width=1)

# 9: Carnaval de Barranquilla Marimonda Magenta, Sunshine Yellow & Tropical Emerald
x0, y0, x1, y1 = fill_tile(9, (214, 34, 132), r_val=76)
da.polygon([(x0, y0 + 170), (x1, y0 + 110), (x1, y0 + 250), (x0, y0 + 290)], fill=(250, 212, 28))
da.polygon([(x0, y0 + 290), (x1, y0 + 250), (x1, y0 + 390), (x0, y0 + 420)], fill=(18, 178, 108))

# 10: Sombrero Vueltiao Caña Flecha Geometric Black & Cream Zenú Weave
x0, y0, x1, y1 = fill_tile(10, (242, 226, 188), r_val=168)
step = 24
for iy in range(y0, y1, step * 2):
    for ix in range(x0, x1, step * 2):
        da.polygon([(ix, iy + step), (ix + step, iy), (ix + 2 * step, iy + step), (ix + step, iy + 2 * step)], fill=(26, 24, 22))
        da.polygon([(ix + 6, iy + step), (ix + step, iy + 6), (ix + 2 * step - 6, iy + step), (ix + step, iy + 2 * step - 6)], fill=(242, 226, 188))
        dh.polygon([(ix, iy + step), (ix + step, iy), (ix + 2 * step, iy + step), (ix + step, iy + 2 * step)], fill=165)

# 11: El Dorado Muisca Hammered Gold Filigree Spirals
x0, y0, x1, y1 = fill_tile(11, (232, 182, 52), r_val=52)
for iy in range(y0 + 24, y1 - 24, 64):
    for ix in range(x0 + 24, x1 - 24, 64):
        da.ellipse((ix, iy, ix + 44, iy + 44), outline=(176, 124, 22), width=5)
        da.ellipse((ix + 10, iy + 10, ix + 34, iy + 34), outline=(255, 224, 110), width=4)
        dh.ellipse((ix, iy, ix + 44, iy + 44), outline=182, width=5)
        dh.ellipse((ix + 10, iy + 10, ix + 34, iy + 34), outline=195, width=4)

# 12: Glowing Muzo Emerald Crystal & Green Plasma Flame
x0, y0, x1, y1 = fill_tile(12, (16, 208, 112), r_val=28, e_rgb=(24, 225, 118))
for k in range(6):
    da.polygon([(x0 + 20 + k * 35, y0 + 40), (x0 + 55 + k * 30, y0 + 230), (x0 + 10 + k * 35, y0 + 420)], outline=(145, 255, 198), width=4)

# 13: Tienda Retro Chocoramo Dark Chocolate, Sponge Cake & Bright Orange Wrapper
x0, y0, x1, y1 = fill_tile(13, (246, 122, 24), r_val=82)
# Top third: rich dark chocolate glaze
da.rectangle((x0, y0, x1, y0 + 185), fill=(72, 38, 22))
dr.rectangle((x0, y0, x1, y0 + 185), fill=64)
# Middle band: golden sponge cake crumb
da.rectangle((x0, y0 + 185, x1, y0 + 295), fill=(242, 198, 106))
dr.rectangle((x0, y0 + 185, x1, y0 + 295), fill=195)
dh.rectangle((x0, y0 + 185, x1, y0 + 295), fill=146)

# 14: Bubblegum Pink Manzana Postobón Soda & Tapa Corona Metallic Pink
x0, y0, x1, y1 = fill_tile(14, (246, 88, 158), r_val=45, e_rgb=(85, 18, 48))
for iy in range(y0 + 20, y1 - 20, 38):
    for ix in range(x0 + 20, x1 - 20, 42):
        da.ellipse((ix, iy, ix + 14, iy + 14), fill=(255, 195, 225))
        de.ellipse((ix, iy, ix + 14, iy + 14), fill=(180, 65, 115))

# 15: Bogotá Expreso Capitalino Cherry Red, Transit Yellow & Hazard Stripes
x0, y0, x1, y1 = fill_tile(15, (218, 28, 36), r_val=68)
da.rectangle((x0, y0 + 210, x1, y0 + 295), fill=(250, 204, 24))
# Bottom quarter: yellow/black diagonal hazard stripes
da.rectangle((x0, y0 + 380, x1, y1), fill=(250, 204, 24))
for ix in range(-128, TW + 128, 36):
    da.polygon([(x0 + ix, y1), (x0 + ix + 18, y1), (x0 + ix + 90, y0 + 380), (x0 + ix + 72, y0 + 380)], fill=(24, 24, 28))

# 16: Glowing LED Route Display ("B99 TURBO") & Blue-Cyan Jet Nitro Flame
x0, y0, x1, y1 = fill_tile(16, (22, 24, 30), r_val=40)
# Top half: glowing amber-orange LED dots
for ix in range(x0 + 22, x1 - 22, 14):
    for iy in range(y0 + 70, y0 + 170, 14):
        if ((ix + iy) // 14) % 2 == 0:
            da.ellipse((ix, iy, ix + 9, iy + 9), fill=(255, 158, 22))
            de.ellipse((ix, iy, ix + 9, iy + 9), fill=(255, 145, 15))
# Bottom half: electric cyan-blue turbo plasma
da.rectangle((x0, y0 + TH // 2, x1, y1), fill=(35, 195, 255))
de.rectangle((x0, y0 + TH // 2, x1, y1), fill=(45, 210, 255))

# 17: Silletero Medellín Sky-Blue, Vintage Cream & Colorful Floral Silleta Mosaic
x0, y0, x1, y1 = fill_tile(17, (116, 192, 232), r_val=76)
da.rectangle((x0, y0 + 150, x1, y0 + 265), fill=(248, 236, 198))
# Bottom half: dense floral silleta mosaic (sunflowers, orchids, carnations, foliage)
da.rectangle((x0, y0 + 265, x1, y1), fill=(32, 134, 58))
flower_cols = [(250, 205, 28), (186, 68, 212), (238, 54, 96), (255, 245, 250), (250, 135, 32)]
for k in range(48):
    fx = x0 + 18 + (k * 37) % (TW - 36)
    fy = y0 + 282 + (k * 53) % (TH - 300)
    fc = flower_cols[k % len(flower_cols)]
    da.ellipse((fx - 14, fy - 14, fx + 14, fy + 14), fill=fc, outline=(25, 75, 32), width=2)
    da.ellipse((fx - 5, fy - 5, fx + 5, fy + 5), fill=(95, 52, 18))
    dh.ellipse((fx - 14, fy - 14, fx + 14, fy + 14), fill=175)

# 18: Cattleya Orchid Violet & Iridescent Emerald Hummingbird
x0, y0, x1, y1 = fill_tile(18, (164, 64, 196), r_val=65)
da.rectangle((x0, y0 + TH // 2, x1, y1), fill=(18, 172, 118))

# 19: Chigüiro Llanero Warm Cinnamon Capybara Fur & Tan Saddle Leather
x0, y0, x1, y1 = fill_tile(19, (182, 112, 66), r_val=172)
for k in range(220):
    fx = x0 + (k * 29) % (TW - 12)
    fy = y0 + (k * 43) % (TH // 2 - 14)
    da.line([(fx, fy), (fx + 8, fy + 5)], fill=(154, 90, 48), width=2)
    dh.line([(fx, fy), (fx + 8, fy + 5)], fill=148, width=2)
# Bottom half: stitched tan Llanero saddle leather
da.rectangle((x0, y0 + TH // 2, x1, y1), fill=(206, 144, 78))
for iy in range(y0 + TH // 2 + 16, y1 - 16, 18):
    da.line([(x0 + 18, iy), (x0 + 18, iy + 9)], fill=(248, 228, 175), width=3)
    da.line([(x1 - 18, iy), (x1 - 18, iy + 9)], fill=(248, 228, 175), width=3)

# 20: Dark Tire Rubber with Hex Soccer & Off-Road Lug Normal Relief
x0, y0, x1, y1 = fill_tile(20, (38, 40, 44), r_val=192)
for iy in range(y0 + 12, y1 - 12, 28):
    for ix in range(x0 + 12, x1 - 12, 32):
        off = 16 if ((iy // 28) % 2) else 0
        px = min(x1 - 14, ix + off)
        da.rectangle((px - 9, iy - 8, px + 9, iy + 8), fill=(30, 32, 36), outline=(52, 55, 60), width=2)
        dh.rectangle((px - 9, iy - 8, px + 9, iy + 8), fill=182)

# 21: Retro Whitewall Tire Sidewall & Charcoal Cockpit Seat
x0, y0, x1, y1 = fill_tile(21, (242, 242, 238), r_val=135)
da.rectangle((x0, y0 + TH // 2, x1, y1), fill=(52, 54, 60))
dr.rectangle((x0, y0 + TH // 2, x1, y1), fill=158)

# 22: Brushed Chrome / Silver Steel / Alloy Rim
x0, y0, x1, y1 = fill_tile(22, (206, 212, 222), r_val=42)
for iy in range(y0, y1, 10):
    da.line([(x0, iy), (x1, iy)], fill=(185, 192, 204), width=2)

# 23: Fiery Orange-Red Nitro Flame & Golden Empanada / Green Plantains
x0, y0, x1, y1 = fill_tile(23, (255, 96, 18), r_val=40)
de.rectangle((x0, y0, x1, y0 + TH // 2), fill=(255, 110, 20))
# Third quarter: Golden Crispy Empanada Crust & Horn Ivory
da.rectangle((x0, y0 + TH // 2, x1, y0 + 3 * TH // 4), fill=(238, 182, 64))
dr.rectangle((x0, y0 + TH // 2, x1, y0 + 3 * TH // 4), fill=145)
# Bottom quarter: Tropical Green Plantain & Rope Sisal
da.rectangle((x0, y0 + 3 * TH // 4, x1, y1), fill=(116, 178, 52))
dr.rectangle((x0, y0 + 3 * TH // 4, x1, y1), fill=140)

# 24: Pure Crisp White & Ivory Horn
x0, y0, x1, y1 = fill_tile(24, (244, 240, 228), r_val=88)

# 25: Headlamp Warm Glow & Taillight Ruby Glow
x0, y0, x1, y1 = fill_tile(25, (255, 246, 195), r_val=25, e_rgb=(255, 240, 175))
da.rectangle((x0, y0 + TH // 2, x1, y1), fill=(245, 32, 42))
de.rectangle((x0, y0 + TH // 2, x1, y1), fill=(235, 25, 35))

# 26: Matte Jet Black Rubber / Accordion / Grille / Eyes
x0, y0, x1, y1 = fill_tile(26, (22, 24, 28), r_val=165)

# 27: Dark Tinted Windshield Glass
x0, y0, x1, y1 = fill_tile(27, (48, 76, 104), r_val=22)

# Convert height map to tangent-space Normal Map (OpenGL +Y)
h_arr = np.asarray(height.filter(ImageFilter.GaussianBlur(radius=1.1)), dtype=np.float32) / 255.0
dzdx = np.gradient(h_arr, axis=1) * 3.2
dzdy = np.gradient(h_arr, axis=0) * 3.2
nx = -dzdx
ny = dzdy
nz = np.ones_like(h_arr)
norm = np.sqrt(nx * nx + ny * ny + nz * nz)
rgb_norm = np.stack([
    ((nx / norm) * 0.5 + 0.5) * 255.0,
    ((ny / norm) * 0.5 + 0.5) * 255.0,
    ((nz / norm) * 0.5 + 0.5) * 255.0,
], axis=-1).clip(0, 255).astype(np.uint8)
normal_img = Image.fromarray(rgb_norm, mode="RGB")

albedo.save(os.path.join(OUT_DIR, "karts_colombia_2k_albedo.png"))
normal_img.save(os.path.join(OUT_DIR, "karts_colombia_2k_normal.png"))
rough.save(os.path.join(OUT_DIR, "karts_colombia_2k_rough.png"))
emit.save(os.path.join(OUT_DIR, "karts_colombia_2k_emit.png"))
print("Generated 2K Colombian Karts Atlas maps in", OUT_DIR)
