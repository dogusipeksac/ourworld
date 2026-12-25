"""Second pass on the trees: leaf atlas with real leaf-sized leaves and gaps, matching billboards, and two shrubs.

Reuses the tree skeletons and FBX export of generate_realistic_trees.py; keeps every output path, so Unity GUIDs stay.
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_flora_v2.py
"""
import math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Euler, Vector
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_realistic_trees as g

g.BLEND_PATH = os.path.join(g.BLEND_DIR, "realistic_trees_v2.blend")
g.QUAD_UV_CINAR_DRY = g.QUAD_UV_CINAR_GREEN
UV_SHRUB = (0.508, 0.015, 0.742, 0.485)
UV_FLOWER = (0.758, 0.015, 0.992, 0.485)


def lin(rgb):
    return tuple(c / 255.0 for c in rgb)              # byte colour layers already hold sRGB


# ---- materials without light: the texture must hold plain albedo, Unity adds the sun ----
def emission(name, build):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); em = nt.nodes.new("ShaderNodeEmission")
    alpha = build(nt, em)
    if alpha is None:
        nt.links.new(em.outputs[0], out.inputs["Surface"])
    else:
        tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mix = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(alpha, mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])
    m.use_backface_culling = False
    return m


def vertex_colour(nt, em):
    a = nt.nodes.new("ShaderNodeVertexColor"); a.layer_name = "Col"; nt.links.new(a.outputs["Color"], em.inputs["Color"])


def card_material(name, albedo, normal=None, roughness=.7, cutoff=.45, use_vertex_ao=False):
    def build(nt, em):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(albedo, check_existing=False)
        gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"; gt.inputs[1].default_value = .4
        nt.links.new(t.outputs["Alpha"], gt.inputs[0])
        if use_vertex_ao:
            v = nt.nodes.new("ShaderNodeVertexColor"); v.layer_name = "Col"
            s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(v.outputs["Color"], s.inputs[0])
            mul = nt.nodes.new("ShaderNodeVectorMath"); mul.operation = "SCALE"
            nt.links.new(t.outputs["Color"], mul.inputs[0]); pw = nt.nodes.new("ShaderNodeMath"); pw.operation = "POWER"; pw.inputs[1].default_value = .4545
            nt.links.new(s.outputs["Green"], pw.inputs[0]); nt.links.new(pw.outputs[0], mul.inputs["Scale"])
            nt.links.new(mul.outputs[0], em.inputs["Color"])
        else:
            nt.links.new(t.outputs["Color"], em.inputs["Color"])
        return gt.outputs[0]
    return emission(name, build)


def bark_material(name="Bark"):
    def build(nt, em):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(g.BARK_ALBEDO_PATH, check_existing=True)
        nt.links.new(t.outputs["Color"], em.inputs["Color"])
    return emission(name, build)


g.make_alpha_card_material = card_material
g.make_tree_bark_material = bark_material


# ---- the plane tree crown was a cylinder with a flat lid: hold its cards inside a lumpy dome instead ----
_card = g.add_crossed_leaf_card


def card_in_dome(bm, uv, col, p, w, h, *a, **k):
    if k.get("ao_radii") == (4.45, 4.45, 3.65):
        d = Vector((p.x / 4.6, p.y / 4.6, (p.z - 3.3) / 4.3)); n = d.length
        if n > 1e-3:
            az, el = math.atan2(d.y, d.x), math.asin(max(-1, min(1, d.z / n)))
            lim = .86 + .10 * math.sin(3 * az + 1.1) * math.cos(el) + .07 * math.sin(5 * az + 4 * el)
            if n > lim: p = Vector((p.x * lim / n, p.y * lim / n, 3.3 + (p.z - 3.3) * lim / n))
    _card(bm, uv, col, p, w, h, *a, **k)


g.add_crossed_leaf_card = card_in_dome


# ---- atlas ----
PLANE = [(0, 0), (.16, .03), (.42, -.04), (.36, .16), (.78, .30), (.50, .42), (.66, .70), (.30, .62), (.22, .80), (0, 1.08)]
OVAL = [(0, 0), (.16, .10), (.27, .34), (.27, .58), (.15, .84), (0, 1)]
PETAL = [(0, 0), (.22, .25), (.36, .62), (.24, .92), (0, 1)]


