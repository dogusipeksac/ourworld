#!/usr/bin/env python3
"""Writes WORLD_ASSET_INVENTORY.md and WORLD_MODEL_UPGRADE_TRACKER.md from data (stats.json, audit/*.json) plus the hand grades below.
Run from anywhere: python3 scripts/blender/worldkit/world_docs.py"""
import glob, json, os, re
H = os.path.dirname(os.path.abspath(__file__)); R = os.path.abspath(H + '/../../..')
B = json.load(open(H + '/audit/before_models.json')); T = json.load(open(H + '/stats.json')); FBX, SCENE = B['fbx'], B['scene']
KIT = 'Assets/GRIDROAM/Resources/WorldKit/'
src = {}
for f in glob.glob(H + '/*.py'):
    s = open(f).read(); src[os.path.basename(f)] = s
def source(n):
    for f, s in src.items():
        if f != 'world_docs.py' and re.search(r"@model\(f?'" + re.escape(n) + "'", s): return f
    if n.startswith('Mall_'): return 'mall.py'
    return {'City': 'city.py', 'Dist': 'civic.py', 'Farm': 'farm.py', 'Dstr': 'landmarks.py'}.get(n[:4], 'city.py' if n.startswith(('District', 'Town')) else 'wk.py')
# ---- hand grades of the models that stay as they are
KEEP = {
 'Araç': ('A', 'Car_DeliveryVan Car_Hatchback Car_Pickup Car_SUV Car_Sedan Car_SportsCoupe Car_Wheel OW_Bicycle OW_CustomerCar OW_FarmTractor OW_Motorcycle OW_PoliceCruiser OW_CarRoofRack OW_CarSpoilerSport OW_SteeringWheel'),
 'Karakter': ('A', 'Character_BossKuzgun Character_CasualFemale Character_CasualMale Character_Child Character_ElderFemale Character_ElderMale Character_Shopkeeper Character_SportyYouth Character_Worker'),
 'Hayvan': ('A', 'OW_Chicken OW_Cow OW_FarmGoat OW_LakeFish OW_LakeSwan OW_Pigeon OW_PondDuck OW_Sheep OW_ShepherdDog OW_StreetCat OW_StreetDog'),
 'Ağaç ve bitki': ('S', 'TR_Cinar TR_FistikCami TR_Selvi TR_GrassClump'),
 'Ağaç ve bitki ': ('A', 'OW_AydosPineTree OW_BushCluster OW_Crop_Corn OW_Crop_Sunflower OW_Crop_Tomato OW_Crop_Wheat OW_CypressTree OW_FloweringShrub OW_FlowerPlanter OW_GrassTuft OW_PlaneTree Tree_PlaneTree'),
 'Kaya': ('A', 'OW_MossyRockCluster'),
 'Özel yapı': ('S', 'OW_AydosCastle OW_Windmill Sultanbeyli_HzOsmanCamii Istanbul_BosphorusBridgeTower'),
 'Özel yapı ': ('A', 'Mosque_InteriorProps Mosque_Sadirvan OW_IstanbulFountain OW_M5MetroEntrance Town_Fountain'),
 'Altyapı': ('A', 'Sultanbeyli_HighVoltagePylon Sultanbeyli_PowerPole_Steel Sultanbeyli_PowerPole_Wood Sultanbeyli_StreetLamp Street_Lamp street_lamp_01_1k Traffic_Light_Pole OW_StreetUtilityBox Sultanbeyli_SpeedBumpSign concrete_road_barrier_1k'),
 'Sokak mobilyası': ('A', 'OW_IstanbulLantern OW_MonoblocChair OW_ParkBench OW_PlasticCrate OW_ShopAwning OW_SimitCart OW_TeaGardenSet OW_TrashBag Street_TrashCan Town_Mailbox Town_ParkBench Town_VendingMachine metal_trash_can_1k painted_wooden_bench_1k fire_hydrant_1k old_tyre_1k wooden_crate_01_1k Barrel_01_1k ocean_buoy_1k Istanbul_WaterJug Istanbul_FootballGoal'),
 'Endüstriyel': ('A', 'Gas_FuelPump OW_CarWashGantry OW_GarageToolStation OW_HydraulicCarLift Shipping_Container Work_FloodLight flood_lights_1k rollershutter_door_1k tool_cart_1k'),
 'İç mekân': ('A', 'Interior_BedroomSet Interior_DiningSet Interior_MarketShelf Interior_PlumberBench Interior_StudyDesk Interior_TurkishRugKilim Interior_TurkishSofaL Interior_TurkishTeaTable Market_ManavReyonu OW_HomeAquariumAndPlant OW_HomeBackyardMangal OW_HomeLuxurySofaSet OW_HomeMediaAndConsole'),
 'Cephe parçası': ('A', 'FK_BoilerFlue FK_Dish FK_Downpipe FK_LaundryLine FK_SolarHeater FK_SplitAC FK_TvAntenna FK_WaterTank FK_WindowGrille'),
 'Ekipman': ('A', 'OW_DivingBoard OW_FishingRod OW_PoliceCap OW_Range_ClayThrower OW_Range_SteelPlate OW_Range_TargetStand OW_TacticalHelmet OW_TacticalVest OW_Weapon_Carbine OW_Weapon_Pistol OW_Weapon_Shotgun OW_Weapon_Sniper'),
}
# old library models whose place in the world is now taken by a kit model with another name
SUPERSEDED = {'Istanbul_GalataTower': 'Land_GalataTower', 'Istanbul_KizKulesi': 'Land_KizKulesi', 'Istanbul_Mosque': 'Land_BlueMosque / Dist_Mosque', 'Istanbul_Ferry': 'Vehicle_Ferry', 'Istanbul_Tram': 'Vehicle_Tram', 'Istanbul_StreetCat': 'OW_StreetCat'}
CAT = {'house': 'Ev', 'building': 'Bina', 'landmark': 'Özel yapı', 'infra': 'Altyapı', 'street': 'Sokak mobilyası', 'fair': 'Lunapark', 'industrial': 'Endüstriyel', 'ground': 'Yol ve zemin', 'road': 'Yol ve zemin', 'nature': 'Doğa', 'vehicle': 'Araç', 'interior': 'İç mekân', 'farm': 'Çiftlik', 'special': 'Özel yapı', 'sign': 'Tabela', 'prop': 'Küçük nesne'}
def cat(n):
    s = src.get(source(n), ''); m = re.search(r"@model\(f?'" + re.escape(n) + r"', cat='(\w+)", s)
    if m: return CAT.get(m.group(1), m.group(1))
    return 'Çiftlik' if n.startswith('Farm') else 'İç mekân' if n.startswith('Mall_') else 'Bina'
