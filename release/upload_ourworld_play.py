#!/usr/bin/env python3
"""
Populates Google Play Console store listing metadata (tr-TR & en-US),
contact details, 512x512 app icon, 1024x500 feature graphics, and
Phone / 7" Tablet / 10" Tablet screenshots for Our World (com.dogusipeksac.ourworld)
via the official Google Play Developer API v3.
"""

import base64
import io
import json
import os
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from PIL import Image

PACKAGE_NAME = "com.dogusipeksac.ourworld"
PROJECT_ROOT = Path(__file__).resolve().parent.parent
SHOTS_ROOT = PROJECT_ROOT / "release" / "store_screenshots"
APP_ICON_SRC = PROJECT_ROOT / "Assets" / "GRIDROAM" / "Art" / "Store" / "AppIcon_1024.png"

ENV_FILE = Path.home() / ".config" / "mydiary" / "release.env"


def load_service_account() -> dict:
    sa_path = os.environ.get("PLAY_JSON_KEY")
    if not sa_path and ENV_FILE.exists():
        for line in ENV_FILE.read_text(encoding="utf-8").splitlines():
            if line.startswith("PLAY_JSON_KEY="):
                sa_path = os.path.expanduser(line.split("=", 1)[1].strip().strip('"').strip("'"))
                break
    if not sa_path or not Path(sa_path).exists():
        raise SystemExit(f"PLAY_JSON_KEY not found (checked env & {ENV_FILE})")
    return json.loads(Path(sa_path).read_text(encoding="utf-8"))


def mint_access_token(sa: dict) -> str:
    now = int(time.time())
    hdr = base64.urlsafe_b64encode(json.dumps({"alg": "RS256", "typ": "JWT"}).encode()).rstrip(b"=")
    clm = base64.urlsafe_b64encode(json.dumps({
        "iss": sa["client_email"],
        "scope": "https://www.googleapis.com/auth/androidpublisher",
        "aud": "https://oauth2.googleapis.com/token",
        "iat": now,
        "exp": now + 600,
    }).encode()).rstrip(b"=")
    signing_input = hdr + b"." + clm
    with tempfile.NamedTemporaryFile("w", delete=False) as kf:
        kf.write(sa["private_key"])
        kpath = kf.name
    try:
        sig = subprocess.check_output(["openssl", "dgst", "-sha256", "-sign", kpath], input=signing_input)
    finally:
        os.unlink(kpath)
    jwt_tok = (signing_input + b"." + base64.urlsafe_b64encode(sig).rstrip(b"=")).decode()
    data = urllib.parse.urlencode({
        "grant_type": "urn:ietf:params:oauth:grant-type:jwt-bearer",
        "assertion": jwt_tok,
    }).encode()
    req = urllib.request.Request("https://oauth2.googleapis.com/token", data=data)
    with urllib.request.urlopen(req, timeout=20) as r:
        return json.loads(r.read().decode())["access_token"]


def send(req, what: str, timeout: int, tries: int):
    """Sends a request; when Google answers 5xx or the line drops it is sent again, up to `tries` times."""
    for attempt in range(1, tries + 1):
        try:
            with urllib.request.urlopen(req, timeout=timeout) as r:
                raw = r.read().decode("utf-8")
                return r.status, (json.loads(raw) if raw else {})
        except urllib.error.HTTPError as e:
            err_raw = e.read().decode("utf-8", errors="replace")
            if e.code < 500:
                raise RuntimeError(f"HTTP {e.code} on {what}: {err_raw}") from e
            if attempt == tries:
                raise ConnectionError(f"HTTP {e.code} on {what}: {err_raw}") from e
        except OSError:
            if attempt == tries:
                raise
        time.sleep(5 * attempt)


def api_json(method: str, url: str, token: str, payload=None):
    headers = {"Authorization": f"Bearer {token}"}
    body = None
    if payload is not None:
        headers["Content-Type"] = "application/json"
        body = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(url, data=body, headers=headers, method=method)
    return send(req, f"{method} {url}", 180, 1 if url.endswith(":commit") else 6)


