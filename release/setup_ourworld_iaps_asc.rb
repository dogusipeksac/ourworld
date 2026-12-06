#!/usr/bin/env ruby
# encoding: utf-8
# frozen_string_literal: true

# Creates or updates the 3 Non-Consumable Cosmetic & Luxury In-App Purchases
# on App Store Connect for Our World (APP_ID=6838324963), including:
#   - Product definitions (NON_CONSUMABLE)
#   - Turkish (tr) and English (en-US) localizations
#   - Real worldwide Price Schedules (USA base -> Apple equalized worldwide including TUR)

require "jwt"
require "net/http"
require "json"
require "openssl"
require "digest"

APP_ID = ENV.fetch("ASC_APP_ID", "6838324963")
KEY_ID = ENV.fetch("ASC_KEY_ID", "TV4HSWZAY7")
ISSUER_ID = ENV.fetch("ASC_ISSUER_ID", "a64bf208-5fac-4899-bacf-609fade250b4")
KEY_PATH = ENV.fetch("ASC_KEY_PATH", "/Users/dogusipeksac/.config/mydiary/AuthKey_TV4HSWZAY7.p8")
KEY = OpenSSL::PKey::EC.new(File.read(KEY_PATH))

def make_token
  now = Time.now.to_i
  JWT.encode({ iss: ISSUER_ID, iat: now, exp: now + 600, aud: "appstoreconnect-v1" }, KEY, "ES256", { kid: KEY_ID })
end

def api(method, url, body = nil)
  u = URI(url)
  cls = { "GET" => Net::HTTP::Get, "POST" => Net::HTTP::Post, "PATCH" => Net::HTTP::Patch }[method]
  req = cls.new(u)
  req["Authorization"] = "Bearer #{make_token}"
  if body
    req["Content-Type"] = "application/json"
    req.body = JSON.generate(body)
  end
  res = Net::HTTP.start(u.hostname, u.port, use_ssl: true) { |h| h.request(req) }
  parsed = res.body && !res.body.empty? ? JSON.parse(res.body) : {}
  [res.code.to_i, parsed]
end

PACKS = [
  {
    product_id: "com.dogusipeksac.ourworld.tactical_weapon_skins",
    ref_name: "4v4 Tactical Weapon Skins",
    usd_price: "2.99",
    review_shot: File.expand_path("store_screenshots/app_store_6.7/07_shooting_range_swim.png", __dir__),
    review_note: "Permanent cosmetic weapon finishes for 4v4 Tactical Arena. Open Phone -> Stats -> VIP Store (or 4v4 Arena Buy Menu -> VIP Weapon Skins) to purchase and equip.",
    locs: {
      "tr" => {
        name: "4v4 Özel Silah Skinleri",
        desc: "4v4 Taktik Arena için 4 kalıcı lüks silah kaplaması."
      },
      "en-US" => {
        name: "4v4 Tactical Weapon Skins",
        desc: "4 permanent luxury finishes for Tactical Arena guns."
      }
    }
  },
  {
    product_id: "com.dogusipeksac.ourworld.luxury_garage_boat",
    ref_name: "Luxury Garage and Yacht Pack",
    usd_price: "4.99",
    review_shot: File.expand_path("store_screenshots/app_store_6.7/02_drive_and_explore.png", __dir__),
    review_note: "Permanent VIP metallic car paints + neon underglow and free Golden Yacht on Sultanbeyli Lake. Open Phone -> Stats -> VIP Store to purchase and toggle.",
    locs: {
      "tr" => {
        name: "Lüks Garaj & Yat Paketi",
        desc: "VIP araç boyaları, neon alt ışık ve ücretsiz Altın Yat."
      },
      "en-US" => {
        name: "Luxury Garage & Yacht Pack",
        desc: "VIP car paints, neon underglow & free Golden Yacht."
      }
    }
  },
  {
    product_id: "com.dogusipeksac.ourworld.vip_pet_accessories",
    ref_name: "VIP Pet Accessories Pack",
    usd_price: "1.99",
    review_shot: File.expand_path("store_screenshots/app_store_6.7/01_open_world_landmark.png", __dir__),
    review_note: "Permanent 3D Golden Crown, Gold Collar & Ruby Bowtie, Royal Doghouse roof & Golden Fetch Ball for adopted pets. Open Phone -> Stats -> VIP Store.",
    locs: {
      "tr" => {
        name: "VIP Evcil Hayvan Paketi",
        desc: "Evcil dostun için Altın Taç, Papyon ve VIP Kulübe."
      },
      "en-US" => {
        name: "VIP Pet Accessories Pack",
        desc: "3D Golden Crown, Ruby Bowtie & Royal Pet House."
      }
    }
  }
].freeze