class Quad:
    """Collects leaves and draws them far to near, so each one keeps a crisp edge."""
    def __init__(self, seed): self.rng = random.Random(seed); self.items = []

    def leaf(self, shape, x, y, ang, size, rgb, z, width=1.0):
        r = self.rng
        depth = .52 + .60 * z                      # leaves lying deeper in the spray are darker
        v = r.uniform(.84, 1.16) * depth
        warm = r.uniform(-.06, .10)
        c = (rgb[0] * v * (1 + warm), rgb[1] * v, rgb[2] * v * (1 - warm))
        self.items.append((z + r.uniform(0, .02), shape, x, y, ang, size, c, width * r.uniform(.82, 1.05)))

    def build(self, bm, col, cx, cy, sx=1.0):
        for k, (z, shape, x, y, ang, size, c, w) in enumerate(sorted(self.items, key=lambda i: i[0])):
            ca, sa = math.cos(ang), math.sin(ang)
            def P(px, py, dz=0): return bm.verts.new((cx + (x + (px * ca - py * sa) * size) * sx, cy + y + (px * sa + py * ca) * size, .001 * k + dz))
            for side, tone in ((-1, .90), (1, 1.12)):     # the two halves of a leaf catch light differently
                pts = [P(side * px * w, py) for px, py in shape]
                f = bm.faces.new(pts if side > 0 else list(reversed(pts)))
                for lp in f.loops:
                    lp[col] = (min(1, c[0] * tone), min(1, c[1] * tone), min(1, c[2] * tone), 1)
            pts = [P(-.018, 0, .0004), P(.018, 0, .0004), P(.004, .92, .0004), P(-.004, .92, .0004)]   # midrib
            f = bm.faces.new(pts)
            for lp in f.loops: lp[col] = (min(1, c[0] * 1.45), min(1, c[1] * 1.35), min(1, c[2] * 1.3), 1)

    def twig(self, a, b, w0, w1, rgb, z=.02):
        d = Vector(b) - Vector(a); L = d.length
        if L < 1e-4: return
        ang = math.atan2(d.y, d.x) - math.pi / 2
        self.items.append((z, [(0, 0), (w0 / L, 0), (w1 / L, 1), (0, 1)], a[0], a[1], ang, L, rgb, 1.0))


def branching(q, wood, reach, n_side, seed_len):
    """A spray: main twig with side twigs. Returns points along the twigs with their directions."""
    r = q.rng; pts = []
    base = (0, -reach)
    prev = base; ang = math.pi / 2
    for s in range(6):
        nxt = (prev[0] + math.cos(ang) * reach * .30, prev[1] + math.sin(ang) * reach * .30)
        q.twig(prev, nxt, .008 - s * .001, .007 - s * .001, wood); pts.append((nxt, ang, 1 - s / 7))
        for side in (-1, 1):
            if r.random() > n_side: continue
            a2 = ang + side * r.uniform(.6, 1.15); p2 = nxt; L = seed_len * r.uniform(.6, 1.1) * math.sin(math.pi * (s + 1.2) / 7.4)
            for _ in range(4):
                e = (p2[0] + math.cos(a2) * L / 4, p2[1] + math.sin(a2) * L / 4)
                q.twig(p2, e, .004, .003, wood); pts.append((e, a2, .5)); p2 = e; a2 += side * r.uniform(-.25, .08)
        prev = nxt; ang += r.uniform(-.2, .2)
    return pts


def keep(x, y, lim=.445): return math.hypot(x, y) < lim


