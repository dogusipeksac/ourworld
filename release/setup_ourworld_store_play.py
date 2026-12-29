#!/usr/bin/env python3
"""Creates all 26 one-time products of Docs/IAP_PRODUCTS.md (10 permanent simulation specials, 8 permanent 3D luxury outfits, 3 game money packs, 5 developer support tiers) on Google Play as drafts.

Run with --activate to put them on sale: players of any live version that shows them can then buy.
"""
import base64
import json
import os
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

PACKAGE_NAME = "com.dogusipeksac.ourworld"
ENV_FILE = Path.home() / ".config" / "mydiary" / "release.env"
SHEET = Path(__file__).resolve().parent.parent / "Docs" / "IAP_PRODUCTS.md"
BASE = f"https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{PACKAGE_NAME}"
OPTION = "buy"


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


def main() -> None:
    rows = [[c.strip() for c in l.split("|")[1:-1]] for l in SHEET.read_text(encoding="utf-8").splitlines() if l.startswith("|")]
    prices = {r[0].strip("`"): r[1].split()[0] for r in rows if r[0].startswith("`com.")}
    texts = {r[0]: r for r in rows}
    if len(prices) != 26:
        raise SystemExit(f"Expected 26 products, read {len(prices)}")
    token = mint_access_token(load_service_account())
    have = {p["productId"]: p for p in api_json("GET", f"{BASE}/oneTimeProducts", token)[1].get("oneTimeProducts", [])}

    for pid, price in prices.items():
        if pid not in have:
            t = texts[pid.split(".")[-1]]
            _, conv = api_json("POST", f"{BASE}/pricing:convertRegionPrices", token, {"price": {"currencyCode": "TRY", "units": price}})
            regions = [{"regionCode": code, "price": r["price"], "availability": "AVAILABLE"} for code, r in conv["convertedRegionPrices"].items()]
            for r in regions:
                if r["regionCode"] == "TR":
                    r["price"] = {"currencyCode": "TRY", "units": price}
            other = conv["convertedOtherRegionsPrice"]
            body = {
                "packageName": PACKAGE_NAME,
                "productId": pid,
                "listings": [
                    {"languageCode": "tr-TR", "title": t[1], "description": t[2]},
                    {"languageCode": "en-US", "title": t[3], "description": t[4]},
                ],
                "purchaseOptions": [{
                    "purchaseOptionId": OPTION,
                    "buyOption": {"legacyCompatible": True, "multiQuantityEnabled": False},
                    "regionalPricingAndAvailabilityConfigs": regions,
                    "newRegionsConfig": {"usdPrice": other["usdPrice"], "eurPrice": other["eurPrice"], "availability": "AVAILABLE"},
                }],
            }
            query = urllib.parse.urlencode({"allowMissing": "true", "updateMask": "listings,purchaseOptions", "regionsVersion.version": conv["regionVersion"]["version"]})
            _, have[pid] = api_json("PATCH", f"{BASE}/onetimeproducts/{pid}?{query}", token, body)
        if "--activate" in sys.argv and have[pid]["purchaseOptions"][0].get("state") != "ACTIVE":
            api_json("POST", f"{BASE}/oneTimeProducts/{pid}/purchaseOptions:batchUpdateStates", token, {"requests": [
                {"activatePurchaseOptionRequest": {"packageName": PACKAGE_NAME, "productId": pid, "purchaseOptionId": OPTION}}]})
        p = api_json("GET", f"{BASE}/oneTimeProducts/{pid}", token)[1]
        o = p["purchaseOptions"][0]
        tr = next(r["price"] for r in o["regionalPricingAndAvailabilityConfigs"] if r["regionCode"] == "TR")
        print(f"[OK] {pid} state={o.get('state')} TR={tr} regions={len(o['regionalPricingAndAvailabilityConfigs'])} texts={[x['languageCode'] + ': ' + x['title'] for x in p['listings']]}")


if __name__ == "__main__":
    main()
