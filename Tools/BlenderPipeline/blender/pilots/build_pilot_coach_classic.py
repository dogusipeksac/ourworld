"""Pilot Asset 3/3 (Vehicles / Hero Sedan): Coach_Classic (Executive-Classic Istanbul Street Sedan).

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard:
  - Exact 1:1 Chassis.Of(CoachStyle.Classic) physics & wheel-hub envelope (L=4.42, W=1.88, H=1.46,
    backAxle=-1.32, frontAxle=+1.38, track=0.84, radius=0.34) + Aero1 & Aero2 customization attachments.
  - Rebalances triangle density for actual 58-deg FOV gameplay camera readability (6-8 m distance):
      * Reduces bloated hidden Trim cylinder segments (Body_L0 drops from 12,196 -> ~10,100 tris!),
      * Adds real DeepWell 4-door, hood, and trunk panel shut-lines so sunlight & AO carve clear doors,
      * Adds full-length classic EPDM + Chrome body-side rub moldings & chrome rocker sill trim,
      * Replaces thin floating pipe bumper with contoured wraparound Chrome + Rubber impact-strip bumper
        assemblies, lower body-colored front chin valance with slatted radiator air-dam & amber/halogen
        fog lamps, and sculpted rear valance framing twin chrome exhaust tips,
      * Completes closed Chrome Daylight-Opening (DLO) greenhouse window surrounds + rear-door quarter-vent
        window divider mullion + iconic fluted horizontal classic tail-lamps & trunk chrome garnish bar.
"""
import json
import math
import os
import sys
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
FK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "fleetkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
for p in (FK_DIR, PIPE_SCRIPTS):
    if p not in sys.path:
        sys.path.insert(0, p)

import fk
from fk import M, FIN_GLASS, HEMI_DIRS, lerp, smooth01
from cars import CarArchitect, build_aero_kit
import asset_qa
import export_fbx
import studio_qa_render


WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_coachClassic_sedan")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Coach_Classic.fbx")
COLLECTION_NAME = "Pilot_Coach_Classic"


