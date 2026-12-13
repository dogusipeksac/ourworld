#!/usr/bin/env ruby
# frozen_string_literal: true

# Uploads complete App Store Connect metadata (tr + en-US), Categories, Review Detail,
# iPhone 6.7" & iPad 12.9"/13" screenshots, and optionally attaches a processed build
# for Our World (com.dogusipeksac.ourworld, APP_ID=6838324963).

require "jwt"
require "net/http"
require "json"
require "openssl"
require "digest"

APP_ID = ENV.fetch("ASC_APP_ID", "6838324963")
KEY_ID = ENV.fetch("ASC_KEY_ID")
ISSUER_ID = ENV.fetch("ASC_ISSUER_ID")
KEY_PATH = ENV.fetch("ASC_KEY_PATH")
VERSION_STR = ENV.fetch("IOS_MARKETING_VERSION", "1.0.23")
BUILD_NUM = ENV["IOS_BUILD_NUMBER"]
ATTACH_BUILD = ARGV.include?("--attach-build")
SKIP_SCREENSHOTS = ARGV.include?("--skip-screenshots")
SUBMIT_REVIEW = ARGV.include?("--submit-review")

PROJECT_ROOT = File.expand_path("..", __dir__)
SHOTS_ROOT = File.join(PROJECT_ROOT, "release", "store_screenshots")

KEY = OpenSSL::PKey::EC.new(File.read(KEY_PATH))

def make_token
  now = Time.now.to_i
  JWT.encode(
    { iss: ISSUER_ID, iat: now, exp: now + 600, aud: "appstoreconnect-v1" },
    KEY,
    "ES256",
    { kid: KEY_ID }
  )
end

def api_req(method, url, body = nil)
  uri = URI(url)
  cls = {
    "GET" => Net::HTTP::Get,
    "POST" => Net::HTTP::Post,
    "PATCH" => Net::HTTP::Patch,
    "DELETE" => Net::HTTP::Delete
  }[method]
  req = cls.new(uri)
  req["Authorization"] = "Bearer #{make_token}"
  req["Content-Type"] = "application/json" if body
  req.body = JSON.generate(body) if body
  res = Net::HTTP.start(uri.hostname, uri.port, use_ssl: true) { |h| h.request(req) }
  parsed = res.body && !res.body.empty? ? JSON.parse(res.body) : {}
  [res.code.to_i, parsed]
end

def check!(label, code, resp)
  if code >= 300
    warn "[ERR] #{label} (HTTP #{code}): #{JSON.pretty_generate(resp)}"
    false
  else
    puts "[OK] #{label} (HTTP #{code})"
    true
  end
end

# 1. Fetch or CREATE PREPARE_FOR_SUBMISSION App Store Version (e.g. 1.1.0 when 1.0.0 is READY_FOR_SALE)
code, vers = api_req("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/appStoreVersions?limit=5")
abort("Failed to list versions: #{vers}") if code >= 300
ver = (vers["data"] || []).find { |v| %w[PREPARE_FOR_SUBMISSION DEVELOPER_REJECTED REJECTED].include?(v.dig("attributes", "appStoreState")) }
if ver.nil?
  puts "No editable App Store version found (latest=#{vers.dig('data', 0, 'attributes', 'versionString')} #{vers.dig('data', 0, 'attributes', 'appStoreState')}). Creating new iOS version #{VERSION_STR}..."
  code, created = api_req("POST", "https://api.appstoreconnect.apple.com/v1/appStoreVersions", {
    data: {
      type: "appStoreVersions",
      attributes: {
        platform: "IOS",
        versionString: VERSION_STR,
        copyright: "2026 Doğuş İpeksaç",
        releaseType: "AFTER_APPROVAL"
      },
      relationships: {
        app: { data: { type: "apps", id: APP_ID } }
      }
    }
  })
  abort("Failed to create App Store version #{VERSION_STR}: #{JSON.pretty_generate(created)}") unless check!("Create AppStoreVersion #{VERSION_STR}", code, created)
  ver = created["data"]
end
ver_id = ver["id"]
puts "Target Version ID=#{ver_id} current=#{ver.dig('attributes', 'versionString')} state=#{ver.dig('attributes', 'appStoreState')}"

code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appStoreVersions/#{ver_id}", {
  data: {
    type: "appStoreVersions",
    id: ver_id,
    attributes: {
      versionString: VERSION_STR,
      copyright: "2026 Doğuş İpeksaç",
      releaseType: "AFTER_APPROVAL"
    }
  }
})
check!("Update AppStoreVersion (#{VERSION_STR}, copyright)", code, resp)