def api_upload_png(url: str, token: str, png_bytes: bytes, tries: int = 6):
    headers = {
        "Authorization": f"Bearer {token}",
        "Content-Type": "image/png",
    }
    req = urllib.request.Request(url, data=png_bytes, headers=headers, method="POST")
    return send(req, f"image upload to {url}", 240, tries)


def build_512_icon_png() -> bytes:
    with Image.open(APP_ICON_SRC) as im:
        im = im.convert("RGBA").resize((512, 512), Image.Resampling.LANCZOS)
        buf = io.BytesIO()
        im.save(buf, format="PNG", optimize=True)
        return buf.getvalue()


LISTINGS = {
    "tr-TR": {
        "title": "Bizim Dünyamız · Açık Dünya",
        "shortDescription": "3D açık dünya: çiftlik, oto tamir, modifiye, balık, dalış, yarış ve 5 spor",
        "fullDescription": "Bizim Dünyamız (Our World), oyuncularının fikirleriyle büyüyen, yaşayan bir 3D açık dünya oyunu. Mahallende yürü, arabana atla, işini kur, çiftliğini büyüt, sahaya çık.\n\nÖNE ÇIKANLAR:\n• Yaşayan açık dünya: Mahalle sokakları, trafik ışıkları, 5 katlı AVM, göl, deniz feneri, marina, çiftlik vadisi ve Boğaz'ın karşı yakasındaki İstanbul semtleri. Otobüs, metro, taksi ve gece gündüz döngüsü.\n• Aydos Çiftliği: Traktörle tarlanı sür, ek ve biç; hayvanlarını besle, süt sağ, inşaat ustalarınla çiftliğini büyüt.\n• Araba ve işletme: Detaylı araç iç mekânlarıyla sür, kendi aracını liftte tamir et, yıka, boya ve modifiye et. Tamirhane ve oto yıkama açıp müşterilerden kazan.\n• Balıkçılık ve derin dalış: Olta ve misina gerginliğiyle balık tut, tekneyle açıl, 30 m derin Boğaz resifinde 8 yeni dev tür arasında dal ve batıkları keşfet.\n• Park sınavları, vale ve yarış pistleri: Dar yere park et, vale vardiyası tut, bot rakiplere karşı araba ve motorla yarış.\n• 5 spor: 3v3 halı saha, 2v2 basketbol, 2v2 voleybol, 1v1 tenis, 50 m yüzme ve atlama.\n• 4v4 Taktik Arena: Kapalı arenada botlarla takım maçı.\n• Evcil hayvan sahiplen, komşularla arkadaş ol, hikâye görevlerini bitir, yeni Öneri ve Bug Panosu ile oyunu birlikte geliştir.\n• Zorunlu reklam yok, çevrimdışı oynanır. İsteğe bağlı ödüllü reklamlar ve uygulama içi satın almalar (kalıcı simülasyon paketleri, 3D kıyafetler, oyun parası ve geliştirici desteği) vardır."
    },
    "en-US": {
        "title": "Our World · Living Open World",
        "shortDescription": "3D open world: farming, car repair & tuning, fishing, diving, racing & 5 sports",
        "fullDescription": "Our World is a living 3D open-world game that grows with its players' ideas. Walk your neighbourhood, jump in your car, start a business, grow your farm and hit the pitch.\n\nKEY FEATURES:\n• Living open world: neighbourhood streets, working traffic lights, a 5-storey mall, a lake, a lighthouse, a marina, a farm valley and the Istanbul districts across the Bosphorus. City bus, metro, taxis and a day and night cycle.\n• Aydos Farm: plough, sow and harvest by tractor, feed and milk your animals, and grow your farm with an active construction crew.\n• Cars and business: drive with detailed car interiors, repair, wash, paint and tune your own car on the lift, and earn from workshop & car wash customers.\n• Fishing and deep diving: fight fish with rod and line tension, take a boat out, dive 30 m deep among 8 new marine giants and uncover sunken wrecks.\n• Parking tests, valet and race circuits: park in tight spots, work a valet shift, and race cars and motorbikes against bots.\n• 5 sports: 3v3 football, 2v2 basketball, 2v2 volleyball, 1v1 tennis, 50 m swimming and diving.\n• 4v4 Tactical Arena: team matches with bots in a closed arena.\n• Adopt a pet, befriend your neighbours, finish story missions and shape the game together via the live Ideas & Bug Board.\n• No forced ads, playable offline. Optional rewarded ads and in-app purchases: permanent simulation kits, 3D outfits, game money and developer support."
    }
}