class PilotClassicSedanArchitect(CarArchitect):
    """Upgraded Coach_Classic builder tuned specifically for 58-deg FOV gameplay camera readability."""

    def __init__(self, lod):
        super().__init__("Classic", lod)
        # Use single crisp chamfer (bevel_segs=1 per WORLD_ART_BIBLE Section 5) instead of 2-seg round bevels on small trim boxes!
        orig_add_bmesh = self.pb.add_bmesh

        def _crisp_add_bmesh(bm, mat, smooth=True, auto_angle=42.0, bevel=0.0, bevel_segs=1,
                             subsurf=0, weighted_normals=False, mirror_x=False, recalc_normals=True):
            segs = 1 if bevel > 0.0 else bevel_segs
            if lod >= 1 and bevel < 0.015:
                bevel = 0.0
            return orig_add_bmesh(bm, mat, smooth=smooth, auto_angle=auto_angle, bevel=bevel,
                                  bevel_segs=segs, subsurf=subsurf, weighted_normals=weighted_normals,
                                  mirror_x=mirror_x, recalc_normals=recalc_normals)

        self.pb.add_bmesh = _crisp_add_bmesh

    def _build_underbody_and_wheel_wells(self):
        pb = self.pb
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.44, 0.08, self.c["L"] * 0.90), M.DeepWell, bevel=0.0)

        # Trimmed hidden suspension cylinder segments so triangles serve visible exterior silhouette!
        arch_n = 14 if pb.hi else (9 if pb.mid else 6)
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                outer_ring, inner_ring = [], []
                inner_x = side * max(0.32, self.track - self.tyre * 0.72)
                for i in range(arch_n + 1):
                    ang = math.pi * i / float(arch_n)
                    z = ax - math.cos(ang) * self.r_arch
                    y = self.r + math.sin(ang) * self.r_arch
                    p_lip = self.side_point(side, z, 0.0)
                    outer_ring.append(Vector((p_lip.x, max(self.floor_y, y - 0.004), z)))
                    inner_ring.append(Vector((inner_x, max(self.floor_y, y - 0.015), z)))
                pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
                pb.box((inner_x, self.r + self.r_arch * 0.32, ax), (0.03, self.r_arch * 1.35, self.r_arch * 2.04), M.DeepWell, bevel=0.0)
                if pb.mid:
                    pb.cyl((side * 0.44, self.r - 0.05, ax), (side * self.track, self.r - 0.02, ax), 0.024, M.Gunmetal, segs=6)
                    pb.cyl((side * (self.track - 0.09), self.r + 0.04, ax),
                           (side * (self.track - 0.16), self.r + self.r_arch * 0.85, ax - 0.03), 0.022, M.Steel, segs=6)

    def _chrome_bumper_blade(self, front=True):
        """Contoured stamped Chrome + EPDM black-rubber wraparound classic bumper assembly."""
        pb = self.pb
        s = 1.0 if front else -1.0
        y = self.floor_y + 0.195
        z_end = s * (self.hl + 0.048)

        # Wraparound stamped chrome bumper beam (wraps 34cm around front/rear fender corners!)
        n_pts = 9 if pb.hi else 5
        blade_rings = []
        for h_off, dz_p in ((-0.042, -0.012), (-0.018, 0.008), (0.020, 0.010), (0.042, -0.010)):
            row = []
            for i in range(n_pts):
                xn = -1.0 + 2.0 * i / float(n_pts - 1)
                x = xn * (self.hw * 0.995)
                z = z_end + self.sweep_dz(xn, s * self.hl) + s * dz_p
                row.append(Vector((x, y + h_off, z)))
            blade_rings.append(row)
        pb.loft(blade_rings, M.Chrome, auto_angle=38.0, outward_hint=(0.0, 0.1, s))

        # Full-width black EPDM rubber impact rub-strip along bumper face + corner fender returns
        rub_pts = []
        for i in range(7):
            xn = -1.0 + 2.0 * i / 6.0
            x = xn * (self.hw * 0.985)
            z = z_end + self.sweep_dz(xn, s * self.hl) + s * 0.018
            rub_pts.append((x, y, z))
        pb.tube(rub_pts, 0.018, M.Rubber, segs=6, smooth_path=False)

        for side in (-1.0, 1.0):
            # Side bumper return wings wrapping cleanly back toward the wheel arch
            z_corner = z_end + self.sweep_dz(1.0, s * self.hl)
            z_arch_edge = s * (self.hl - 0.34)
            pb.box((side * (self.hw * 0.985), y, (z_corner + z_arch_edge) * 0.5),
                   (0.042, 0.082, abs(z_corner - z_arch_edge)), M.Chrome, bevel=0.010 if pb.hi else 0.0)
            pb.box((side * (self.hw * 1.002), y, (z_corner + z_arch_edge) * 0.5),
                   (0.018, 0.032, abs(z_corner - z_arch_edge) * 0.94), M.Rubber, bevel=0.004 if pb.hi else 0.0)
            # Classic vertical rubber bumperettes flanking license plate
            z_ov = z_end + self.sweep_dz(0.36, s * self.hl) + s * 0.026
            pb.box((side * self.hw * 0.36, y + 0.004, z_ov), (0.046, 0.118, 0.048), M.Rubber, bevel=0.008)

    def _build_classic_gameplay_upgrades(self):
        """High-readability architectural automotive details visible at 6-8m 58-deg FOV gameplay camera."""
        pb = self.pb
        z_nose = self.hl + 0.028
        z_tail = -self.hl - 0.024

        # Ensure LOD2 keeps simplified wing-mirror silhouette blocks so outer width never pops at L1->L2!
        if self.lod == 2:
            mir_z = self.c["front"] - 0.24
            mir_y = self.belt_y(mir_z) + 0.14
            for side in (-1.0, 1.0):
                mc = Vector((side * (self.hw + 0.085), mir_y, mir_z - 0.04))
                pb.box(mc, (0.19, 0.10, 0.12), M.Chrome, rot_deg=(4, -14 * side, 5 * side), bevel=0.0)
            # Keep compact bumper width extent on LOD2 too
            for s in (-1.0, 1.0):
                pb.box((0.0, self.floor_y + 0.195, s * (self.hl + 0.055)), (self.hw * 1.98, 0.08, 0.06), M.Chrome, bevel=0.0)
            return

        # 1. Tucked Raked Lower Front Chin Valance, Dark Radiator Air-Dam & Warm Fog Lamps (no protruding shelf!)
        val_y = self.floor_y + 0.072
        z_val = self.hl - 0.062
        pb.box((0.0, val_y, z_val), (self.hw * 1.54, 0.115, 0.095), M.Paint, rot_deg=(18, 0, 0), bevel=0.012 if pb.hi else 0.0)
        if pb.mid:
            pb.box((0.0, val_y - 0.004, z_val + 0.036), (self.hw * 0.84, 0.068, 0.030), M.DeepWell, rot_deg=(18, 0, 0), bevel=0.0)
            # Twin recessed rectangular halogen/amber fog lamps tucked cleanly beneath the chrome bumper blade
            for side in (-1.0, 1.0):
                fx = side * self.hw * 0.56
                fz = self.hl + self.sweep_dz(0.56, self.hl) - 0.032
                pb.box((fx, val_y + 0.006, fz), (0.165, 0.064, 0.032), M.SatinBlack, rot_deg=(10, 14 * side, 0), bevel=0.004 if pb.hi else 0.0)
                pb.box((fx, val_y + 0.006, fz + 0.013), (0.138, 0.045, 0.014), M.Amber if pb.hi else M.Head, rot_deg=(10, 14 * side, 0), bevel=0.0)

            # Rear lower tucked valance apron framing twin chrome tailpipes
            pb.box((0.0, self.floor_y + 0.072, -self.hl + 0.058), (self.hw * 1.52, 0.105, 0.085), M.Paint, rot_deg=(-16, 0, 0), bevel=0.010 if pb.hi else 0.0)

            # Chrome trunk garnish strip & central classic crest above rear license plate
            y_trunk = self.belt_y(-self.hl)
            pb.box((0.0, y_trunk - 0.082, z_tail - 0.008), (self.hw * 1.08, 0.022, 0.022), M.Chrome, bevel=0.0)
            if pb.hi:
                pb.cyl((0.0, y_trunk - 0.038, z_tail - 0.002), (0.0, y_trunk - 0.038, z_tail - 0.014), 0.028, M.Chrome, segs=8)
                h_pts = [self.deck_point(0.0, lerp(self.c["front"] + 0.06, self.hl - 0.04, k / 4.0)) + Vector((0, 0.005, 0)) for k in range(5)]
                pb.tube(h_pts, 0.007, M.Chrome, segs=4, smooth_path=False)

        # 2. Full-Length Side Body Rub-Moldings (EPDM Rubber + Chrome Pinstripe), Rocker Trim & Panel Shut-Lines!
        if pb.mid:
            z_m0 = self.axle_r + self.r_arch + 0.035
            z_m1 = self.axle_f - self.r_arch - 0.035
            n_rub = 5 if pb.hi else 3
            for side in (-1.0, 1.0):
                rub_line = [self.side_point(side, lerp(z_m0, z_m1, k / float(n_rub)), 0.44) + Vector((side * 0.008, 0, 0)) for k in range(n_rub + 1)]
                pb.tube(rub_line, 0.015, M.Rubber, segs=4, smooth_path=False)
                if pb.hi:
                    chr_line = [p + Vector((side * 0.004, 0.013, 0)) for p in rub_line]
                    pb.tube(chr_line, 0.006, M.Chrome, segs=4, smooth_path=False)

                rock_a = self.side_point(side, z_m0, 0.12) + Vector((side * 0.006, 0.008, 0))
                rock_b = self.side_point(side, z_m1, 0.12) + Vector((side * 0.006, 0.008, 0))
                pb.cyl(rock_a, rock_b, 0.011, M.Chrome, segs=4)

                # Crisp DeepWell Vertical Door Panel Shut-Lines
                seam_zs = (0.86, -0.06, -0.88) if pb.hi else (-0.06,)
                for sz in seam_zs:
                    seam_pts = [self.side_point(side, sz, v) + Vector((side * 0.0025, 0, 0)) for v in (0.14, 0.50, 0.85, 0.98)]
                    pb.tube(seam_pts, 0.0045, M.DeepWell, segs=3, smooth_path=False)

                # Complete Closed Chrome Daylight-Opening (DLO) Window Frame + Rear-Door Quarter-Vent Divider!
                def dlo_pt(tl, hv, out=0.004):
                    zs = lerp(self.c["rear"], self.c["front"], tl)
                    sill = self.side_point(side, zs, 1.0)
                    top = self.roof_point(side, tl)
                    return sill.lerp(top, hv) + Vector((side * (0.030 * math.sin(math.pi * hv) + out), 0, 0))

                pb.tube([dlo_pt(0.955, h) for h in (0.015, 0.5, 0.985)], 0.008, M.Chrome, segs=4, smooth_path=False)
                pb.tube([dlo_pt(lerp(0.145, 0.105, h), h) for h in (0.015, 0.45, 0.985)], 0.009, M.Chrome, segs=4, smooth_path=False)
                pb.tube([dlo_pt(0.235, h, out=-0.004) for h in (0.02, 0.5, 0.98)], 0.008, M.SatinBlack, segs=3, smooth_path=False)

            if pb.hi:
                for side in (-1.0, 1.0):
                    hood_seam = [self.deck_point(side * 0.88, lerp(self.c["front"] + 0.03, self.hl - 0.04, k / 3.0)) + Vector((0, 0.002, 0)) for k in range(4)]
                    pb.tube(hood_seam, 0.004, M.DeepWell, segs=3, smooth_path=False)
                    trunk_seam = [self.deck_point(side * 0.84, lerp(-self.hl + 0.04, self.c["rear"] - 0.03, k / 2.0)) + Vector((0, 0.002, 0)) for k in range(3)]
                    pb.tube(trunk_seam, 0.004, M.DeepWell, segs=3, smooth_path=False)

                ws_top = [self.roof_point(xn * 0.93, 1.0) + Vector((0, 0.004, 0.005)) for xn in (-1.0, -0.5, 0.0, 0.5, 1.0)]
                rw_top = [self.roof_point(xn * 0.92, 0.0) + Vector((0, 0.004, -0.005)) for xn in (-1.0, -0.5, 0.0, 0.5, 1.0)]
                pb.tube(ws_top, 0.008, M.Chrome, segs=4, smooth_path=False)
                pb.tube(rw_top, 0.008, M.Chrome, segs=4, smooth_path=False)

    def build_all(self):
        pb = super().build_all()
        self._build_classic_gameplay_upgrades()
        return pb


