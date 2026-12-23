"""Collision boxes for the imported models that are not WorldKit (furniture, landmarks ...) -> Resources/WorldKit/Mesh_Colliders.json.
1. Unity bot: solid mode with -dump writes Logs/SolidDump_<part>.bin
2. Blender -b --factory-startup --python scripts/blender/worldkit/mesh_boxes.py -- <dump files>
Same method as colliders.py. Boxes are stored in mesh space, key = mesh name#vertex count."""
import json, os, struct, sys
W = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, W)
import bpy, numpy as np
import colliders


# terrain with its own ground, plants, things a car drives through
SKIP = ('Island_', 'Fish_', 'Details#', 'StreamPlants', 'StreamBanks', 'BrushRoller', 'TopBrush', 'Strobe', 'Galata_Tram')


def read(path):
    d = open(path, 'rb').read(); at = 0
    def take(f): nonlocal at; v = struct.unpack_from('<' + f, d, at); at += struct.calcsize('<' + f); return v
    while at < len(d):
        n = sh = 0
        while True:                                                    # .NET 7 bit encoded length
            b, = take('B'); n |= (b & 127) << sh; sh += 7
            if b < 128: break
        name = d[at:at + n].decode(); at += n; axis, sign = take('ii'); scale = np.array(take('3f')); c, = take('i')
        v = np.frombuffer(d, '<f4', c * 3, at).reshape(-1, 3); at += c * 12; c, = take('i'); t = np.frombuffer(d, '<i4', c, at).reshape(-1, 3); at += c * 4
        yield name, axis, sign, scale, v, t


if __name__ == '__main__':
    out = os.path.abspath(W + '/../../../Assets/GRIDROAM/Resources/WorldKit/Mesh_Colliders.json'); table = {m['n']: (m['b'], m.get('s', 0)) for m in json.load(open(out))['m']} if os.path.exists(out) else {}
    for path in sys.argv[sys.argv.index('--') + 1:]:
        for name, axis, sign, scale, v, t in read(path):
            if name.startswith(SKIP): continue
            a, b = (axis + 1) % 3, (axis + 2) % 3; q = np.stack([v[:, a] * scale[a], v[:, b] * scale[b] * sign, v[:, axis] * scale[axis] * sign], 1); base = q[:, 2].min(); q = q - [0, 0, base]
            tri = t   # the cyclic axis swap keeps cross(b-a, c-a) pointing out of the visible side
            me = bpy.data.meshes.new('m'); me.from_pydata(q.tolist(), [], tri.tolist()); me.update(); o = bpy.data.objects.new('m', me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.update()
            bx, k = colliders.both(o); row = []
            for x, y, z, sx, sy, sz in bx:
                c = [0] * 3; s = [0] * 3; c[a] = x / scale[a]; c[b] = y * sign / scale[b]; c[axis] = (z + base) * sign / scale[axis]; s[a] = sx / scale[a]; s[b] = sy / scale[b]; s[axis] = sz / scale[axis]; row += c + s
            if bx: table[name] = ([float(f'{z:.5g}') for z in row], k)
            print('MB', name, len(bx), [round(float(z), 2) for z in o.dimensions]); bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    json.dump({'m': [{'n': n, 'b': table[n][0], 's': table[n][1]} for n in sorted(table)]}, open(out, 'w'), separators=(',', ':'), ensure_ascii=False)
