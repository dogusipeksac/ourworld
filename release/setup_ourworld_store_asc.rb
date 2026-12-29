#!/usr/bin/env ruby
# encoding: utf-8
# frozen_string_literal: true

# Creates or completes all 26 active IAP products of docs/IAP_PRODUCTS.md (10 Non-Consumable simulation specials +
# 8 Non-Consumable 3D luxury outfits + 3 Consumable game money packs + 5 Consumable developer support tiers) on App Store Connect:
# texts (tr, en-US), worldwide availability, Turkish base price, review picture. Safe to run again. Submits nothing for review.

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

HOST = "https://api.appstoreconnect.apple.com"
SHOT = File.expand_path("store_screenshots/iap_review_store.png", __dir__)
SHOT_OUTFITS = File.expand_path("store_screenshots/iap_review_outfits.png", __dir__)
NOTE = "Open the Main Menu and tap Store (or open Barber & Style Studio / Moda Kıyısı Boutique / any simulation panel). The Sim Specials tab sells 10 permanent Non-Consumable upgrades, the Outfits tab sells 8 permanent 3D cosmetic outfits (restorable via Restore Purchases), Game Money adds in-game currency, and Support items are optional thank-you tips."

rows = File.readlines(File.expand_path("../Docs/IAP_PRODUCTS.md", __dir__), encoding: "utf-8").select { |l| l.start_with?("|") }.map { |l| l.split("|").map(&:strip)[1..] }
product_rows = rows.select { |r| r[0].start_with?("`com.") }
prices = product_rows.to_h { |r| [r[0].delete("`"), r[1][/\d+/].to_f] }
types = product_rows.to_h { |r| [r[0].delete("`"), r[2].to_s.downcase.include?("non") ? "NON_CONSUMABLE" : "CONSUMABLE"] }
texts = rows.to_h { |r| [r[0], r] }
abort("Expected 26 products, read #{prices.size}") unless prices.size == 26

def must(what, result)
  c, r = result
  abort("[ERR] #{what} HTTP #{c}: #{JSON.generate(r["errors"] || r)}") if c >= 300
  r
end

def rel(type, id) = { data: { type: type, id: id } }

have = must("list", api("GET", "#{HOST}/v1/apps/#{APP_ID}/inAppPurchasesV2?limit=200"))["data"].to_h { |x| [x["attributes"]["productId"], x["id"]] }
lands = must("territories", api("GET", "#{HOST}/v1/territories?limit=200"))["data"].map { |t| { type: "territories", id: t["id"] } }

prices.each do |pid, price|
  t = texts.fetch(pid.split(".").last)
  iap_type = types.fetch(pid, "CONSUMABLE")
  id = have[pid]
  id ||= must("create #{pid}", api("POST", "#{HOST}/v2/inAppPurchases", { data: { type: "inAppPurchases",
    attributes: { name: t[3], productId: pid, inAppPurchaseType: iap_type, reviewNote: NOTE }, relationships: { app: rel("apps", APP_ID) } } }))["data"]["id"]

  done = must("texts", api("GET", "#{HOST}/v2/inAppPurchases/#{id}/inAppPurchaseLocalizations"))["data"].map { |x| x["attributes"]["locale"] }
  { "tr" => t[1, 2], "en-US" => t[3, 2] }.each do |locale, (name, desc)|
    next if done.include?(locale)
    must("text #{locale}", api("POST", "#{HOST}/v1/inAppPurchaseLocalizations", { data: { type: "inAppPurchaseLocalizations",
      attributes: { locale: locale, name: name, description: desc }, relationships: { inAppPurchaseV2: rel("inAppPurchases", id) } } }))
  end

  must("availability", api("POST", "#{HOST}/v1/inAppPurchaseAvailabilities", { data: { type: "inAppPurchaseAvailabilities", attributes: { availableInNewTerritories: true },
    relationships: { inAppPurchase: rel("inAppPurchases", id), availableTerritories: { data: lands } } } }))

  # Turkey is the base, Apple works out the other countries from it.
  url = "#{HOST}/v2/inAppPurchases/#{id}/pricePoints?filter[territory]=TUR&limit=8000"
  point = nil
  while url && point.nil?
    r = must("price points", api("GET", url))
    point = r["data"].find { |x| x["attributes"]["customerPrice"].to_f == price }
    url = r.dig("links", "next")
  end
  abort("[ERR] no price point #{price} for #{pid}") if point.nil?
  must("price", api("POST", "#{HOST}/v1/inAppPurchasePriceSchedules", {
    data: { type: "inAppPurchasePriceSchedules", relationships: { inAppPurchase: rel("inAppPurchases", id), baseTerritory: rel("territories", "TUR"), manualPrices: { data: [{ type: "inAppPurchasePrices", id: "${p}" }] } } },
    included: [{ type: "inAppPurchasePrices", id: "${p}", attributes: { startDate: nil }, relationships: { inAppPurchaseV2: rel("inAppPurchases", id), inAppPurchasePricePoint: rel("inAppPurchasePricePoints", point["id"]) } }]
  }))

  _, shot = api("GET", "#{HOST}/v2/inAppPurchases/#{id}/appStoreReviewScreenshot")
  if shot["data"].nil?
    shot_file = (pid.include?(".outfit_") && File.exist?(SHOT_OUTFITS)) ? SHOT_OUTFITS : SHOT
    bytes = File.binread(shot_file)
    r = must("picture", api("POST", "#{HOST}/v1/inAppPurchaseAppStoreReviewScreenshots", { data: { type: "inAppPurchaseAppStoreReviewScreenshots",
      attributes: { fileName: File.basename(shot_file), fileSize: bytes.bytesize }, relationships: { inAppPurchaseV2: rel("inAppPurchases", id) } } }))["data"]
    r["attributes"]["uploadOperations"].each do |op|
      u = URI(op["url"])
      req = Net::HTTP::Put.new(u)
      op["requestHeaders"].each { |h| req[h["name"]] = h["value"] }
      req.body = bytes.byteslice(op["offset"], op["length"])
      put = Net::HTTP.start(u.hostname, u.port, use_ssl: true) { |h| h.request(req) }
      abort("[ERR] picture upload HTTP #{put.code}") if put.code.to_i >= 300
    end
    must("picture commit", api("PATCH", "#{HOST}/v1/inAppPurchaseAppStoreReviewScreenshots/#{r["id"]}", { data: { type: "inAppPurchaseAppStoreReviewScreenshots", id: r["id"],
      attributes: { uploaded: true, sourceFileChecksum: Digest::MD5.hexdigest(bytes) } } }))
  end
  puts "[OK] #{pid} (#{iap_type}) ₺#{price} id=#{id}"
end