# 2. Update AppInfo categories & localizations (tr + en-US)
_, infos = api_req("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/appInfos?limit=5")
app_info = (infos["data"] || []).first
if app_info
  info_id = app_info["id"]
  code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appInfos/#{info_id}", {
    data: {
      type: "appInfos",
      id: info_id,
      relationships: {
        primaryCategory: { data: { type: "appCategories", id: "GAMES" } },
        primarySubcategoryOne: { data: { type: "appCategories", id: "GAMES_SIMULATION" } },
        primarySubcategoryTwo: { data: { type: "appCategories", id: "GAMES_ADVENTURE" } }
      }
    }
  })
  check!("Set App Categories (Games -> Simulation / Adventure)", code, resp)

  _, ilocs = api_req("GET", "https://api.appstoreconnect.apple.com/v1/appInfos/#{info_id}/appInfoLocalizations")
  iloc_map = {}
  (ilocs["data"] || []).each { |l| iloc_map[l.dig("attributes", "locale")] = l["id"] }

  app_info_locs = {
    "tr" => {
      name: "Bizim Dünyamız: Açık Dünya",
      subtitle: "Çiftlik, Araba, Spor & Poligon",
      privacyPolicyUrl: "https://dogusipeksac.com/privacy-policy/ourworld/"
    },
    "en-US" => {
      name: "Our World: 3D Open World Life",
      subtitle: "Farming, Driving, Sports & Sim",
      privacyPolicyUrl: "https://dogusipeksac.com/privacy-policy/ourworld/"
    },
    "en-GB" => {
      name: "Our World: 3D Sandbox City",
      subtitle: "Farm, Garage, Drift & 5 Sports",
      privacyPolicyUrl: "https://dogusipeksac.com/privacy-policy/ourworld/"
    }
  }

  app_info_locs.each do |loc, attrs|
    if iloc_map[loc]
      code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appInfoLocalizations/#{iloc_map[loc]}", {
        data: { type: "appInfoLocalizations", id: iloc_map[loc], attributes: attrs }
      })
      check!("Update AppInfoLocalization (#{loc})", code, resp)
    else
      code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/appInfoLocalizations", {
        data: {
          type: "appInfoLocalizations",
          attributes: attrs.merge(locale: loc),
          relationships: { appInfo: { data: { type: "appInfos", id: info_id } } }
        }
      })
      check!("Create AppInfoLocalization (#{loc})", code, resp)
    end
  end

  # 2b. Sync Age Rating Declaration accurately (target-only shooting range + stylized zero-blood melee)
  _, ard_get = api_req("GET", "https://api.appstoreconnect.apple.com/v1/appInfos/#{info_id}/ageRatingDeclaration")
  ard_id = ard_get.dig("data", "id")
  if ard_id
    code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/ageRatingDeclarations/#{ard_id}", {
      data: {
        type: "ageRatingDeclarations",
        id: ard_id,
        attributes: {
          advertising: false,
          ageAssurance: false,
          alcoholTobaccoOrDrugUseOrReferences: "NONE",
          contests: "NONE",
          datingAndRelationships: false,
          gambling: false,
          gamblingSimulated: "NONE",
          gunsOrOtherWeapons: "INFREQUENT_OR_MILD",
          healthOrWellnessTopics: false,
          horrorOrFearThemes: "NONE",
          lootBox: false,
          matureOrSuggestiveThemes: "NONE",
          medicalOrTreatmentInformation: "NONE",
          messagingAndChat: false,
          parentalControls: false,
          profanityOrCrudeHumor: "NONE",
          sexualContentGraphicAndNudity: "NONE",
          sexualContentOrNudity: "NONE",
          sharedLocation: false,
          socialMedia: false,
          unrestrictedWebAccess: false,
          userGeneratedContent: false,
          violenceCartoonOrFantasy: "INFREQUENT_OR_MILD",
          violenceRealistic: "NONE",
          violenceRealisticProlongedGraphicOrSadistic: "NONE",
          ageRatingOverrideV2: "NONE",
          koreaAgeRatingOverride: "NONE"
        }
      }
    })
    check!("Update AgeRatingDeclaration (Mild Target Weapons & Cartoon Action)", code, resp)
  end
end

