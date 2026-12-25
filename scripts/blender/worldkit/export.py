"""Export WorldKit models to Unity.
Blender -b --factory-startup --python scripts/blender/worldkit/export.py -- [name prefixes...]      (no prefix = everything)
Set WORLDKIT_OUT to write somewhere else than Assets/GRIDROAM/Resources/WorldKit."""
import fcntl, glob, importlib, json, os, sys, tempfile, traceback
W = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, W)
import bpy
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
import wk
for f in sorted(glob.glob(W + '/*.py')):
    n = os.path.basename(f)[:-3]
    if n not in ('wk', 'export', 'preview', 'world_docs', 'colliders', 'mesh_boxes', 'sea_wrecks'): importlib.import_module(n)
want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
out = os.environ.get('WORLDKIT_OUT') or os.path.abspath(W + '/../../../Assets/GRIDROAM/Resources/WorldKit') + '/'
stats, done = W + '/stats.json', {}
for n in wk.MODELS:
    if want and not any(n.startswith(x) for x in want): continue
    if wk.MODELS[n]['cat'] == 'wreck': continue      # sea_wrecks.py exports these for the dive shader
    try: done[n] = wk.export(n, out); print('EXP', n, done[n])
    except Exception: traceback.print_exc(); print('EXPFAIL', n)
with open(os.path.join(tempfile.gettempdir(), 'worldkit_stats.lock'), 'w') as lock:   # several exports may run side by side
    fcntl.flock(lock, fcntl.LOCK_EX); cur = json.load(open(stats)) if os.path.exists(stats) else {}
    cur.update(done); json.dump(cur, open(stats, 'w'), indent=0, sort_keys=True)