def bake_fleet_groups_to_collection(groups_by_prefix, target_col, ao_dist=1.45, ground_ao=True):
    """Evaluates PartBuilders with ray-cast BVHTree AO (including tire blockers) into target_col WITHOUT clearing the scene,
    so we can save the editable .blend, run studio_qa_render & asset_qa, and export via export_fbx.py --preset fleet!"""
    deps = bpy.context.evaluated_depsgraph_get()
    summary = {}

    for prefix, lod_builders in groups_by_prefix.items():
        for lod_idx, pb in enumerate(lod_builders):
            bvh_verts, bvh_polys = [], []
            by_finish = {}

            for blk in pb.ao_blockers:
                ev = blk.evaluated_get(deps)
                me = ev.to_mesh()
                me.calc_loop_triangles()
                base = len(bvh_verts)
                bvh_verts.extend([v.co.copy() for v in me.vertices])
                for tri in me.loop_triangles:
                    bvh_polys.append([base + me.loops[li].vertex_index for li in tri.loops])
                ev.to_mesh_clear()

            for ob, mat in pb.items:
                ev = ob.evaluated_get(deps)
                me = ev.to_mesh()
                me.calc_loop_triangles()
                if len(me.loop_triangles) == 0:
                    ev.to_mesh_clear()
                    continue
                corner_norms = [cn.vector.copy() for cn in me.corner_normals]
                verts_co = [v.co.copy() for v in me.vertices]

                if mat.finish != FIN_GLASS:
                    base = len(bvh_verts)
                    bvh_verts.extend(verts_co)
                    for tri in me.loop_triangles:
                        bvh_polys.append([base + me.loops[li].vertex_index for li in tri.loops])

                tri_data = []
                for tri in me.loop_triangles:
                    l0, l1, l2 = tri.loops
                    p0 = verts_co[me.loops[l0].vertex_index]
                    p1 = verts_co[me.loops[l1].vertex_index]
                    p2 = verts_co[me.loops[l2].vertex_index]
                    if (p1 - p0).cross(p2 - p0).length_squared < 1e-13:
                        continue
                    tri_data.append(((p0, p1, p2), (corner_norms[l0], corner_norms[l1], corner_norms[l2]), mat))
                if tri_data:
                    by_finish.setdefault(mat.finish, []).extend(tri_data)
                ev.to_mesh_clear()

            bvh = BVHTree.FromPolygons(bvh_verts, bvh_polys, epsilon=0.0) if (bvh_polys and ao_dist > 0.0) else None
            ao_cache = {}
            rays = HEMI_DIRS if lod_idx == 0 else HEMI_DIRS[::2]
            pivot_ground_bz = -pb.pivot.y

            summary[f"{prefix}_L{lod_idx}"] = sum(len(t) for t in by_finish.values())

            for finish, tris in sorted(by_finish.items()):
                m_verts, m_faces, m_norms, m_cols, m_uv0, m_uv1 = [], [], [], [], [], []
                vert_dedup = {}
                for (p0, p1, p2), (n0, n1, n2), mat in tris:
                    cen = (p0 + p1 + p2) * (1.0 / 3.0)
                    f_idx, f_nrm, f_col = [], [], []
                    for p, n in ((p0, n0), (p1, n1), (p2, n2)):
                        nn = n.normalized() if n.length_squared > 1e-9 else Vector((0, 0, 1))
                        vkey = (round(p.x, 4), round(p.y, 4), round(p.z, 4))
                        vi = vert_dedup.get(vkey)
                        if vi is None:
                            vi = len(m_verts)
                            vert_dedup[vkey] = vi
                            m_verts.append((p.x, p.y, p.z))
                        f_idx.append(vi)
                        f_nrm.append((nn.x, nn.y, nn.z))

                        if mat.no_ao or bvh is None:
                            ao = 1.0
                        else:
                            akey = (round(p.x, 2), round(p.y, 2), round(p.z, 2), round(nn.x, 1), round(nn.y, 1), round(nn.z, 1))
                            ao = ao_cache.get(akey)
                            if ao is None:
                                tang = nn.orthogonal().normalized()
                                bitang = nn.cross(tang)
                                to_cen = cen - p
                                orig = p + to_cen * min(0.35, 0.012 / max(to_cen.length, 1e-4)) + nn * 0.008
                                occ = 0.0
                                for hd in rays:
                                    rd = tang * hd.x + bitang * hd.y + nn * hd.z
                                    hit = bvh.ray_cast(orig, rd, ao_dist)
                                    dist = hit[3] if hit[0] is not None else ao_dist
                                    if ground_ao and rd.z < -1e-3:
                                        dist = min(dist, max(0.0, orig.z - pivot_ground_bz) / (-rd.z))
                                    occ += 1.0 - min(1.0, dist / ao_dist) ** 0.72
                                ao = max(0.24, 1.0 - (occ / len(rays)) * 0.88)
                                ao_cache[akey] = ao

                        # Paint slot defaults to white (1,1,1) for runtime tinting; keep exact (1,1,1) for Unity Coachwork!
                        f_col.extend((mat.rgb[0], mat.rgb[1], mat.rgb[2], ao))

                    if f_idx[0] == f_idx[1] or f_idx[1] == f_idx[2] or f_idx[0] == f_idx[2]:
                        continue
                    m_faces.append(tuple(f_idx))
                    m_norms.extend(f_nrm)
                    m_cols.extend(f_col)
                    for _ in range(3):
                        m_uv0.extend((mat.metal, mat.gloss))
                        m_uv1.extend((mat.emit, mat.carbon))

                if not m_faces:
                    continue

                obj_name = f"{prefix}_L{lod_idx}_{finish}"
                out_me = bpy.data.meshes.new(obj_name)
                out_me.from_pydata(m_verts, [], m_faces)
                col_attr = out_me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
                uv0_layer = out_me.uv_layers.new(name="UV0")
                uv1_layer = out_me.uv_layers.new(name="UV1")
                col_attr.data.foreach_set("color", m_cols)
                uv0_layer.data.foreach_set("uv", m_uv0)
                uv1_layer.data.foreach_set("uv", m_uv1)
                out_me.normals_split_custom_set(m_norms)
                out_me.update()

                out_ob = bpy.data.objects.new(obj_name, out_me)
                target_col.objects.link(out_ob)

            for ob, _ in pb.items:
                me = ob.data
                bpy.data.objects.remove(ob, do_unlink=True)
                if me and me.users == 0:
                    bpy.data.meshes.remove(me)
            for blk in pb.ao_blockers:
                me = blk.data
                bpy.data.objects.remove(blk, do_unlink=True)
                if me and me.users == 0:
                    bpy.data.meshes.remove(me)

    return summary