# 2c. Sync App Store Accessibility Nutrition Labels (iPhone & iPad — Dark Interface by default)
_, acc_get = api_req("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/accessibilityDeclarations")
acc_map = {}
(acc_get["data"] || []).each { |a| acc_map[a.dig("attributes", "deviceFamily")] = a["id"] }
acc_attrs = {
  supportsVoiceover: false,
  supportsVoiceControl: false,
  supportsLargerText: false,
  supportsSufficientContrast: false,
  supportsDarkInterface: true,
  supportsDifferentiateWithoutColorAlone: false,
  supportsReducedMotion: false,
  supportsCaptions: false,
  supportsAudioDescriptions: false
}
%w[IPHONE IPAD].each do |family|
  acc_id = acc_map[family]
  if acc_id
    code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/accessibilityDeclarations/#{acc_id}", {
      data: { type: "accessibilityDeclarations", id: acc_id, attributes: acc_attrs }
    })
    check!("Update AccessibilityDeclaration (#{family})", code, resp)
  else
    code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/accessibilityDeclarations", {
      data: {
        type: "accessibilityDeclarations",
        attributes: acc_attrs.merge(deviceFamily: family),
        relationships: { app: { data: { type: "apps", id: APP_ID } } }
      }
    })
    check!("Create AccessibilityDeclaration (#{family})", code, resp)
  end
end

# 3. Update Version Localizations (tr + en-US)
_, vlocs = api_req("GET", "https://api.appstoreconnect.apple.com/v1/appStoreVersions/#{ver_id}/appStoreVersionLocalizations")
vloc_map = {}
(vlocs["data"] || []).each { |l| vloc_map[l.dig("attributes", "locale")] = l["id"] }

desc_tr = <<~TEXT.strip
  Bizim Dünyamız (Our World), oyuncuların fikirleriyle birlikte büyüyen, capcanlı bir 3D açık dünya yaşam, çiftlik, oto tamir, sürüş, spor ve 4v4 taktik arena oyunudur!

  Hamidiye Mahallesi'nin samimi sokaklarından Aydos Yeşil Vadi Çiftliği'ne, Sultanbeyli Göleti'ne ve 4v4 Taktik Arena'ya uzanan özgür dünyaya adım at. Yaya olarak mahalleni gez, tarlanı ekip biç, kendi dükkanını işlet, villa satın al, oto tamirhanende araçları modifiye et, gölette sürat teknesiyle açıl, evcil köpek/kedi sahiplen ve 5 farklı sporda maça çık!

  ÖNE ÇIKAN ÖZELLİKLER:
  • Geniş Yaşayan 3D Açık Dünya: 8 ana cadde, 5 katlı Hamidiye Atlas AVM, çalışan 4 istasyonlu M5 Metro, para üstü vermeli İstanbul Dolmuş hattı, dinamik sokak olayları, trafik devriyesi, gece yarışları & drift.
  • CS:GO Hissiyatlı 4v4 Taktik Arena (FPS & TPS): Eldivenli 1. şahıs eller, 3 aşamalı şarjör & silah inceleme animasyonları, öğrenilebilir sprey kontrolü, dinamik nişangah, 6 silah, C4 kurma/çözme, sis/flaş/HE bombaları ve akıllı botlar.
  • 5 Canlı Spor Mini Oyunu: Akıcı koşu ve şut animasyonlarıyla 2v2 Basketbol, 3v3 Halı Saha Futbolu, 2v2 Voleybol, 1v1 Tenis ve 50m Yüzme & Tramplen Dalışı.
  • Kendi İşletmen, Villa Emlak, Tarım & Oto Tamir: Kafe, Dönerci ve Oto Yıkama aç; Gölet Evi, Rezidans ve Aydos Villası satın al; Aydos Çiftliği'nde üretim yap; No:73 Garaj'da aracını boya, turbo ve nitro tak.
  • Evcil Hayvan & Komşu Dostlukları: Arabana binip top getiren köpek/kedi sahiplen; komşularla arkadaş ol ve 4v4 takımına davet et; bulut yedeğiyle kaydını güvende tut.
  • Reklamsız & Çevrimdışı Oynanabilir: Sıfır zorunlu reklam; oynanış dengesini bozmayan isteğe bağlı kalıcı VIP kozmetik paketleri (4v4 Silah Skinleri, Lüks Garaj & Altın Yat, VIP Evcil Hayvan Aksesuarları).
TEXT