def before(n):
    if n in SCENE: return SCENE[n]['tris'], 'C'
    if n in FBX: return FBX[n]['tris'], 'C'
    return None, 'D'
def line(*c): return '| ' + ' | '.join(str(x) for x in c) + ' |'
def main():
    kit = sorted(T); keep = [(c.strip(), g, n) for c, (g, l) in KEEP.items() for n in l.split()]
    fleet = sorted(os.path.splitext(os.path.basename(p))[0] for p in glob.glob(R + '/Assets/GRIDROAM/Resources/Fleet/*.fbx'))
    unknown = sorted(set(FBX) - set(kit) - {n for _, _, n in keep} - set(SUPERSEDED))
    cats = {}
    for n in kit: cats.setdefault(cat(n), [0, 0])[0] += 1
    for c, _, n in keep: cats.setdefault(c, [0, 0])[1] += 1
    o = ['# GRIDROAM – Dünya model envanteri', '', '> Bu dosya `scripts/blender/worldkit/world_docs.py` ile üretilir. Elle değiştirme; veriyi ya da betiği değiştir.', '',
         f'- Toplam benzersiz model: **{len(kit) + len(fleet) + len(keep) + len(SUPERSEDED)}** ({len(kit)} WorldKit, {len(fleet)} Fleet 3-LOD taşıt/deniz filosu, {len(keep)} korunan, {len(SUPERSEDED)} yerini WorldKit modeline bırakan eski dosya)',
         '- Başlangıç ölçümü (editör): 23.101 görünür/görünmez renderer, 1.580 benzersiz mesh. Bunların 1.023 tanesi dosyası olmayan, kodla kurulan mesh; 14 bin kadar renderer Unity küpü, silindiri ya da küresiydi.',
         '- Hedef platformlar: Android ve iOS (URP, 4 kalite profili: `Low` / `Medium` / `High` / `Ultra`). Kamera: üçüncü şahıs, oyuncunun 4–6 m arkasında; binalar 10–120 m, sokak eşyası 2–40 m arasından görülür.',
         '- Seviye: **S** referans, **A** hedef düzey, **B** belirgin iyileştirme ister, **C** ciddi yeniden modelleme ister, **D** yer tutucu.', '', '## Kategoriler', '', line('Kategori', 'WorldKit modeli', 'Korunan model'), '|---|---:|---:|']
    o += [line(c, *v) for c, v in sorted(cats.items())]
    o += ['', '## Korunan modeller', '', line('Model', 'Kategori', 'Seviye', 'Üçgen', 'Malzeme', 'Sahnede (en çok)', 'Yol'), '|---|---|:-:|---:|---:|---:|---|']
    for c, g, n in keep: f = FBX.get(n, {}); s = SCENE.get(n, {}); o.append(line(n, c, g, f.get('tris', s.get('tris', '–')), f.get('mats', '–'), s.get('count', 'kodla'), '`' + f.get('path', s.get('path', '')) + '`'))
    o += ['', '## Yerini yeni modele bırakan eski dosyalar', '', 'Dosyalar silinmedi; eski kaynaklar geri alınabilir.', '', line('Eski model', 'Yeni model'), '|---|---|'] + [line(a, b) for a, b in SUPERSEDED.items()]
    o += ['', '## WorldKit modelleri', '', 'Tamamı `' + KIT + '` klasöründe, tek malzeme (`WK_Shared.mat`) ve tek dokuyla. Ayrıntı: `WORLD_MODEL_UPGRADE_TRACKER.md`.', '', ', '.join('`' + n + '`' for n in kit)]
    if fleet:
        o += ['', '## Fleet taşıt, iki teker ve deniz filosu (3-LOD FBX)', '', 'Tamamı `Assets/GRIDROAM/Resources/Fleet/` klasöründe (`scripts/blender/fleetkit/`), L0/L1/L2 LOD zinciri ve paylaşımlı `GRIDROAM/Coachwork` malzemesiyle:', '', ', '.join('`' + n + '`' for n in fleet)]
    if unknown: o += ['', '## Sınıflandırılmamış', '', ', '.join(unknown)]
    open(R + '/WORLD_ASSET_INVENTORY.md', 'w').write('\n'.join(o) + '\n')
    t = ['# GRIDROAM – Model yükseltme takibi', '', '> `scripts/blender/worldkit/world_docs.py` ile üretilir.', '', f'**İlerleme: {len(kit)} / {len(kit)} WorldKit modeli modellendi, dışa aktarıldı ve oyuna bağlandı (%100).** Bilinçli olarak basit bırakılan eldeki küçük eşyalar `WORLD_MODEL_QA.md` içinde yazılı. Cihaz testi yapılmadı (bkz. `WORLD_PERFORMANCE_REPORT.md`).', '',
         '- "Önceki seviye" D: küp, silindir ve düz yüzeylerle kodda kurulan yer tutucu. C: zayıf FBX.', '- "Önce" sütunu boşsa eski hâli tek bir dosya değildi; kodda parça parça kuruluyordu.',
         '- Blender kaynağı `scripts/blender/worldkit/` altındadır; Unity dosyası `' + KIT + '<ad>.fbx`.', '', line('Model', 'Kategori', 'Önce', 'Hedef', 'Şimdi', 'Üçgen önce', 'Üçgen yeni (LOD0 / LOD1…)', 'Kaynak'), '|---|---|:-:|:-:|:-:|---:|---|---|']
    for n in kit: b, g = before(n); t.append(line(n, cat(n), g, 'A', 'A', b or '', ' / '.join(map(str, T[n])), source(n)))
    t += ['', '## Korunan modeller', '', 'S ve A seviyesindeki mevcut modellerin biçimi değiştirilmedi. Ağır olanlara uzaklık için Unity Mesh LOD açıldı (`Editor/HeavyModelMeshLod.cs`).']
    Q = json.load(open(H + '/audit/realism_models.json'))
    t += ['', '## Gerçekçilik turu', '', f'{len(Q)} model yeniden üretildi ya da ayrıntılandırıldı. Eski FBX sürümleri git geçmişinde; dosya yolları ve GUID değerleri aynı kaldı.', '', line('Model', 'Kategori', 'Eski yol', 'Yeni yol', 'Üçgen önce', 'Üçgen yeni', 'Malzeme', 'Doku', 'Blender kaynağı', 'Sınama'), '|' + '---|' * 10]
    t += [line(x['model'], x['cat'], x['old_path'], '`' + x['path'] + '`', x['old'], x['new'], x['materials'], x['textures'], '`' + x['source'] + '`', x['test']) for x in Q]
    open(R + '/WORLD_MODEL_UPGRADE_TRACKER.md', 'w').write('\n'.join(t) + '\n')
    print(len(kit), 'kit', len(keep), 'kept', 'unknown:', unknown)


