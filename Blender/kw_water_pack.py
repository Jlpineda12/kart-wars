# Packs the Blender masks (kw_water_textures.py) into the game's textures:
#   KW_WaterMasks.png  R caustics, G foam, B height, A glint
#   KW_WaterNormal.png tangent-less normal (x, z in RG), mip-mapped by Unity
#   KW_LavaMasks.png   R cracks, G flow
# Run: python3 Blender/kw_water_pack.py
import os
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
IN = os.path.join(HERE, "Renders", "water_masks")
OUT = os.path.normpath(os.path.join(HERE, "..", "Assets", "Resources", "Water"))
os.makedirs(OUT, exist_ok=True)
L = lambda n: Image.open(os.path.join(IN, n + ".png")).convert("L")
Image.merge("RGBA", (L("caustics"), L("foam"), L("height"), L("glint"))).save(os.path.join(OUT, "KW_WaterMasks.png"))
Image.open(os.path.join(IN, "normal.png")).convert("RGB").save(os.path.join(OUT, "KW_WaterNormal.png"))
Image.merge("RGB", (L("lava_cracks"), L("lava_flow"), L("foam"))).save(os.path.join(OUT, "KW_LavaMasks.png"))
print("packed")