desc_en = <<~TEXT.strip
  Our World is a vibrant, living 3D open-world life, farming, auto-repair, driving, sports, and 4v4 tactical arena game built to grow together with its community!

  Explore a sprawling handcrafted neighborhood stretching from 8 bustling avenues and 5-level Atlas Mall to Aydos Farm Valley, Sultanbeyli Lake, and the 4v4 Tactical Arena. Run your own shops, own luxury villas, race at midnight, cruise the lake by speedboat, adopt a pet companion, and jump into 5 playable sports anytime!

  KEY FEATURES:
  • Living 3D Open World: 8 avenues, Atlas Mall, working 4-station M5 Metro, Istanbul Dolmuş driver shifts, 6 dynamic street events, traffic patrols, midnight races & drift attacks.
  • CS:GO-Style 4v4 Tactical Arena (FPS & TPS): Gloved 1st-person hands, 3-stage tactical reloads & weapon inspect, first-shot accuracy, learnable spray patterns, dynamic enemy crosshair, 6 weapons, C4 plant/defuse, utility grenades & smart crouch-peeking bots.
  • 5 Live Sport Mini-Games: Smooth footwork & animations across 2v2 Basketball, 3v3 Football, 2v2 Volleyball, 1v1 Tennis, and 50m Swimming & Acrobatic Diving.
  • Businesses, Villas, Farming & Auto Garage: Run a Cafe, Döner Shop & Car Wash; own & rent out 3 homes/villas; farm & craft goods; repair & tune cars on a hydraulic lift.
  • Pet Companion, Neighbor Squads & Cloud Backup: Adopt a Dog or Cat that rides in your car & plays fetch, invite friends to your 4v4 squad, and back up progress with a recovery code.
  • Ad-Free & Offline Playable: Zero forced ads, plus optional permanent VIP cosmetic packs (4v4 Tactical Weapon Skins, Luxury Garage & Golden Yacht, VIP Pet Accessories) with zero pay-to-win.
TEXT

whats_new_tr = <<~WN.strip
  • Kritik Düzeltmeler: Atlas AVM önündeki Vale işi/masası yeniden aktif edildi; spor arenalarında (futbol, basketbol, voleybol, tenis, yüzme, 4v4 arena) kaybolan koşma ve yönlendirme (joystick) kontrolleri geri getirildi.
  • Atlas AVM 2.0: Gerçekçi iç mimari, 3D soyunma kabini ve 360° aynada kıyafet deneme/satın alma, en üst katta panoramik yemek terası (sipariş ver, tepsini al, masaya oturup ye!), genişletilmiş ön+arka otopark ve rampayla inilen B1 kapalı yeraltı otoparkı + asansör bağlantısı.
  • Canlı Ulaşım & Oto Galeri: 1. şahıs kokpitli 131S İETT otobüs simülatörü (yolcu binişi ve İstanbulkart sesi), şehirde canlı dolaşan Sarı İstanbul Taksisi (binip şoför ol!), 360° incelemeli ve kaza cezalı test sürüşlü 3D Oto Galeri.
  • Balıkçı Dükkanı, Derin Gölet & 2 Katlı Evler: Gölette tuttuğun balıkları Sultanbeyli Balıkçısı'na teslim et, NPC müşteriler aldıkça +%35 kârla kazan! 3.5 m derin gölet, sualtı balıkları ve 2 katlı girilebilir evler eklendi.
  • 4v4 Arena 2.0 & Polis: Büyütülen PBR dokulu 4v4 haritası, aktif ilerleyen botlar, elde silah skinleri, duvar arkası ateş engeli ve tam üniformalı görünür polis memurları.
  • Kapsamlı Harita & 60 FPS Düzeltmeleri: Yol/otopark/garaj engelleri temizlendi; havada oturan NPC'ler, banklar, ATM yönleri, tabelalar, iç içe NPC'ler, ses cinsiyeti, hayvan yönleri ve yüksek gerilim direği collider'ları düzeltildi.
WN

whats_new_en = <<~WN.strip
  • Critical Fixes: Restored the Atlas Mall Valet desk & parking job; restored missing sprint and movement joystick controls across all sports arenas (football, basketball, volleyball, tennis, swimming, 4v4 arena).
  • Atlas Mall 2.0: Realistic interior, 3D fitting room with 360° mirror try-on, rooftop food court (order, grab your tray & dine at a table), expanded open parking + B1 underground garage with ramp & elevator.
  • Live Transit & Dealership: 1st-person 131S city bus simulator with boarding passengers, live Yellow Istanbul Taxi you can drive, and 3D Car Dealership with 360° inspection & test drives.
  • Fishmonger Shop, Deeper Lake & 2-Story Houses: Deliver your lake catch to the Fishmonger counter and earn +35% profit as NPCs buy it; deeper 3.5m lake with underwater fish & walkable 2-story houses.
  • 4v4 Arena 2.0 & Police: Expanded PBR 4v4 arena, actively advancing/flanking bots, visible weapon skins in hand, anti-wallbang fix, and full-uniform visible police officers.
  • Major Map & 60 FPS Fixes: Cleared road, parking & garage obstacles; fixed floating NPCs, benches, ATM orientation, signs, overlapping NPCs, voice genders, animal facing & pylon colliders.