code, existing_resp = api("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/inAppPurchasesV2?limit=50")
abort("Failed to list IAPs: #{existing_resp}") if code >= 300
by_pid = {}
(existing_resp["data"] || []).each { |x| by_pid[x.dig("attributes", "productId")] = x }

# Fetch all App Store territories so every pack is available worldwide
_, terr_resp = api("GET", "https://api.appstoreconnect.apple.com/v1/territories?limit=200")
ALL_TERRITORIES = (terr_resp["data"] || []).map { |t| { type: "territories", id: t["id"] } }
puts "[Territories] Loaded #{ALL_TERRITORIES.size} worldwide territories"

PACKS.each do |pack|
  pid = pack[:product_id]
  iap = by_pid[pid]
  if iap.nil?
    c, resp = api("POST", "https://api.appstoreconnect.apple.com/v2/inAppPurchases", {
      data: {
        type: "inAppPurchases",
        attributes: {
          name: pack[:ref_name],
          productId: pid,
          inAppPurchaseType: "NON_CONSUMABLE",
          reviewNote: pack[:review_note]
        },
        relationships: {
          app: { data: { type: "apps", id: APP_ID } }
        }
      }
    })
    if c >= 300
      warn "[ERR] Create IAP #{pid} (HTTP #{c}): #{JSON.pretty_generate(resp)}"
      next
    end
    iap = resp["data"]
    puts "[OK] Created IAP #{pid} -> id=#{iap["id"]} (HTTP #{c})"
  else
    puts "[OK] Existing IAP #{pid} -> id=#{iap["id"]} state=#{iap.dig("attributes", "state")}"
  end

  iap_id = iap["id"]

  # 1. Localizations (tr + en-US)
  _, locs_resp = api("GET", "https://api.appstoreconnect.apple.com/v2/inAppPurchases/#{iap_id}/inAppPurchaseLocalizations")
  loc_by_code = {}
  (locs_resp["data"] || []).each { |x| loc_by_code[x.dig("attributes", "locale")] = x["id"] }

  pack[:locs].each do |locale, ldata|
    if loc_by_code[locale]
      c, r = api("PATCH", "https://api.appstoreconnect.apple.com/v1/inAppPurchaseLocalizations/#{loc_by_code[locale]}", {
        data: {
          type: "inAppPurchaseLocalizations",
          id: loc_by_code[locale],
          attributes: { name: ldata[:name], description: ldata[:desc] }
        }
      })
      puts "  [Loc PATCH #{locale}] HTTP #{c}"
    else
      c, r = api("POST", "https://api.appstoreconnect.apple.com/v1/inAppPurchaseLocalizations", {
        data: {
          type: "inAppPurchaseLocalizations",
          attributes: { locale: locale, name: ldata[:name], description: ldata[:desc] },
          relationships: { inAppPurchaseV2: { data: { type: "inAppPurchases", id: iap_id } } }
        }
      })
      puts "  [Loc POST #{locale}] HTTP #{c}" + (c >= 300 ? " #{JSON.generate(r)}" : "")
    end
  end

  # 2. Availability (all worldwide territories)
  c_av, r_av = api("POST", "https://api.appstoreconnect.apple.com/v1/inAppPurchaseAvailabilities", {
    data: {
      type: "inAppPurchaseAvailabilities",
      attributes: { availableInNewTerritories: true },
      relationships: {
        inAppPurchase: { data: { type: "inAppPurchases", id: iap_id } },
        availableTerritories: { data: ALL_TERRITORIES }
      }
    }
  })
  puts "  [Availability (#{ALL_TERRITORIES.size} territories)] HTTP #{c_av}" + (c_av >= 300 ? " #{JSON.generate(r_av)}" : "")

  # 3. Find exact USA Price Point for target USD price, then query Apple's equalized TUR price
  c_pp, pp_resp = api("GET", "https://api.appstoreconnect.apple.com/v2/inAppPurchases/#{iap_id}/pricePoints?filter[territory]=USA&limit=200")
  if c_pp >= 300
    warn "  [ERR] PricePoints USA HTTP #{c_pp}: #{JSON.generate(pp_resp)}"
    next
  end
  target_pp = (pp_resp["data"] || []).find { |p| p.dig("attributes", "customerPrice") == pack[:usd_price] }
  if target_pp.nil?
    warn "  [ERR] Could not find USA pricePoint #{pack[:usd_price]}"
    next
  end
  pp_id = target_pp["id"]

  # Check Apple's official TRY equalized price
  c_eq, eq_resp = api("GET", "https://api.appstoreconnect.apple.com/v1/inAppPurchasePricePoints/#{pp_id}/equalizations?filter[territory]=TUR&limit=5")
  tur_price = eq_resp.dig("data", 0, "attributes", "customerPrice")
  puts "  [PricePoint] USA=$#{pack[:usd_price]} (id=#{pp_id}) -> Apple Equalized TUR=₺#{tur_price}"

  # Set Price Schedule (USA base -> Apple equalizes all other territories automatically!)
  c_sc, sc_resp = api("POST", "https://api.appstoreconnect.apple.com/v1/inAppPurchasePriceSchedules", {
    data: {
      type: "inAppPurchasePriceSchedules",
      relationships: {
        inAppPurchase: { data: { type: "inAppPurchases", id: iap_id } },
        baseTerritory: { data: { type: "territories", id: "USA" } },
        manualPrices: {
          data: [{ type: "inAppPurchasePrices", id: "${price1}" }]
        }
      }
    },
    included: [
      {
        type: "inAppPurchasePrices",
        id: "${price1}",
        attributes: { startDate: nil },
        relationships: {
          inAppPurchaseV2: { data: { type: "inAppPurchases", id: iap_id } },
          inAppPurchasePricePoint: { data: { type: "inAppPurchasePricePoints", id: pp_id } }
        }
      }
    ]
  })
  puts "  [PriceSchedule] HTTP #{c_sc}" + (c_sc >= 300 ? " #{JSON.generate(sc_resp)}" : "")

  # 4. Upload App Store Review Screenshot if missing (flips IAP from MISSING_METADATA -> READY_TO_SUBMIT)
  c_rs, rs_resp = api("GET", "https://api.appstoreconnect.apple.com/v2/inAppPurchases/#{iap_id}/appStoreReviewScreenshot")
  existing_rs = rs_resp["data"]
  shot_path = pack[:review_shot]
  if existing_rs.nil? && shot_path && File.exist?(shot_path)
    bytes = File.binread(shot_path)
    md5 = Digest::MD5.hexdigest(bytes)
    c_res, res_resp = api("POST", "https://api.appstoreconnect.apple.com/v1/inAppPurchaseAppStoreReviewScreenshots", {
      data: {
        type: "inAppPurchaseAppStoreReviewScreenshots",
        attributes: { fileName: File.basename(shot_path), fileSize: bytes.bytesize },
        relationships: { inAppPurchaseV2: { data: { type: "inAppPurchases", id: iap_id } } }
      }
    })
    puts "  [ReviewShot Reserve] HTTP #{c_res}" + (c_res >= 300 ? " #{JSON.generate(res_resp)}" : "")
    if c_res < 300
      rs_id = res_resp.dig("data", "id")
      (res_resp.dig("data", "attributes", "uploadOperations") || []).each do |op|
        u = URI(op["url"])
        req = Net::HTTP::Put.new(u)
        (op["requestHeaders"] || []).each { |h| req[h["name"]] = h["value"] }
        req.body = bytes.byteslice(op["offset"], op["length"])
        r_put = Net::HTTP.start(u.hostname, u.port, use_ssl: true) { |h| h.request(req) }
        abort("IAP ReviewShot PUT failed (#{r_put.code}): #{r_put.body}") if r_put.code.to_i >= 300
      end
      c_com, com_resp = api("PATCH", "https://api.appstoreconnect.apple.com/v1/inAppPurchaseAppStoreReviewScreenshots/#{rs_id}", {
        data: {
          type: "inAppPurchaseAppStoreReviewScreenshots",
          id: rs_id,
          attributes: { uploaded: true, sourceFileChecksum: md5 }
        }
      })
      puts "  [ReviewShot Commit] HTTP #{c_com}" + (c_com >= 300 ? " #{JSON.generate(com_resp)}" : "")
    end
  else
    puts "  [ReviewShot] Already present (id=#{existing_rs && existing_rs["id"]})"
  end

  _, chk = api("GET", "https://api.appstoreconnect.apple.com/v2/inAppPurchases/#{iap_id}")
  puts "  [Final State] #{pid} -> #{chk.dig("data", "attributes", "state")}"
end