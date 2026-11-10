"""
Kart Wars - Complete Export Pipeline to Unity
Exports:
1. 10 Assembled Karts (Origin-centered FBX) -> Assets/Art/Karts_Colombia/Karts_Assembled/ & Assets/Resources/Vehicles/Colombia/
2. 50 Modular Parts (Bodies, Wheels, FrontProps, RearTurbos, Toppers) -> Assets/Art/Karts_Colombia/Modular_Parts/
3. 10-Kart Modular Kit (FBX + GLB) -> Assets/Art/Karts_Colombia/
4. Character GameReady (FBX + GLB) -> Assets/Art/Characters/
5. Manifest JSON -> Assets/Art/Karts_Colombia/ & Assets/Resources/Vehicles/Colombia/
"""

import bpy
import os
import shutil
import json
import sys

def run_export():
    blender_dir = "/Users/luiispineda/Kart Wars/Blender"
    if blender_dir not in sys.path:
        sys.path.insert(0, blender_dir)
    import kart_cel_materials as kcmat

    unity_art_dir = "/Users/luiispineda/Kart Wars/Assets/Art/Karts_Colombia"
    unity_res_dir = "/Users/luiispineda/Kart Wars/Assets/Resources/Vehicles/Colombia"
    unity_char_dir = "/Users/luiispineda/Kart Wars/Assets/Art/Characters"
    blender_exp_dir = "/Users/luiispineda/Kart Wars/Blender/Exports/Karts_Modular_Colombia"

    # Make sure all directories exist
    os.makedirs(f"{unity_art_dir}/Karts_Assembled", exist_ok=True)
    os.makedirs(f"{unity_art_dir}/Modular_Parts/Bodies", exist_ok=True)
    os.makedirs(f"{unity_art_dir}/Modular_Parts/Wheels", exist_ok=True)
    os.makedirs(f"{unity_art_dir}/Modular_Parts/FrontProps", exist_ok=True)
    os.makedirs(f"{unity_art_dir}/Modular_Parts/RearTurbos", exist_ok=True)
    os.makedirs(f"{unity_art_dir}/Modular_Parts/Toppers", exist_ok=True)
    os.makedirs(unity_res_dir, exist_ok=True)
    os.makedirs(unity_char_dir, exist_ok=True)
    os.makedirs(f"{blender_exp_dir}/Karts_Assembled", exist_ok=True)
    os.makedirs(f"{blender_exp_dir}/Modular_Parts/Bodies", exist_ok=True)
    os.makedirs(f"{blender_exp_dir}/Modular_Parts/Wheels", exist_ok=True)
    os.makedirs(f"{blender_exp_dir}/Modular_Parts/FrontProps", exist_ok=True)
    os.makedirs(f"{blender_exp_dir}/Modular_Parts/RearTurbos", exist_ok=True)
    os.makedirs(f"{blender_exp_dir}/Modular_Parts/Toppers", exist_ok=True)

    print(">>> 1. Switching Cel materials to PBR export mode...")
    mat_lib = {m.name: m for m in bpy.data.materials if m.name.startswith("M_Cel_")}
    kcmat.set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)

    def select_tree(obj):
        obj.select_set(True)
        for child in obj.children:
            select_tree(child)

    def export_fbx(filepath, object_types={'EMPTY', 'MESH'}):
        bpy.ops.export_scene.fbx(
            filepath=filepath,
            use_selection=True,
            object_types=object_types,
            use_mesh_modifiers=True,
            mesh_smooth_type='FACE',
            apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_ALL',
            bake_space_transform=True,
            axis_forward='-Z',
            axis_up='Y',
            add_leaf_bones=False,
            path_mode='STRIP',
            embed_textures=False,
            use_custom_props=True
        )

    # 1. Export 10 Assembled Karts (Origin-centered)
    print(">>> 2. Exporting 10 Assembled Karts...")
    showroom_col = bpy.data.collections.get("01_Karts_10_Colombia_Showroom")
    root_karts = [o for o in showroom_col.objects if o.parent is None] if showroom_col else []
    root_karts.sort(key=lambda o: o.name)

    exported_karts = []
    for kart in root_karts:
        orig_loc = kart.location.copy()
        orig_rot = kart.rotation_euler.copy()

        # Temporarily place at origin for game-ready prefab
        kart.location = (0, 0, 0)
        kart.rotation_euler = (0, 0, 0)
        bpy.context.view_layer.update()

        bpy.ops.object.select_all(action='DESELECT')
        select_tree(kart)
        bpy.context.view_layer.objects.active = kart

        out_art = f"{unity_art_dir}/Karts_Assembled/{kart.name}.fbx"
        out_res = f"{unity_res_dir}/{kart.name}.fbx"
        out_bexp = f"{blender_exp_dir}/Karts_Assembled/{kart.name}.fbx"

        export_fbx(out_art, object_types={'EMPTY', 'MESH'})
        shutil.copyfile(out_art, out_res)
        shutil.copyfile(out_art, out_bexp)

        # Restore showroom position
        kart.location = orig_loc
        kart.rotation_euler = orig_rot
        bpy.context.view_layer.update()

        exported_karts.append(kart.name)
        print(f"  Exported assembled: {kart.name} -> {out_art}")

    # 2. Export 50 Modular Parts
    print(">>> 3. Exporting 50 Modular Parts...")
    with open(f"{blender_exp_dir}/kart_customization_manifest.json") as f:
        manifest_data = json.load(f)

    categories = [
        ("body_mesh", "Bodies"),
        ("wheel_mesh", "Wheels"),
        ("front_prop_mesh", "FrontProps"),
        ("rear_turbo_mesh", "RearTurbos"),
        ("topper_prop_mesh", "Toppers")
    ]

    seen_meshes = set()
    exported_parts_count = 0
    for entry in manifest_data["karts_and_interchangeable_parts"]:
        for prop_key, folder in categories:
            mesh_name = entry[prop_key]
            if mesh_name in seen_meshes:
                continue
            seen_meshes.add(mesh_name)

            mesh = bpy.data.meshes.get(mesh_name)
            if not mesh:
                print(f"  WARNING: Mesh {mesh_name} not found!")
                continue

            temp_obj = bpy.data.objects.new(mesh_name, mesh)
            bpy.context.scene.collection.objects.link(temp_obj)
            temp_obj.location = (0, 0, 0)
            temp_obj.rotation_euler = (0, 0, 0)
            bpy.context.view_layer.update()

            bpy.ops.object.select_all(action='DESELECT')
            temp_obj.select_set(True)
            bpy.context.view_layer.objects.active = temp_obj

            out_part_art = f"{unity_art_dir}/Modular_Parts/{folder}/{mesh_name}.fbx"
            out_part_bexp = f"{blender_exp_dir}/Modular_Parts/{folder}/{mesh_name}.fbx"
            export_fbx(out_part_art, object_types={'MESH'})
            shutil.copyfile(out_part_art, out_part_bexp)

            bpy.data.objects.remove(temp_obj, do_unlink=True)
            exported_parts_count += 1

    print(f"  Exported {exported_parts_count} modular parts across 5 subfolders.")

    # 3. Export Combined Modular Kit (FBX + GLB)
    print(">>> 4. Exporting Combined Modular Kit...")
    bpy.ops.object.select_all(action='DESELECT')
    if showroom_col:
        for obj in showroom_col.objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = showroom_col.objects[0]

        kit_fbx_art = f"{unity_art_dir}/Karts_Colombia_10_Modular_Kit.fbx"
        kit_fbx_bexp = f"{blender_exp_dir}/Karts_Colombia_10_Modular_Kit.fbx"
        export_fbx(kit_fbx_art, object_types={'EMPTY', 'MESH'})
        shutil.copyfile(kit_fbx_art, kit_fbx_bexp)

        kit_glb_art = f"{unity_art_dir}/Karts_Colombia_10_Modular_Kit.glb"
        kit_glb_bexp = f"{blender_exp_dir}/Karts_Colombia_10_Modular_Kit.glb"
        bpy.ops.export_scene.gltf(
            filepath=kit_glb_art,
            use_selection=True,
            export_format='GLB',
            export_apply=False,
            export_image_format='AUTO',
            export_materials='EXPORT',
            export_extras=True,
            export_yup=True
        )
        shutil.copyfile(kit_glb_art, kit_glb_bexp)
        print("  Exported combined FBX and GLB kits.")

    # 4. Copy Character GameReady files
    print(">>> 5. Copying Character GameReady files to Unity...")
    char_src_fbx = f"{blender_dir}/Exports/Personaje_Principal_GameReady.fbx"
    char_src_glb = f"{blender_dir}/Exports/Personaje_Principal_GameReady.glb"
    if os.path.exists(char_src_fbx):
        shutil.copyfile(char_src_fbx, f"{unity_char_dir}/Personaje_Principal_GameReady.fbx")
        print("  Copied Personaje_Principal_GameReady.fbx")
    if os.path.exists(char_src_glb):
        shutil.copyfile(char_src_glb, f"{unity_char_dir}/Personaje_Principal_GameReady.glb")
        print("  Copied Personaje_Principal_GameReady.glb")

    # 5. Copy manifest JSON
    print(">>> 6. Copying kart customization manifest...")
    manifest_src = f"{blender_exp_dir}/kart_customization_manifest.json"
    shutil.copyfile(manifest_src, f"{unity_art_dir}/kart_customization_manifest.json")
    shutil.copyfile(manifest_src, f"{unity_res_dir}/kart_customization_manifest.json")
    print("  Copied kart_customization_manifest.json to Art and Resources.")

    # 6. Restore Cel Materials for Blender EEVEE
    print(">>> 7. Restoring Cel materials in Blender...")
    kcmat.set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)
    bpy.ops.wm.save_mainfile()
    print(">>> EXPORT AND IMPORT COMPLETE! Blender file saved.")

if __name__ == "__main__":
    run_export()