WN

version_locs = {
  "tr" => {
    whatsNew: whats_new_tr,
    promotionalText: "YENİ Kartografik Harita & GPS, 131S İETT Otobüsü, Mahalle Çeteleri ve Masa Tenisi — oyuncuların istekleriyle büyüyen reklamsız açık dünya!",
    description: desc_tr,
    keywords: "sürüş,otobüs,harita,tenis,futbol,basketbol,çete,simülasyon,şehir,mahalle,çevrimdışı,offline",
    supportUrl: "https://dogusipeksac.com",
    marketingUrl: "https://dogusipeksac.com"
  },
  "en-US" => {
    whatsNew: whats_new_en,
    promotionalText: "NEW Dark Cartographic Map & GPS, 131S City Bus, Neighborhood Gang Turfs & Park Table Tennis — ad-free open world!",
    description: desc_en,
    keywords: "sandbox,bus,city,gang,pingpong,garage,car,fishing,tennis,football,basketball,town,offline",
    supportUrl: "https://dogusipeksac.com",
    marketingUrl: "https://dogusipeksac.com"
  },
  "en-GB" => {
    whatsNew: whats_new_en,
    promotionalText: "NEW Dark Cartographic Map & GPS, 131S City Bus, Neighborhood Gang Turfs & Park Table Tennis — ad-free open world!",
    description: desc_en,
    keywords: "istanbul,bus,metro,taxi,pizza,soccer,diving,pingpong,crops,market,decor,story,rpg,quest",
    supportUrl: "https://dogusipeksac.com",
    marketingUrl: "https://dogusipeksac.com"
  }
}

version_locs.each do |loc, attrs|
  if vloc_map[loc]
    code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appStoreVersionLocalizations/#{vloc_map[loc]}", {
      data: { type: "appStoreVersionLocalizations", id: vloc_map[loc], attributes: attrs }
    })
    check!("Update VersionLocalization (#{loc})", code, resp)
  else
    code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/appStoreVersionLocalizations", {
      data: {
        type: "appStoreVersionLocalizations",
        attributes: attrs.merge(locale: loc),
        relationships: { appStoreVersion: { data: { type: "appStoreVersions", id: ver_id } } }
      }
    })
    if check!("Create VersionLocalization (#{loc})", code, resp)
      vloc_map[loc] = resp.dig("data", "id")
    end
  end
end

# 4. Update App Store Review Detail
review_notes = <<~NOTES.strip
  Our World (Bizim Dünyamız) is an offline-playable, ad-free 3D open-world neighborhood life, farming, auto-repair, driving, sports, and 4v4 tactical arena game. No account or login is required.

  How to review:
  1. Launch the app and tap "Mahalleye Gir / Enter Neighborhood" from the live 3D Main Menu.
  2. Walk/drive freely, play Basketball, Football, Volleyball, Tennis, Swimming/Diving, or enter the walled 4v4 Tactical Arena (cartoon/fantasy closed-arena bot match with zero open-world targeting).
  3. How to test the 3 new optional Non-Consumable In-App Purchases (purely cosmetic/luxury):
     - Open Phone (bottom-left) -> Stats tab -> tap "★ VIP Mağaza / ★ VIP Store" (also accessible from the top-right "Şehir / Hub" button -> "★ VIP Mağaza", or inside 4v4 Tactical Arena Buy Menu -> "★ VIP Silah Skinleri").
     - The 3 Non-Consumable products are:
       (a) com.dogusipeksac.ourworld.tactical_weapon_skins (4 luxury weapon finishes for 4v4 Tactical Arena)
       (b) com.dogusipeksac.ourworld.luxury_garage_boat (3 VIP metallic car finishes + neon underglow + free Golden Yacht on Sultanbeyli Lake)
       (c) com.dogusipeksac.ourworld.vip_pet_accessories (3D Golden Crown, Gold Collar & Bowtie, Royal Doghouse roof & Golden Fetch Ball for adopted pets)
     - A "Satın Alımları Geri Yükle / Restore Purchases" button is permanently available in the bottom-right of the VIP Store panel.
  4. No ads, no user accounts, no direct user-to-user messaging. Firebase Crashlytics & anonymous Cloud Backup recovery code only; no IDFA or cross-app tracking.
NOTES