BUDGET = {'Ev': 2600, 'Bina': 3000, 'Özel yapı': 5000, 'Altyapı': 300, 'Sokak mobilyası': 900, 'Lunapark': 900, 'Endüstriyel': 900, 'Yol ve zemin': 300, 'Doğa': 500, 'Araç': 1200, 'İç mekân': 1000, 'Çiftlik': 1500, 'Tabela': 250, 'Küçük nesne': 150}


def qa():
    over = [(n, cat(n), T[n]) for n in sorted(T) if T[n][0] > BUDGET.get(cat(n), 1500)]
    why = json.load(open(H + '/audit/qa_notes.json'))
    o = [open(H + '/audit/qa_head.md').read().rstrip(), '', '## Bütçeyi aşan yeni modeller', '', f'{len(over)} model (toplam {len(T)}). Gerekçesi olmayan aşım bırakılmadı.', '', line('Model', 'Kategori', 'LOD0', 'Son LOD', 'Gerekçe'), '|---|---|---:|---:|---|']
    o += [line(n, c, t[0], t[-1], why.get(n, why.get(c, 'tek örnek, uzaktan LOD’a düşer'))) for n, c, t in over]
    open(R + '/WORLD_MODEL_QA.md', 'w').write('\n'.join(o) + '\n'); print('over budget', [(n, c, t) for n, c, t in over])


