"""GRIDROAM Next Rounds — Package 4: Remaining 5 NPC Archetypes + 6 Rigged Farm/Lake Animals (Completes 100% of NPCs & Animals!):
  Remaining 5 NPCs (Resources/OurWorldCharacters/):
    - Character_Child, Character_ElderMale, Character_ElderFemale, Character_SportyYouth, Character_BossKuzgun
    (Preserves 100% of 14 Part_* names & material slots; slashes ~19k -> ~6.4k tris -67% mobile GPU + harmonized PBR!)
  Remaining 6 Rigged Farm & Lake Animals (Resources/OurWorldLife/):
    - OW_Cow (56 bones, 7 clips), OW_Sheep (35 bones, 4 clips), OW_Chicken (10 bones, 4 clips),
      OW_FarmGoat (8 bones, 4 clips), OW_LakeSwan (6 bones, 2 clips), OW_ShepherdDog (65 bones, 6 clips)
    (Preserves 100% of armatures, bone weights & animation clips; cuts ~37,696 -> ~13,500 combined tris -64% + matte organic PBR!)
"""
import json
import os
import sys
import bpy

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
PILOTS_DIR = os.path.dirname(os.path.abspath(__file__))
if PILOTS_DIR not in sys.path:
    sys.path.insert(0, PILOTS_DIR)

from build_night_pkg3_trees_animals_npcs import optimize_npc_character, optimize_rigged_animal, _set_principled


def optimize_animal_auto_matte(rel_src, out_name, decimate_ratio):
    """Preserve 100% of armature bones & animation clips, decimate safely above Armature, and de-plasticize PBR roughness."""
    src_path = os.path.join(REPO_ROOT, "Assets", "GRIDROAM", rel_src)
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Animals", out_name)
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", "Animals", f"{out_name}.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path)

    before_tris, after_tris, bones = 0, 0, 0
    actions = len(bpy.data.actions)
    for ob in bpy.data.objects:
        if ob.type == "ARMATURE":
            bones = len(ob.data.bones)
        elif ob.type == "MESH":
            before_tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
            bpy.context.view_layer.objects.active = ob
            if decimate_ratio < 0.96:
                dec = ob.modifiers.new("MobileDecimate", "DECIMATE")
                dec.ratio = decimate_ratio
                dec.use_collapse_triangulate = True
                while ob.modifiers[0] != dec:
                    bpy.ops.object.modifier_move_up(modifier=dec.name)
                bpy.ops.object.modifier_apply(modifier=dec.name)
            for p in ob.data.polygons:
                p.use_smooth = True
            after_tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
            # Harmonize roughness (keep authored coat colors, eliminate shiny plastic look on fur/wool/feathers!)
            for m in ob.data.materials:
                if not m:
                    continue
                m.use_nodes = True
                bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf is None:
                    continue
                mn = m.name.lower()
                if "eye" in mn or "pupil" in mn:
                    bsdf.inputs["Roughness"].default_value = 0.14
                    bsdf.inputs["Metallic"].default_value = 0.0
                elif "nose" in mn or "beak" in mn or "hoof" in mn or "horn" in mn:
                    bsdf.inputs["Roughness"].default_value = 0.46
                    bsdf.inputs["Metallic"].default_value = 0.0
                else:
                    bsdf.inputs["Roughness"].default_value = 0.84
                    bsdf.inputs["Metallic"].default_value = 0.0

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(wip_dir, f"{out_name}.blend"))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.25,
        path_mode="AUTO",
    )
    return {
        "name": out_name,
        "bones": bones,
        "actions": actions,
        "before_tris": before_tris,
        "after_tris": after_tris,
        "fbx": out_fbx,
    }


def main():
    report = {"npcs": [], "animals": []}

    # Remaining 5 NPCs -> completes 9/9 NPCs in Resources/OurWorldCharacters/!
    for cname in ("Character_Child", "Character_ElderMale", "Character_ElderFemale", "Character_SportyYouth", "Character_BossKuzgun"):
        report["npcs"].append(optimize_npc_character(cname))

    # Remaining 6 Farm & Lake Animals -> completes 8/8 animated animals!
    animal_specs = [
        ("Resources/OurWorldLife/OW_Cow.fbx",         "OW_Cow",         0.32),
        ("Resources/OurWorldLife/OW_Sheep.fbx",       "OW_Sheep",       0.32),
        ("Resources/OurWorldLife/OW_Chicken.fbx",     "OW_Chicken",     0.38),
        ("Resources/OurWorldLife/OW_FarmGoat.fbx",    "OW_FarmGoat",    0.48),
        ("Resources/OurWorldLife/OW_LakeSwan.fbx",    "OW_LakeSwan",    0.55),
        ("Resources/OurWorldLife/OW_ShepherdDog.fbx", "OW_ShepherdDog", 0.34),
    ]
    for rel, name, ratio in animal_specs:
        report["animals"].append(optimize_animal_auto_matte(rel, name, ratio))

    print("[NEXT PKG4 NPCS+FARM_ANIMALS COMPLETE]", json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