_, rev_get = api_req("GET", "https://api.appstoreconnect.apple.com/v1/appStoreVersions/#{ver_id}/appStoreReviewDetail")
rev_id = rev_get.dig("data", "id")
rev_attrs = {
  contactFirstName: ENV.fetch("ASC_REVIEW_FIRST_NAME", "Doğuş"),
  contactLastName: ENV.fetch("ASC_REVIEW_LAST_NAME", "İpeksaç"),
  contactEmail: ENV.fetch("ASC_REVIEW_EMAIL", "contact@dogusipeksac.com"),
  demoAccountRequired: false,
  notes: review_notes
}
rev_attrs[:contactPhone] = ENV["ASC_REVIEW_PHONE"] if ENV["ASC_REVIEW_PHONE"] && !ENV["ASC_REVIEW_PHONE"].empty?
if rev_id
  code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appStoreReviewDetails/#{rev_id}", {
    data: { type: "appStoreReviewDetails", id: rev_id, attributes: rev_attrs }
  })
  check!("Update AppStoreReviewDetail", code, resp)
else
  code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/appStoreReviewDetails", {
    data: {
      type: "appStoreReviewDetails",
      attributes: rev_attrs,
      relationships: { appStoreVersion: { data: { type: "appStoreVersions", id: ver_id } } }
    }
  })
  check!("Create AppStoreReviewDetail", code, resp)
end

# 4b. Fill TestFlight Beta App Review Detail & Beta Localizations (tr + en-US)
_, beta_rev = api_req("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/betaAppReviewDetail")
beta_rev_id = beta_rev.dig("data", "id")
if beta_rev_id
  code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/betaAppReviewDetails/#{beta_rev_id}", {
    data: { type: "betaAppReviewDetails", id: beta_rev_id, attributes: rev_attrs }
  })
  check!("Update BetaAppReviewDetail", code, resp)
end

_, blocs = api_req("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/betaAppLocalizations")
bloc_map = {}
(blocs["data"] || []).each { |l| bloc_map[l.dig("attributes", "locale")] = l["id"] }
beta_email = ENV.fetch("ASC_REVIEW_EMAIL", "contact@dogusipeksac.com")
beta_locs = {
  "tr" => {
    description: "Bizim Dünyamız (Our World) v1.0.0: 32 hikâye görevi, 10 Türkçe & 6 İngilizce seslendirme, Aydos Çiftliği, No:73 Oto Tamir, Gölet Balıkçılığı, 5 canlı spor, 4 modlu Aydos Atış Poligonu ve yenilenmiş arayüz.",
    feedbackEmail: beta_email,
    marketingUrl: "https://dogusipeksac.com",
    privacyPolicyUrl: "https://dogusipeksac.com/privacy-policy/ourworld/"
  },
  "en-US" => {
    description: "Our World v1.0.0: 32 story missions, 6 English & 10 Turkish voices, Aydos Farm, No:73 Auto Garage, Lake Fishing, 5 live sports, 4-mode Aydos Shooting Range, and redesigned modal UI.",
    feedbackEmail: beta_email,
    marketingUrl: "https://dogusipeksac.com",
    privacyPolicyUrl: "https://dogusipeksac.com/privacy-policy/ourworld/"
  }
}
beta_locs.each do |loc, attrs|
  if bloc_map[loc]
    code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/betaAppLocalizations/#{bloc_map[loc]}", {
      data: { type: "betaAppLocalizations", id: bloc_map[loc], attributes: attrs }
    })
    check!("Update BetaAppLocalization (#{loc})", code, resp)
  else
    code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/betaAppLocalizations", {
      data: {
        type: "betaAppLocalizations",
        attributes: attrs.merge(locale: loc),
        relationships: { app: { data: { type: "apps", id: APP_ID } } }
      }
    })
    check!("Create BetaAppLocalization (#{loc})", code, resp)
  end
end

