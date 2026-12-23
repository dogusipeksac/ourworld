"""Makes the picture cards and imports the icons.
python thumbs.py photos <folder:folder…> <Assets/GRIDROAM/Resources/UI/Places>   crop, brighten and shrink game pictures
python thumbs.py icons <rendered icons> <Assets/GRIDROAM/Resources/UI/Items>     copy the icons rendered by render.py
Both write the Unity .meta files (sprite, no mipmaps, ASTC on phones)."""
import hashlib, os, sys
import numpy as np
from PIL import Image

W, H = 512, 288
FULL = (0, 0, 1, 1)
# card key: (picture, crop as fractions of the picture)
PHOTOS = {
    'home': ('district_0', FULL), 'clock': ('district_1', (.12, .05, .82, .75)), 'mosque': ('district_12', (.3, 0, 1, .7)),
    'market': ('street', (0, .2, .8, 1)), 'sports': ('sim_7', FULL), 'pool': ('pool', FULL), 'farm': ('farm_barn', (0, .1, .9, 1)),
    'lake': ('lake', FULL), 'havadis': ('district_8', FULL), 'kadife': ('district_9', FULL), 'mall': ('mall_front', FULL),
    'gallery': ('district_11', (.12, .08, .92, .88)), 'square': ('galata', (.2, 0, 1, .8)), 'metro': ('district_13', (.0, .1, .9, 1)),
    'park': ('district_14', (.1, .1, .95, .95)), 'bazaar': ('district_15', FULL), 'playground': ('district_16', (.1, .1, .95, .95)),
    'castle': ('district_17', (.1, 0, 1, .9)), 'tennis': ('tennis', FULL), 'football': ('football', FULL), 'basketball': ('basket', FULL),
    'volleyball': ('sport_3', FULL), 'swim': ('sport_4', FULL), 'arena': ('sport_5', (.05, .1, .95, 1)), 'range': ('live_shooting_range', FULL),
    'service': ('own_bay', (0, .1, .9, 1)), 'workshop': ('workshop', (.3, .1, 1, .8)), 'carwash': ('car_wash', (.05, .1, .95, 1)),
    'fishing': ('lake', (.3, .2, 1, .9)), 'dive': ('DiveL_Turtle', FULL), 'wreck': ('DiveL_wreck', (.15, .15, .95, .95)), 'reef': ('DiveL_Jellyfish', (.1, .05, .8, .75)),
    'parking': ('Four_park_b_reverse_start', (.15, .15, .95, .95)), 'valet': ('sim_5', (.15, .15, 1, 1)), 'academy': ('sim_6', FULL),
    'circuit': ('circuit', (.1, .1, 1, 1)), 'night_race': ('drive_night', (.1, .1, .95, .95)), 'night': ('shot6_night_istanbul_lights', FULL),
    'drive': ('drive_front', (.1, .1, .95, .95)), 'street': ('drive_day', FULL), 'tractor': ('farm_tractor', FULL), 'harvest': ('farm_combine', FULL),
    'cows': ('Farm_cows', FULL), 'greenhouse': ('Farm_greenhouse', FULL), 'machines': ('Farm_machines', FULL), 'sunflowers': ('Farm_crop_sunflower', FULL),
    'cafe': ('business_0_a', (.12, .15, .97, 1)), 'kebab': ('business_1_b', (.15, .12, .95, .92)), 'washbiz': ('business_2_b', (.15, .12, .95, .92)),
    'home_lake': ('home_0_b', FULL), 'home_mall': ('home_1_a', FULL), 'home_villa': ('home_2_a', FULL),
    'parkour_castle': ('parkour_0_b', FULL), 'parkour_street': ('parkour_1_a', FULL), 'parkour_mall': ('parkour_2_a', FULL),
    'bridge': ('bridge', FULL), 'ferry': ('bridge_sunset', FULL), 'fair': ('fair', (.2, .2, 1, 1)), 'lighthouse': ('lighthouse', FULL),
    'maiden': ('maiden', FULL), 'sultan': ('sultanahmet', FULL), 'town': ('aerial_town', FULL), 'sea': ('sim_4', FULL),
}

META = '''fileFormatVersion: 2
guid: %s
TextureImporter:
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: %d
  textureType: 8
  textureShape: 1
  platformSettings:
%s  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''
PLATFORM = '''  - serializedVersion: 4
    buildTarget: %s
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: %d
    textureCompression: %d
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: %d
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
'''


def meta(path, alpha):
    """Icons keep clean edges with ASTC 5x5, photos are fine with 6x6."""
    fmt = 49 if alpha else 50
    plat = PLATFORM % ('DefaultTexturePlatform', -1, 2, 0)
    for t in ('Android', 'iOS'):
        plat += PLATFORM % (t, fmt, 1, 1)
    guid = hashlib.md5(('ourworld-ui/' + os.path.basename(os.path.dirname(path)) + '/' + os.path.basename(path)).encode()).hexdigest()
    open(path + '.meta', 'w').write(META % (guid, 1 if alpha else 0, plat))


def photo(src, box):
    im = Image.open(src).convert('RGB')
    w, h = im.size
    im = im.crop((int(box[0] * w), int(box[1] * h), int(box[2] * w), int(box[3] * h)))
    w, h = im.size
    if w * H > h * W:
        n = h * W // H; im = im.crop(((w - n) // 2, 0, (w - n) // 2 + n, h))
    else:
        n = w * H // W; im = im.crop((0, (h - n) // 2, w, (h - n) // 2 + n))
    im = im.resize((W, H), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32) / 255
    # small pictures need more light and colour than the full screen does
    lum = a @ np.array([.299, .587, .114], np.float32)
    gamma = float(np.clip(np.log(.46) / np.log(max(.02, lum.mean())), .62, 1.0))
    a = a ** gamma
    lum = (a @ np.array([.299, .587, .114], np.float32))[..., None]
    a = np.clip(lum + (a - lum) * 1.18, 0, 1)
    a = np.clip((a - .5) * 1.06 + .5, 0, 1)
    return Image.fromarray((a * 255 + .5).astype(np.uint8))


if __name__ == '__main__':
    mode, src, out = sys.argv[1:4]
    os.makedirs(out, exist_ok=True)
    if mode == 'icons':
        for f in sorted(os.listdir(src)):
            if f.endswith('.png'):
                p = os.path.join(out, f); Image.open(os.path.join(src, f)).save(p, optimize=True); meta(p, True)
    else:
        for key, (name, box) in PHOTOS.items():
            f = next((os.path.join(d, name + '.png') for d in src.split(':') if os.path.exists(os.path.join(d, name + '.png'))), None)
            if not f: print('missing', key, name); continue
            p = os.path.join(out, key + '.jpg'); photo(f, box).save(p, quality=88); meta(p, False)