NOTES = json.loads((PROJECT_ROOT / "release" / "release_notes.json").read_text(encoding="utf-8"))


def upload_bundle(url: str, token: str, path: Path) -> int:
    """Resumable upload in 8 MB pieces: a dropped connection costs one piece, not the whole bundle."""
    data, step = path.read_bytes(), 8 << 20
    auth = {"Authorization": f"Bearer {token}"}
    start = urllib.request.Request(url, data=b"", method="POST", headers={**auth, "X-Upload-Content-Type": "application/octet-stream", "X-Upload-Content-Length": str(len(data))})
    with urllib.request.urlopen(start, timeout=60) as r:
        session = r.headers["Location"]
    pos, misses = 0, 0
    ask = False
    while True:
        end = min(pos + step, len(data))
        rng = f"bytes */{len(data)}" if ask else f"bytes {pos}-{end - 1}/{len(data)}"
        req = urllib.request.Request(session, data=b"" if ask else data[pos:end], method="PUT", headers={**auth, "Content-Range": rng})
        try:
            with urllib.request.urlopen(req, timeout=300) as r:
                return json.loads(r.read())["versionCode"]
        except urllib.error.HTTPError as e:
            if e.code == 308:  # piece stored; Range says how far the server got
                got = e.headers.get("Range")
                pos, misses, ask = (int(got.rsplit("-", 1)[1]) + 1 if got else 0), 0, False
                print(f"  bundle {pos * 100 // len(data)}%", flush=True)
                continue
            if e.code < 500:
                raise RuntimeError(f"HTTP {e.code} uploading bundle: {e.read().decode('utf-8', errors='replace')}") from e
        except OSError:
            pass
        misses, ask = misses + 1, True  # ask the server where to go on
        if misses > 6:
            raise RuntimeError("bundle upload kept failing")
        time.sleep(3 * misses)


def upload_image_set(set_url: str, upload_url: str, token: str, files) -> int:
    """Replaces one screenshot set in order; after a dropped connection the whole set is cleared and sent again."""
    for attempt in range(4):
        try:
            api_json("DELETE", set_url, token)
            for f in files:
                api_upload_png(upload_url, token, f.read_bytes(), tries=1)  # a repeat could add the picture twice
            return len(files)
        except OSError:
            if attempt == 3:
                raise
            time.sleep(4)