# 5. Upload Screenshots for both tr and en-US (iPhone 6.7", iPhone 6.5" & iPad 12.9"/13")
def upload_screenshot_set(vloc_id, display_type, files)
  return if files.empty?
  _, sets = api_req("GET", "https://api.appstoreconnect.apple.com/v1/appStoreVersionLocalizations/#{vloc_id}/appScreenshotSets")
  set = (sets["data"] || []).find { |s| s.dig("attributes", "screenshotDisplayType") == display_type }
  if set
    set_id = set["id"]
    # Clear existing screenshots in this set so order & count are exact
    _, existing = api_req("GET", "https://api.appstoreconnect.apple.com/v1/appScreenshotSets/#{set_id}/appScreenshots")
    (existing["data"] || []).each do |sh|
      api_req("DELETE", "https://api.appstoreconnect.apple.com/v1/appScreenshots/#{sh['id']}")
    end
  else
    code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/appScreenshotSets", {
      data: {
        type: "appScreenshotSets",
        attributes: { screenshotDisplayType: display_type },
        relationships: {
          appStoreVersionLocalization: { data: { type: "appStoreVersionLocalizations", id: vloc_id } }
        }
      }
    })
    return unless check!("Create screenshot set #{display_type}", code, resp)
    set_id = resp.dig("data", "id")
  end

  files.each do |path|
    data = File.binread(path)
    md5 = Digest::MD5.hexdigest(data)
    code, resp = api_req("POST", "https://api.appstoreconnect.apple.com/v1/appScreenshots", {
      data: {
        type: "appScreenshots",
        attributes: { fileName: File.basename(path), fileSize: data.bytesize },
        relationships: { appScreenshotSet: { data: { type: "appScreenshotSets", id: set_id } } }
      }
    })
    next unless check!("Reserve #{display_type}/#{File.basename(path)}", code, resp)
    shot_id = resp.dig("data", "id")
    ops = resp.dig("data", "attributes", "uploadOperations") || []
    ops.each do |op|
      uri = URI(op["url"])
      req = Net::HTTP::Put.new(uri)
      (op["requestHeaders"] || []).each { |h| req[h["name"]] = h["value"] }
      req.body = data.byteslice(op["offset"], op["length"])
      res = Net::HTTP.start(uri.hostname, uri.port, use_ssl: true) { |h| h.request(req) }
      abort("Screenshot PUT failed (#{res.code}): #{res.body}") if res.code.to_i >= 300
    end
    code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appScreenshots/#{shot_id}", {
      data: {
        type: "appScreenshots",
        id: shot_id,
        attributes: { uploaded: true, sourceFileChecksum: md5 }
      }
    })
    check!("Commit #{display_type}/#{File.basename(path)}", code, resp)
  end
end

unless SKIP_SCREENSHOTS
  {
    "tr" => SHOTS_ROOT,
    "en-US" => File.join(SHOTS_ROOT, "en-US"),
    "en-GB" => File.join(SHOTS_ROOT, "en-US")
  }.each do |loc, dir_root|
    vloc_id = vloc_map[loc]
    next unless vloc_id
    iphone67_files = Dir.glob(File.join(dir_root, "app_store_6.7", "*.png")).sort
    iphone65_files = Dir.glob(File.join(dir_root, "app_store_6.5", "*.png")).sort
    ipad_files     = Dir.glob(File.join(dir_root, "app_store_ipad_12.9", "*.png")).sort
    puts "=== Uploading screenshots for #{loc}: iPhone67=#{iphone67_files.length}, iPhone65=#{iphone65_files.length}, iPad=#{ipad_files.length} ==="
    upload_screenshot_set(vloc_id, "APP_IPHONE_67", iphone67_files)
    upload_screenshot_set(vloc_id, "APP_IPHONE_65", iphone65_files)
    upload_screenshot_set(vloc_id, "APP_IPAD_PRO_3GEN_129", ipad_files)
  end
end