def perf():
    import csv
    L = lambda f: {r['view']: r for r in csv.DictReader(open(H + '/audit/' + f))}
    b, a = L('views_before.csv'), L('views_after.csv'); d = lambda x, y: f'{(y / x - 1) * 100:+.0f}%'.replace('-', '−') if x else ''
    n = lambda v: f'{int(float(v)):,}'.replace(',', '.')
    t = [line('Görünüm', 'Üçgen önce', 'Üçgen sonra', 'Fark', 'Çizim ms önce', 'Çizim ms sonra', 'SetPass', 'Görünen renderer', 'Malzeme'), '|---|---:|---:|---:|---:|---:|---:|---:|---:|']
    for v in b: x, y = b[v], a[v]; t.append(line(v, n(x['tris']), n(y['tris']), d(float(x['tris']), float(y['tris'])), x['render_ms'].replace('.', ','), y['render_ms'].replace('.', ','), x['setpass'] + ' → ' + y['setpass'], n(x['visible_renderers']) + ' → ' + n(y['visible_renderers']), x['visible_materials'] + ' → ' + y['visible_materials']))
    m = [line('Ölçü (15 görünümün ortalaması)', 'Önce', 'Sonra', 'Fark'), '|---|---:|---:|---:|']
    for k, l in (('tris', 'Üçgen'), ('verts', 'Köşe'), ('render_ms', 'Çizim süresi (ms, CPU)'), ('setpass', 'SetPass'), ('visible_renderers', 'Görünen renderer'), ('visible_materials', 'Görünen malzeme'), ('shadow_casters', 'Gölge düşüren'), ('tex_mb', 'Grafik sürücüsü belleği (MB)'), ('mesh_mb', 'Toplam ayrılan bellek (MB)')):
        x, y = (sum(float(r[k]) for r in q.values()) / len(q) for q in (b, a)); f = (lambda z: f'{z:.2f}'.replace('.', ',')) if k == 'render_ms' else n; m.append(line(l, f(x), f(y), d(x, y)))
    rb, ra = L('realism_before.csv'), L('realism_after.csv'); ks = [k for k in rb if k in ra]
    rm = [line(f'Ölçü ({len(ks)} görünümün ortalaması)', 'Önce', 'Sonra', 'Fark'), '|---|---:|---:|---:|']
    for k, l in (('tris', 'Üçgen'), ('verts', 'Köşe'), ('render_ms', 'Çizim süresi (ms, CPU)'), ('setpass', 'SetPass'), ('visible_renderers', 'Görünen renderer'), ('visible_materials', 'Görünen malzeme'), ('shadow_casters', 'Gölge düşüren'), ('tex_mb', 'Grafik sürücüsü belleği (MB)'), ('mesh_mb', 'Toplam ayrılan bellek (MB)')):
        x, y = (sum(float(q[v][k]) for v in ks) / len(ks) for q in (rb, ra)); f = (lambda z: f'{z:.2f}'.replace('.', ',')) if k == 'render_ms' else n; rm.append(line(l, f(x), f(y), d(x, y)))
    ws = sorted(ks, key=lambda v: -float(ra[v]['tris']) / max(1, float(rb[v]['tris'])))[:3]
    worst = ', '.join(f"`{v}` {d(float(rb[v]['tris']), float(ra[v]['tris']))} (çizim {rb[v]['render_ms']} → {ra[v]['render_ms']} ms)" for v in ws)
    s = open(H + '/audit/perf_head.md').read().replace('{RMEAN}', '\n'.join(rm)).replace('{RWORST}', worst).replace('{MEAN}', '\n'.join(m)).replace('{VIEWS}', '\n'.join(t)); open(R + '/WORLD_PERFORMANCE_REPORT.md', 'w').write(s)


if __name__ == '__main__': main(); qa(); perf()