def main():
    for lang, data in LISTINGS.items():
        assert len(data["title"]) <= 30, f"{lang} title > 30 ({len(data['title'])})"
        assert len(data["shortDescription"]) <= 80, f"{lang} shortDescription > 80 ({len(data['shortDescription'])})"
        assert len(data["fullDescription"]) <= 4000, f"{lang} fullDescription > 4000"

    sa = load_service_account()
    token = mint_access_token(sa)

    base = f"https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{PACKAGE_NAME}/edits"
    upload_base = f"https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/{PACKAGE_NAME}/edits"

    _, edit = api_json("POST", base, token, {})
    edit_id = edit["id"]
    print(f"[OK] Opened Play editId={edit_id}")

    try:
        # 1. App Contact Details
        api_json("PUT", f"{base}/{edit_id}/details", token, {
            "defaultLanguage": "tr-TR",
            "contactEmail": "contact@dogusipeksac.com",
            "contactWebsite": "https://dogusipeksac.com",
        })
        print("[OK] Updated app contact details (defaultLanguage=tr-TR, email, website)")

        icon_bytes = build_512_icon_png()

        # 2. Listings & Visual Assets for both tr-TR and en-US
        jobs = []
        for lang, listing in LISTINGS.items():
            api_json("PUT", f"{base}/{edit_id}/listings/{lang}", token, listing)
            print(f"[OK] Updated listing texts ({lang}): '{listing['title']}'")

            # App icon (512x512)
            api_json("DELETE", f"{base}/{edit_id}/listings/{lang}/icon", token)
            api_upload_png(f"{upload_base}/{edit_id}/listings/{lang}/icon?uploadType=media", token, icon_bytes)
            print(f"[OK] Uploaded 512x512 icon ({lang})")

            # Feature Graphic (1024x500)
            fg_file = SHOTS_ROOT / "google_play_feature" / (
                "feature_graphic_en_1024x500.png" if lang == "en-US" else "feature_graphic_1024x500.png"
            )
            if fg_file.exists():
                api_json("DELETE", f"{base}/{edit_id}/listings/{lang}/featureGraphic", token)
                api_upload_png(
                    f"{upload_base}/{edit_id}/listings/{lang}/featureGraphic?uploadType=media",
                    token,
                    fg_file.read_bytes(),
                )
                print(f"[OK] Uploaded featureGraphic ({lang}): {fg_file.name}")

            # Phone, 7" Tablet, 10" Tablet Screenshots
            shot_base = (SHOTS_ROOT / "en-US") if lang == "en-US" else SHOTS_ROOT
            image_sets = [
                ("phoneScreenshots", shot_base / "google_play_phone"),
                ("sevenInchScreenshots", shot_base / "google_play_tablet_7"),
                ("tenInchScreenshots", shot_base / "google_play_tablet_10"),
            ]
            for img_type, folder in image_sets:  # sent together below
                if not folder.exists():
                    continue
                files = sorted(p for p in folder.iterdir() if p.is_file() and p.suffix.lower() == ".png")
                if not files:
                    continue
                jobs.append((f"{img_type} ({lang})", f"{base}/{edit_id}/listings/{lang}/{img_type}",
                             f"{upload_base}/{edit_id}/listings/{lang}/{img_type}?uploadType=media", files))

        with ThreadPoolExecutor(4) as pool:
            for job, count in zip(jobs, pool.map(lambda j: upload_image_set(j[1], j[2], token, j[3]), jobs)):
                print(f"[OK] Uploaded {count} {job[0]}", flush=True)

        # 3. --bundle <aab>: upload it and roll it out to production
        if "--bundle" in sys.argv:
            aab = Path(sys.argv[sys.argv.index("--bundle") + 1])
            code = upload_bundle(f"{upload_base}/{edit_id}/bundles?uploadType=resumable", token, aab)
            print(f"[OK] Uploaded {aab.name}: versionCode {code}")
            api_json("PUT", f"{base}/{edit_id}/tracks/production", token, {"track": "production", "releases": [{
                "name": NOTES["version"], "versionCodes": [str(code)], "status": "completed",
                "releaseNotes": [{"language": "tr-TR", "text": NOTES["tr"]}, {"language": "en-US", "text": NOTES["en"]}]}]})
            print(f"[OK] Production release {NOTES['version']} ({code})")

        # 4. Validate & Commit Edit
        api_json("POST", f"{base}/{edit_id}:validate", token, {})
        print("[OK] Edit validated cleanly")
        api_json("POST", f"{base}/{edit_id}:commit", token, {})
        print("=== Google Play Store Listing & Visual Assets COMMITTED! ===")
    except Exception:
        try:
            api_json("DELETE", f"{base}/{edit_id}", token)
        except Exception:
            pass
        raise


if __name__ == "__main__":
    main()