# 6. Optionally attach processed build to App Store Version
if ATTACH_BUILD
  puts "Polling App Store Connect for processed build (version=#{BUILD_NUM || 'latest'})..."
  build_id = nil
  40.times do |i|
    _, bresp = api_req("GET", "https://api.appstoreconnect.apple.com/v1/builds?filter[app]=#{APP_ID}&sort=-uploadedDate&limit=5")
    b = (bresp["data"] || []).find do |item|
      st = item.dig("attributes", "processingState")
      ver_match = BUILD_NUM.nil? || BUILD_NUM.empty? || item.dig("attributes", "version") == BUILD_NUM
      ver_match && st == "VALID"
    end
    if b
      build_id = b["id"]
      puts "Found VALID build id=#{build_id} version=#{b.dig('attributes', 'version')}"
      break
    end
    first_st = bresp.dig("data", 0, "attributes", "processingState")
    puts "  Wait #{i + 1}/40: latest build state=#{first_st || 'NONE'}"
    sleep 15
  end
  if build_id
    code, resp = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/appStoreVersions/#{ver_id}/relationships/build", {
      data: { type: "builds", id: build_id }
    })
    check!("Attach build #{build_id} to version #{VERSION_STR}", code, resp)

    # Also update TestFlight "What to Test" notes for this build (tr + en-US)
    _, bbl = api_req("GET", "https://api.appstoreconnect.apple.com/v1/builds/#{build_id}/betaBuildLocalizations")
    bbl_map = {}
    (bbl["data"] || []).each { |l| bbl_map[l.dig("attributes", "locale")] = l["id"] }
    what_to_test = {
      "tr" => "v#{VERSION_STR} Build #{BUILD_NUM || '18'}: CS:GO hissiyatlı 4v4 Taktik Arena (1. şahıs eller, 3 aşamalı şarjör, silah inceleme F, sprey kontrolü, dinamik nişangah), ayak kaymasız spor koşu animasyonları, 3 kalıcı VIP Kozmetik & Lüks IAP paketi (Restore destekli) ve Bulut Kayıt Yedeği!",
      "en-US" => "v#{VERSION_STR} Build #{BUILD_NUM || '18'}: CS:GO-style 4v4 Tactical Arena (gloved FPS hands, 3-stage reload, weapon inspect F, spray control, dynamic crosshair), reworked sport running animations, 3 permanent VIP Cosmetic & Luxury IAP packs (with Restore Purchases) & Cloud Save Backup!"
    }
    what_to_test.each do |loc, text|
      if bbl_map[loc]
        c2, r2 = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/betaBuildLocalizations/#{bbl_map[loc]}", {
          data: { type: "betaBuildLocalizations", id: bbl_map[loc], attributes: { whatsNew: text } }
        })
        check!("Update BetaBuildLocalization (#{loc})", c2, r2)
      else
        c2, r2 = api_req("POST", "https://api.appstoreconnect.apple.com/v1/betaBuildLocalizations", {
          data: {
            type: "betaBuildLocalizations",
            attributes: { locale: loc, whatsNew: text },
            relationships: { build: { data: { type: "builds", id: build_id } } }
          }
        })
        check!("Create BetaBuildLocalization (#{loc})", c2, r2)
      end
    end

    if SUBMIT_REVIEW
      puts "Submitting version #{VERSION_STR} (id=#{ver_id}) to App Store Review (Production)..."
      c_sub, r_sub = api_req("POST", "https://api.appstoreconnect.apple.com/v1/reviewSubmissions", {
        data: {
          type: "reviewSubmissions",
          attributes: { platform: "IOS" },
          relationships: { app: { data: { type: "apps", id: APP_ID } } }
        }
      })
      if check!("Create ReviewSubmission", c_sub, r_sub)
        sub_id = r_sub.dig("data", "id")
        c_item, r_item = api_req("POST", "https://api.appstoreconnect.apple.com/v1/reviewSubmissionItems", {
          data: {
            type: "reviewSubmissionItems",
            relationships: {
              reviewSubmission: { data: { type: "reviewSubmissions", id: sub_id } },
              appStoreVersion: { data: { type: "appStoreVersions", id: ver_id } }
            }
          }
        })
        if check!("Add AppStoreVersion to ReviewSubmission", c_item, r_item)
          # Also submit all READY_TO_SUBMIT Non-Consumable IAPs alongside this App Store version
          _, iap_list = api_req("GET", "https://api.appstoreconnect.apple.com/v1/apps/#{APP_ID}/inAppPurchasesV2?limit=50")
          (iap_list["data"] || []).each do |iap|
            iap_id = iap["id"]
            iap_pid = iap.dig("attributes", "productId")
            iap_state = iap.dig("attributes", "state")
            if iap_state == "READY_TO_SUBMIT"
              c_isub, r_isub = api_req("POST", "https://api.appstoreconnect.apple.com/v1/inAppPurchaseSubmissions", {
                data: {
                  type: "inAppPurchaseSubmissions",
                  relationships: {
                    inAppPurchaseV2: { data: { type: "inAppPurchases", id: iap_id } }
                  }
                }
              })
              check!("Submit IAP #{iap_pid} (#{iap_id}) with v#{VERSION_STR}", c_isub, r_isub)
            else
              puts "[IAP] #{iap_pid} (#{iap_id}) state=#{iap_state}"
            end
          end

          c_fin, r_fin = api_req("PATCH", "https://api.appstoreconnect.apple.com/v1/reviewSubmissions/#{sub_id}", {
            data: { type: "reviewSubmissions", id: sub_id, attributes: { submitted: true } }
          })
          check!("Submit ReviewSubmission #{sub_id} to Apple App Review!", c_fin, r_fin)
        end
      end
    end
  else
    warn "Build not VALID yet — it is still processing in App Store Connect; attach once processing completes."
  end
end

puts "=== App Store Connect sync complete! ==="
