# What stands where on the planet: (longitude, latitude) seen from the camera, scale, turn. Read by render_world_logo.py.
COAST = 24
CAM_ELEV, CAM_Z, CAM_DIST = 6, 4.6, 72
planet()
road([(-92, 28), (-60, 35), (-30, 33), (-4, 36), (26, 33), (58, 35), (92, 28)], 1.9)
kit('Sultanbeyli_Selman48_House', -14, 76, .86, turn=180)
kit('Land_Lighthouse', 45, 56, .55, turn=180)
kit('Sultanbeyli_WhiteVillaEast', -66, 58, .55, turn=155)
car('Car_Sedan.fbx', 4, 35.5, 1.12, turn=80, lift=.2)
for lo, la, s in ((-50, 48, .44), (24, 55, .40), (66, 47, .42), (-82, 46, .36)): fbx('Resources/OurWorldTrees/TR_FistikCami.fbx', lo, la, s, turn=lo * 7, tint=True)
for lo, la, s in ((-36, 45, .6), (34, 47, .65), (54, 48, .5), (-22, 47, .5), (22, 47, .5)): kit('Tree_Bush', lo, la, s)
