#!/usr/bin/env python3
"""
Generates a 2048x2048 4-Quadrant Hand-Painted + PBR Texture Atlas
(Albedo, OpenGL Normal Map, Roughness Map) for the Game-Ready Character
matching the user's Character Blueprint (FRONT, 3/4, SIDE, BACK).
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = "/Users/luiispineda/Kart Wars/Blender/textures_2k"
os.makedirs(OUT_DIR, exist_ok=True)
N = 2048

rng = np.random.default_rng(20261028)

albedo = np.zeros((N, N, 3), dtype=np.float32)
height = np.zeros((N, N), dtype=np.float32)
rough  = np.full((N, N), 0.65, dtype=np.float32)

# Helper: tileable multi-scale noise
def smooth_noise(h, w, scale_px, seed_offset=0):
    r = np.random.default_rng(1000 + seed_offset)
    gh = max(2, h // scale_px)
    gw = max(2, w // scale_px)
    small = r.uniform(-1.0, 1.0, (gh, gw)).astype(np.float32)
    img = Image.fromarray(((small * 0.5 + 0.5) * 255.0).astype(np.uint8), mode="L")
    img = img.resize((w, h), resample=Image.BICUBIC)
    return (np.asarray(img, dtype=np.float32) / 255.0) * 2.0 - 1.0

H2 = N // 2  # 1024

# Note on image coordinates vs UV coordinates:
# In Blender UV: v=1.0 is TOP of image (row 0), v=0.0 is BOTTOM of image (row N-1).
# Quadrant TL (rows 0..1024, cols 0..1024)   -> UV u:[0.0..0.5], v:[0.5..1.0] : SKIN + ROSY BLUSH
# Quadrant TR (rows 0..1024, cols 1024..2048)-> UV u:[0.5..1.0], v:[0.5..1.0] : BURGUNDY T-SHIRT
# Quadrant BL (rows 1024..2048, cols 0..1024)-> UV u:[0.0..0.5], v:[0.0..0.5] : BLUE DENIM JEANS (Front/Back + Pockets + Cuff)
# Quadrant BR (rows 1024..2048, cols 1024..2048)-> UV u:[0.5..1.0], v:[0.0..0.5] : HAIR, GLASSES, SNEAKERS, SOLE/WHITE, MOUTH/PUPIL

# ==============================================================================
# 1. QUADRANT TL (Skin & Rosy Cheek/Nose Blush) - rows 0:H2, cols 0:H2
# ==============================================================================
skin_base = np.array([0.988, 0.659, 0.541], dtype=np.float32)  # #FCA88A exact blueprint peach
n_skin = smooth_noise(H2, H2, 48, 1) * 0.018 + smooth_noise(H2, H2, 14, 2) * 0.008
skin_tile = np.clip(skin_base[None, None, :] + n_skin[:, :, None], 0.0, 1.0)

# Add soft rosy blush zone centered around UV (u=0.25, v=0.75) -> pixel (row=512, col=512)
yy, xx = np.mgrid[0:H2, 0:H2].astype(np.float32)
dist_blush = np.sqrt(((xx - 512.0) / 170.0)**2 + ((yy - 512.0) / 170.0)**2)
blush_mask = np.clip(1.0 - dist_blush, 0.0, 1.0) ** 1.6
blush_col = np.array([0.925, 0.475, 0.415], dtype=np.float32)  # #EC796A warm nose/cheek blush
skin_tile = skin_tile * (1.0 - 0.65 * blush_mask[:, :, None]) + blush_col[None, None, :] * (0.65 * blush_mask[:, :, None])

albedo[0:H2, 0:H2] = skin_tile
height[0:H2, 0:H2] = n_skin * 0.15
rough[0:H2, 0:H2]  = 0.56 - 0.05 * blush_mask

# ==============================================================================
# 2. QUADRANT TR (Burgundy Cotton T-Shirt #932B23) - rows 0:H2, cols H2:N
# ==============================================================================
shirt_base = np.array([0.576, 0.169, 0.137], dtype=np.float32)  # #932B23 exact blueprint burgundy
yy_s, xx_s = np.mgrid[0:H2, 0:H2].astype(np.float32)
# Fine jersey cotton knit micro-pattern + painterly broad cloth shading
knit_x = np.sin(xx_s * (2.0 * np.pi / 5.0)) * 0.5
knit_y = np.sin(yy_s * (2.0 * np.pi / 6.0)) * 0.5
knit = (knit_x * 0.6 + knit_y * 0.4) * 0.025
broad_s = smooth_noise(H2, H2, 96, 11) * 0.032 + smooth_noise(H2, H2, 28, 12) * 0.015

# Vertical subtle gradient (slightly warmer upper chest, richer shadow near bottom hem)
grad_v = (1.0 - yy_s / H2) * 0.05 - 0.02
shirt_tile = np.clip(shirt_base[None, None, :] * (1.0 + broad_s[:, :, None] + grad_v[:, :, None]) + knit[:, :, None]*0.4, 0.0, 1.0)

# Ribbed crew-neck collar strip at top rows 0..85 (UV v: 0.96..1.0)
rib = np.sin(xx_s[0:85, :] * (2.0 * np.pi / 7.0)) * 0.06
shirt_tile[0:85, :] = np.clip(shirt_tile[0:85, :] * 0.88 + rib[:, :, None] * 0.25, 0.0, 1.0)
# Hem double-stitch line near bottom rows 965..980
shirt_tile[968:974, :] *= 0.76
shirt_tile[980:985, :] *= 0.76

albedo[0:H2, H2:N] = shirt_tile
height[0:H2, H2:N] = knit * 1.8 + broad_s * 0.6
height[0:85, H2:N] += rib * 2.2
rough[0:H2, H2:N]  = 0.78 + smooth_noise(H2, H2, 32, 13) * 0.04

# ==============================================================================
# 3. QUADRANT BL (Blue Denim Jeans + Pockets + Seams + Rolled Cuff) - rows H2:N, cols 0:H2
#    Left half cols 0..512 (UV u: 0.00..0.25) = FRONT JEANS
#    Right half cols 512..1024 (UV u: 0.25..0.50) = BACK JEANS
#    Bottom rows 1870..2048 (UV v: 0.00..0.087) = LIGHT-BLUE ROLLED CUFF (#7B9EB8)
# ==============================================================================
denim_base = np.array([0.243, 0.420, 0.557], dtype=np.float32)  # #3E6B8E exact blueprint blue jeans
cuff_base  = np.array([0.482, 0.620, 0.722], dtype=np.float32)  # #7B9EB8 rolled light-blue cuff

yy_d, xx_d = np.mgrid[0:H2, 0:H2].astype(np.float32)
# 45-degree diagonal denim twill weave!
twill = np.sin((xx_d + yy_d * 1.3) * (2.0 * np.pi / 5.5)) * 0.032
slub_v = smooth_noise(H2, H2, 18, 21) * 0.025 + smooth_noise(H2, H2, 72, 22) * 0.035

denim_tile = np.clip(denim_base[None, None, :] * (1.0 + slub_v[:, :, None]) + twill[:, :, None] * 0.55, 0.0, 1.0)
cuff_rows = 165  # bottom 165 px of quadrant = UV v: 0.00..0.08
denim_tile[H2 - cuff_rows:H2, :] = np.clip(
    cuff_base[None, None, :] * (1.0 + slub_v[H2 - cuff_rows:H2, :, None]*0.7) + twill[H2 - cuff_rows:H2, :, None]*0.45,
    0.0, 1.0
)

# Draw crisp blueprint denim seams, fly, curved front pockets, and 5-sided back pockets via PIL!
denim_pil = Image.fromarray((denim_tile * 255.0).astype(np.uint8), mode="RGB")
seam_h_pil = Image.new("L", (H2, H2), color=128)
draw_c = ImageDraw.Draw(denim_pil)
draw_h = ImageDraw.Draw(seam_h_pil)

seam_dark = (26, 48, 68)     # Crisp dark blueprint denim outline seam
stitch_col = (145, 182, 212) # Subtle light denim topstitch highlight

# Top cuff border line
y_cuff = H2 - cuff_rows
draw_c.line([(0, y_cuff), (H2, y_cuff)], fill=seam_dark, width=8)
draw_h.line([(0, y_cuff), (H2, y_cuff)], fill=35, width=10)

# Outer & inner vertical leg seams at x=8, 256, 504, 520, 768, 1016
for sx in (10, 502, 522, 1014):
    draw_c.line([(sx, 0), (sx, H2)], fill=seam_dark, width=7)
    draw_h.line([(sx, 0), (sx, H2)], fill=55, width=8)

# FRONT JEANS (cols 0..512): Center fly (x=256, y=0..240) + J-stitch + Curved Front Hip Pockets!
draw_c.line([(256, 0), (256, 250)], fill=seam_dark, width=8)
draw_c.arc([(230, 180), (282, 265)], start=0, end=180, fill=seam_dark, width=6)
draw_h.line([(256, 0), (256, 250)], fill=45, width=9)

# Left & Right curved front pockets (matching FRONT blueprint!)
draw_c.arc([(-45, -55), (165, 165)], start=0, end=95, fill=seam_dark, width=8)
draw_c.arc([(347, -55), (557, 165)], start=85, end=180, fill=seam_dark, width=8)
draw_h.arc([(-45, -55), (165, 165)], start=0, end=95, fill=45, width=10)
draw_h.arc([(347, -55), (557, 165)], start=85, end=180, fill=45, width=10)

# BACK JEANS (cols 512..1024): Center rear seam + Two 5-Sided Pentagon Back Pockets (matching BACK blueprint!)
draw_c.line([(768, 0), (768, 260)], fill=seam_dark, width=8)
draw_h.line([(768, 0), (768, 260)], fill=45, width=9)

for px_c in (635, 901):
    pw, ph_top, ph_mid, ph_bot = 66, 58, 165, 205
    pts = [
        (px_c - pw, ph_top),
        (px_c + pw, ph_top),
        (px_c + pw, ph_mid),
        (px_c,      ph_bot),
        (px_c - pw, ph_mid),
        (px_c - pw, ph_top),
    ]
    draw_c.polygon(pts[:-1], fill=(54, 96, 128))
    draw_c.line(pts, fill=seam_dark, width=8)
    draw_h.polygon(pts[:-1], fill=175)
    draw_h.line(pts, fill=45, width=10)

denim_final = np.asarray(denim_pil, dtype=np.float32) / 255.0
seam_h_arr  = (np.asarray(seam_h_pil.filter(ImageFilter.GaussianBlur(radius=1.4)), dtype=np.float32) - 128.0) / 128.0

albedo[H2:N, 0:H2] = denim_final
height[H2:N, 0:H2] = twill * 1.6 + slub_v * 0.5 + seam_h_arr * 0.35
rough[H2:N, 0:H2]  = 0.80 + smooth_noise(H2, H2, 24, 25) * 0.04

# ==============================================================================
# 4. QUADRANT BR (Hair, Glasses, Gray Sneakers, White Sole/Sclera, Mouth/Pupil)
#    Sub-grid 2x2 inside rows H2:N (1024..2048), cols H2:N (1024..2048):
#    - Top-Left  (rows 1024..1536, cols 1024..1536) -> UV u:[0.50..0.75], v:[0.25..0.50]: DARK CHARCOAL HAIR (#323437)
#    - Top-Right (rows 1024..1536, cols 1536..2048) -> UV u:[0.75..1.00], v:[0.25..0.50]: GRAY SNEAKER CANVAS (#6C7175)
#    - Bot-Left  (rows 1536..2048, cols 1024..1536) -> UV u:[0.50..0.75], v:[0.00..0.25]: MATTE BLACK GLASSES/PUPIL (#1D1F22)
#    - Bot-Right (rows 1536..2048, cols 1536..2048) -> UV u:[0.75..1.00], v:[0.00..0.25]:
#         Left strip cols 1536..1850 = CRISP WHITE RUBBER SOLE / LACES / SCLERA (#F4F6F8)
#         Right strip cols 1850..2048 = MOUTH / LIP BURGUNDY ROSE (#962824)
# ==============================================================================
Q4 = 512

# 4a) Hair (#323437) with stylized anisotropic strand brush texture
hair_base = np.array([0.196, 0.204, 0.216], dtype=np.float32)
yy_h, xx_h = np.mgrid[0:Q4, 0:Q4].astype(np.float32)
strands = smooth_noise(Q4, 64, 8, 31)
strands_img = Image.fromarray(((strands * 0.5 + 0.5) * 255).astype(np.uint8)).resize((Q4, Q4), Image.BICUBIC)
strand_arr = ((np.asarray(strands_img, dtype=np.float32) / 255.0) - 0.5) * 0.055
albedo[H2:H2+Q4, H2:H2+Q4] = np.clip(hair_base[None, None, :] + strand_arr[:, :, None], 0.0, 1.0)
height[H2:H2+Q4, H2:H2+Q4] = strand_arr * 2.2
rough[H2:H2+Q4, H2:H2+Q4]  = 0.52

# 4b) Gray Sneaker Canvas (#6C7175)
shoe_base = np.array([0.424, 0.443, 0.459], dtype=np.float32)
canvas_n = (np.sin(xx_h * (2*np.pi/4.0)) + np.sin(yy_h * (2*np.pi/4.0))) * 0.018 + smooth_noise(Q4, Q4, 24, 32)*0.02
albedo[H2:H2+Q4, H2+Q4:N] = np.clip(shoe_base[None, None, :] + canvas_n[:, :, None], 0.0, 1.0)
height[H2:H2+Q4, H2+Q4:N] = canvas_n * 1.8
rough[H2:H2+Q4, H2+Q4:N]  = 0.74

# 4c) Matte Black Glasses & Pupils (#1A1C1F)
blk_base = np.array([0.102, 0.110, 0.122], dtype=np.float32)
albedo[H2+Q4:N, H2:H2+Q4] = blk_base[None, None, :]
height[H2+Q4:N, H2:H2+Q4] = 0.0
rough[H2+Q4:N, H2:H2+Q4]  = 0.28  # Smooth sleek acetate frames & glossy pupils!

# 4d) White Sole / Laces / Sclera (cols 1536..1856) + Mouth Burgundy-Rose (cols 1856..2048)
wht_base = np.array([0.960, 0.968, 0.976], dtype=np.float32)
mth_base = np.array([0.588, 0.157, 0.141], dtype=np.float32)
albedo[H2+Q4:N, H2+Q4:1856] = wht_base[None, None, :]
rough[H2+Q4:N, H2+Q4:1856]  = 0.42
albedo[H2+Q4:N, 1856:N]     = mth_base[None, None, :]
rough[H2+Q4:N, 1856:N]      = 0.55

# Convert Height Map -> OpenGL Tangent-Space Normal Map (R=+X, G=+Y, B=+Z)
dy, dx = np.gradient(height)
strength = 3.2
nx = -dx * strength
ny =  dy * strength  # OpenGL +Y is Up (row decreasing)
nz = np.ones_like(height)
norm_len = np.sqrt(nx*nx + ny*ny + nz*nz)
nx /= norm_len
ny /= norm_len
nz /= norm_len
normal_rgb = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1)

Image.fromarray((np.clip(albedo, 0, 1) * 255).astype(np.uint8), mode="RGB").save(
    os.path.join(OUT_DIR, "character_blueprint_2k_albedo.png")
)
Image.fromarray((np.clip(normal_rgb, 0, 1) * 255).astype(np.uint8), mode="RGB").save(
    os.path.join(OUT_DIR, "character_blueprint_2k_normal.png")
)
Image.fromarray((np.clip(rough, 0, 1) * 255).astype(np.uint8), mode="L").save(
    os.path.join(OUT_DIR, "character_blueprint_2k_rough.png")
)
print("Generated 2048x2048 Character PBR Texture Atlas successfully!")