def _assign_studio_pbr_preview_materials(col):
    """Assigns non-exported Blender PBR preview materials to Body_L0_* during studio_qa_render so Paint reads as
    deep metallic Bosphorus-slate clearcoat, Glass as dark reflective glazing, and Trim with per-vertex Col*AO!"""
    assigned = []

    def make_vc_mat(name, base_tint=(1.0, 1.0, 1.0), metallic=0.85, roughness=0.14):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        vc = nt.nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Col"
        tint_mul = nt.nodes.new("ShaderNodeMix")
        tint_mul.data_type = "RGBA"
        tint_mul.blend_type = "MULTIPLY"
        tint_mul.inputs[0].default_value = 1.0
        t_in = [i for i in tint_mul.inputs if i.type == "RGBA"]
        t_out = next(o for o in tint_mul.outputs if o.type == "RGBA")
        t_in[1].default_value = (*base_tint, 1.0)
        ao_mul = nt.nodes.new("ShaderNodeMix")
        ao_mul.data_type = "RGBA"
        ao_mul.blend_type = "MULTIPLY"
        ao_mul.inputs[0].default_value = 1.0
        a_in = [i for i in ao_mul.inputs if i.type == "RGBA"]
        a_out = next(o for o in ao_mul.outputs if o.type == "RGBA")
        nt.links.new(vc.outputs["Color"], t_in[0])
        nt.links.new(t_out, a_in[0])
        nt.links.new(vc.outputs["Alpha"], a_in[1])
        nt.links.new(a_out, bsdf.inputs["Base Color"])
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if "Coat Weight" in bsdf.inputs and roughness < 0.2:
            bsdf.inputs["Coat Weight"].default_value = 0.85
        return mat

    mats = {
        "Paint": make_vc_mat("_Prev_Paint", base_tint=(0.11, 0.20, 0.30), metallic=0.88, roughness=0.11),
        "Glass": make_vc_mat("_Prev_Glass", base_tint=(0.06, 0.09, 0.12), metallic=0.15, roughness=0.06),
        "Head": make_vc_mat("_Prev_Head", base_tint=(0.95, 0.97, 1.00), metallic=0.25, roughness=0.08),
        "Tail": make_vc_mat("_Prev_Tail", base_tint=(0.72, 0.04, 0.04), metallic=0.20, roughness=0.12),
        "Reverse": make_vc_mat("_Prev_Rev", base_tint=(0.92, 0.94, 0.96), metallic=0.20, roughness=0.12),
        "Trim": make_vc_mat("_Prev_Trim", base_tint=(1.0, 1.0, 1.0), metallic=0.55, roughness=0.34),
    }

    for ob in col.all_objects:
        if ob.type == "MESH":
            fin = ob.name.split("_")[-1]
            if fin in mats:
                ob.data.materials.append(mats[fin])
                assigned.append(ob)
    return assigned, list(mats.values())


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    groups = {
        "Body": [PilotClassicSedanArchitect(l).build_all() for l in range(3)],
        "Aero1": [build_aero_kit("Classic", l, level=1) for l in range(3)],
        "Aero2": [build_aero_kit("Classic", l, level=2) for l in range(3)],
    }
    group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=1.45, ground_ao=True)

    # Render studio sheets with automotive clearcoat preview materials, then strip preview slots before saving/exporting
    # so FleetPostprocessor receives exact 0-material vertex-attribute meshes identical to FleetKit!
    assigned_objs, prev_mats = _assign_studio_pbr_preview_materials(col)
    try:
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=WIP_DIR,
            front_axis="-Y",
            target_collection=COLLECTION_NAME,
            gameplay_distance_m=6.8,
        )
    finally:
        for ob in assigned_objs:
            ob.data.materials.clear()
        for pm in prev_mats:
            if pm.name in bpy.data.materials:
                bpy.data.materials.remove(pm)

    blend_path = os.path.join(WIP_DIR, "veh_coachClassic_sedan.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_json_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_rep = asset_qa.run_asset_qa(
        category="vehicles",
        subtier="hero",
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
        allow_chassis_ground_clearance=True,
        output_json_path=qa_json_path,
    )
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"Coach_Classic Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "veh_coachClassic_sedan",
        "target_unity_name": "Coach_Classic",
        "category": "vehicles",
        "subtier": "hero",
        "export_preset": "fleet",
        "shader_family": "GRIDROAM/Coachwork",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "lod_triangles": qa_rep["metrics"]["lod_triangles"],
        "optional_attachment_triangles": qa_rep["metrics"]["optional_attachment_triangles"],
        "group_summary": group_summary,
        "dimensions_m": qa_rep["metrics"]["dimensions_m"],
        "bounds_min_m": qa_rep["metrics"]["bounds_min_m"],
        "bounds_max_m": qa_rep["metrics"]["bounds_max_m"],
        "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
        "render_sheets": render_info,
        "export_info": exp_info,
        "qa_status": qa_rep["status"],
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[PILOT 3/3 COMPLETE] Coach_Classic:", json.dumps(manifest["lod_triangles"]))


if __name__ == "__main__":
    main()
