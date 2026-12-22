#!/usr/bin/env ruby
# frozen_string_literal: true
# Puts the App Store "Header" and "Search Results" creative (made by
# release/store_screenshots/generate_header_assets.py) on the editable App Store version.
# Needs ASC_KEY_ID, ASC_ISSUER_ID and ASC_KEY_PATH in the environment. --status only lists what is there.
require "jwt"
require "net/http"
require "json"
require "openssl"

APP_ID = "6838324963"
API = "https://api.appstoreconnect.apple.com"
ROOT = File.join(__dir__, "store_screenshots", "app_store_header")
TYPES = %w[PRODUCT_PAGE_HEADER_ASSET APP_STORE_SEARCH_RESULTS_ASSET].freeze
KEY = OpenSSL::PKey::EC.new(File.read(File.expand_path(ENV.fetch("ASC_KEY_PATH"))))

def api(method, path, body = nil)
  now = Time.now.to_i
  token = JWT.encode({ iss: ENV.fetch("ASC_ISSUER_ID"), iat: now, exp: now + 900, aud: "appstoreconnect-v1" }, KEY, "ES256", { kid: ENV.fetch("ASC_KEY_ID") })
  uri = URI(path.start_with?("http") ? path : API + path)
  req = Net::HTTP.const_get(method.capitalize).new(uri)
  req["Authorization"] = "Bearer #{token}"
  if body
    req["Content-Type"] = "application/json"
    req.body = JSON.generate(body)
  end
  res = Net::HTTP.start(uri.hostname, uri.port, use_ssl: true) { |h| h.request(req) }
  [res.code.to_i, res.body.to_s.empty? ? {} : JSON.parse(res.body)]
end

def ok!(label, code, resp)
  abort("[ERR] #{label} #{code}: #{(resp['errors'] || []).map { |e| e['detail'] }.join(' | ')}") if code >= 300
  resp
end

def placements(loc_id)
  code, resp = api("GET", "/v1/appStoreVersionLocalizations/#{loc_id}/placements?include=image&limit=50")
  ok!("list placements", code, resp)
  names = (resp["included"] || []).to_h { |i| [i["id"], i["attributes"]] }
  resp["data"].select { |p| TYPES.include?(p.dig("attributes", "placementType")) }.map do |p|
    { id: p["id"], type: p.dig("attributes", "placementType"), state: p.dig("attributes", "state"), image: names[p.dig("relationships", "image", "data", "id")] }
  end
end

def upload_image(path, name)
  bytes = File.binread(path)
  code, resp = api("POST", "/v1/appAssetLibraryImages", { data: { type: "appAssetLibraryImages",
    attributes: { category: "CREATIVE_ASSETS", fileName: File.basename(path), fileSize: bytes.bytesize, referenceName: name },
    relationships: { assetLibrary: { data: { type: "appAssetLibraries", id: APP_ID } } } } })
  ok!("create image", code, resp)
  id = resp["data"]["id"]
  resp["data"]["attributes"]["uploadOperations"].each do |op|
    uri = URI(op["url"])
    req = Net::HTTP.const_get(op["method"].capitalize).new(uri)
    (op["requestHeaders"] || []).each { |h| req[h["name"]] = h["value"] }
    req.body = bytes.byteslice(op["offset"], op["length"])
    res = Net::HTTP.start(uri.hostname, uri.port, use_ssl: true) { |h| h.request(req) }
    abort("[ERR] chunk #{res.code}") unless res.code.to_i < 300
  end
  ok!("commit image", *api("PATCH", "/v1/appAssetLibraryImages/#{id}", { data: { type: "appAssetLibraryImages", id: id, attributes: { uploaded: true } } }))
  40.times do
    _, resp = api("GET", "/v1/appAssetLibraryImages/#{id}")
    state = resp.dig("data", "attributes", "state")
    return id if state == "PREPARE_FOR_SUBMISSION"
    abort("[ERR] image #{state}: #{resp.dig('data', 'attributes', 'stateDetails')}") if state.to_s =~ /FAIL|INVALID|REJECT/
    sleep 5
  end
  abort("[ERR] image #{id} is still processing")
end

_, vers = api("GET", "/v1/apps/#{APP_ID}/appStoreVersions?limit=1")
ver = vers["data"][0]
puts "version #{ver['attributes']['versionString']} #{ver['attributes']['appStoreState']}"
_, locs = api("GET", "/v1/appStoreVersions/#{ver['id']}/appStoreVersionLocalizations")
locs = locs["data"].to_h { |l| [l["attributes"]["locale"], l["id"]] }

if ARGV.include?("--status")
  locs.each { |loc, id| placements(id).each { |p| puts "#{loc} #{p[:type]} #{p[:state]} #{p[:image]&.slice('referenceName', 'state')}" } }
  exit
end

images = %w[tr en-US].to_h { |l| [l, upload_image(File.join(ROOT, l, "universal_5244x2950.png"), "Header+Search #{ver['attributes']['versionString']} #{l}")] }
locs.each do |loc, loc_id|
  image = images[loc == "tr" ? "tr" : "en-US"]
  old = placements(loc_id)
  TYPES.each do |type|
    old.select { |p| p[:type] == type }.each { |p| ok!("remove old #{loc} #{type}", *api("DELETE", "/v1/appAssetLibraryPlacements/#{p[:id]}")) }
    resp = ok!("place #{loc} #{type}", *api("POST", "/v1/appAssetLibraryPlacements", { data: { type: "appAssetLibraryPlacements", attributes: { placementType: type },
      relationships: { image: { data: { type: "appAssetLibraryImages", id: image } }, appStoreVersionLocalization: { data: { type: "appStoreVersionLocalizations", id: loc_id } } } } }))
    puts "[OK] #{loc} #{type} #{resp.dig('data', 'attributes', 'state')}"
  end
end