def generate_atlas():
    g.clear_scene(); scene = bpy.context.scene
    bm = bmesh.new(); col = bm.loops.layers.color.new("Col")
    wood = lin((92, 74, 54))

    q = Quad(11); green = lin((78, 102, 50))
    for (x, y), a, _ in branching(q, wood, .34, .95, .36):
        for k in range(9):
            an = a + q.rng.uniform(-1.7, 1.7); s = q.rng.uniform(.055, .09)
            px, py = x + q.rng.uniform(-.06, .06), y + q.rng.uniform(-.06, .06)
            if keep(px + math.cos(an) * s, py + math.sin(an) * s): q.leaf(PLANE, px, py, an - math.pi / 2, s, green, q.rng.random())
    q.build(bm, col, -.5, .5)

    q = Quad(12); cy = lin((50, 70, 44))
    for i in range(150):
        t = q.rng.random(); side = q.rng.choice((-1, 1))
        x0 = side * abs(q.rng.gauss(0, .12)) * (1.15 - .7 * t); y0 = -.38 + .58 * t
        ang = math.pi / 2 - side * q.rng.uniform(.0, .55)
        z = q.rng.random()
        for k in range(9):                               # a plume of overlapping scales
            s = .040 * (1.1 - k * .06)
            for w in (-1, 1): q.leaf(OVAL, x0, y0, ang - math.pi / 2 + w * .55, s, cy, z, .8)
            x0 += math.cos(ang) * .019; y0 += math.sin(ang) * .019; ang += side * .015
            if not keep(x0, y0, .43): break
    q.build(bm, col, .5, .5)

    q = Quad(13); pine = lin((74, 94, 56))
    for (x, y), a, _ in branching(q, lin((104, 78, 56)), .30, .9, .34):
        if q.rng.random() < .25: continue
        z = q.rng.random()
        for k in range(26):
            an = a + q.rng.gauss(0, .85); L = q.rng.uniform(.09, .15)
            if keep(x + math.cos(an) * L, y + math.sin(an) * L): q.leaf([(0, 0), (.022, .1), (.020, .8), (0, 1)], x, y, an - math.pi / 2, L, pine, min(1, max(0, z + q.rng.uniform(-.2, .2))))
    q.build(bm, col, -.5, -.5)

    for cx, flowers in ((.25, False), (.75, True)):
        q = Quad(14 + flowers); sh = lin((70, 98, 48))
        for (x, y), a, _ in branching(q, wood, .33, .95, .40):
            for k in range(8):
                an = a + q.rng.uniform(-1.3, 1.3); s = q.rng.uniform(.05, .085)
                px, py = x + q.rng.uniform(-.05, .05), y + q.rng.uniform(-.05, .05)
                young = q.rng.random() < .15
                if keep(px + math.cos(an) * s, py + math.sin(an) * s): q.leaf(OVAL, px, py, an - math.pi / 2, s, lin((122, 146, 66)) if young else sh, q.rng.random())
            if flowers and q.rng.random() < .55 and keep(x, y, .38):
                tone = q.rng.choice(((214, 92, 132), (226, 128, 156), (240, 214, 220)))
                for p in range(5): q.leaf(PETAL, x, y, p * 2 * math.pi / 5, .042, lin(tone), .95)
                q.leaf(OVAL, x, y - .008, 0, .018, lin((232, 196, 84)), 1.05)
        q.build(bm, col, cx, -.5, .5)

    me = bpy.data.meshes.new("Atlas"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("Atlas", me); scene.collection.objects.link(o); me.materials.append(emission("Atlas", vertex_colour))
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 2; cam.location = (0, 0, 6); cam.data.clip_end = 20; scene.camera = cam
    g.configure_render_base(scene, 1024, 1024, transparent=True, view_transform="Standard", samples=32)
    scene.render.filepath = g.LEAF_ATLAS_ALBEDO; bpy.ops.render.render(write_still=True)
    g.dilate_rgba_png(g.LEAF_ATLAS_ALBEDO, iterations=24)


g.generate_leaf_atlas_textures = generate_atlas
g.render_trees_preview = lambda *a: None


def shrub(name, uv, lod, leaf, seed):
    rng = random.Random(seed); bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); col = bm.loops.layers.color.new("Col")
    n, lo, hi = (44, .62, .86) if lod == 0 else (15, .95, 1.25)
    c = Vector((0, 0, .42))
    for i in range(n):                                    # even spread over a lumpy half dome
        t = (i + .5) / n; el = math.asin(t) * .92; az = i * 2.39996 + rng.uniform(-.2, .2)
        rr = rng.uniform(.62, 1.0) * (1 + .13 * math.sin(3 * az + seed))
        p = Vector((math.cos(el) * math.cos(az) * .74 * rr, math.cos(el) * math.sin(az) * .74 * rr, .26 + math.sin(el) * .74 * rr))
        s = rng.uniform(lo, hi)
        g.add_crossed_leaf_card(bm, uvl, col, p, s, s, az + rng.uniform(-.6, .6), rng.uniform(-.45, .45), rng.uniform(-.4, .4), uv,
                                .25 + .5 * p.z, rng.random() < .5, ao_center_local=c, ao_radii=(.95, .95, .85))
    for v in bm.verts: v.co.z = max(.0, v.co.z)
    return g.finalize_mesh_object(bm, f"{name}_Canopy_LOD{lod}", leaf, spherical_normal_center=c, up_bias=.3)


def main():
    g.main()
    for name, uv, seed in (("TR_Shrub", UV_SHRUB, 5), ("TR_ShrubFlower", UV_FLOWER, 9)):
        g.clear_scene(); leaf = card_material("Leaves", g.LEAF_ATLAS_ALBEDO, use_vertex_ao=True)
        objs = [shrub(name, uv, l, leaf, seed) for l in (0, 1)]
        g.export_fbx_objects(objs, os.path.join(g.OUT_DIR, name + ".fbx"))
        print(name, [g.count_tris(o) for o in objs])


main()
