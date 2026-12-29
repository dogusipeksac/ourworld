# Uygulama içi ürün listesi (App Store Connect ve Google Play Console)

Kimlikler kodda tek yerde durur: `Assets/GRIDROAM/Scripts/Core/OurWorldIapCatalog.cs`. İki mağazaya da **aynı kimliği** harfi harfine gir. Kimlik kaydedildikten sonra değiştirilemez ve silinse bile yeniden kullanılamaz.

Ürün türleri:
- **Simülasyon Özel Ürünleri (10 adet, `sim_*`) & Premium 3D Kıyafetler (8 adet, `outfit_*`):**
  - **App Store Connect:** Non-Consumable (Tüketilmeyen / Kalıcı — bir kez alınır, Satın Alımları Geri Yükle ile geri gelir)
  - **Google Play Console:** Tek seferlik ürün (`oneTimeProducts`). Kod ürünü tüketmez, yalnızca onaylar (kalıcı sahiplik).
- **Oyun Parası (3 adet) & Geliştirici Desteği (5 adet):**
  - **App Store Connect:** Consumable (Tüketilebilir)
  - **Google Play Console:** Tek seferlik ürün (`oneTimeProducts`). Kod ürünü tüketir, böylece tekrar alınabilir.

Betikler bu dosyayı doğrudan okur: `release/setup_ourworld_store_asc.rb` (App Store Connect) ve `release/setup_ourworld_store_play.py` (Google Play Console; `--activate` satışa açar).

## Ürünler ve fiyatlar

| Ürün kimliği | Fiyat (Türkiye) | Tür | Ne verir |
|---|---|---|---|
| `com.dogusipeksac.ourworld.sim_diving_scuba` | 50 TL | Non-Consumable | Dalış: 1 saat (60:00) oksijen, vurgun yok, +%25 yüzme/zıpkın, +%50 hazine/av ödülü |
| `com.dogusipeksac.ourworld.sim_agro_master` | 100 TL | Non-Consumable | Çiftlik: 2x büyüme, +%50 hasat/hayvan verimi, %50 hızlı inşaat, oto su, +%50 ekip hızı |
| `com.dogusipeksac.ourworld.sim_fishing_sonar` | 50 TL | Non-Consumable | Balıkçılık: 2x hızlı vuruş, +%60 aşınmasız misina, 2x çanta/buzluk, +%40 satış fiyatı |
| `com.dogusipeksac.ourworld.sim_auto_prokit` | 100 TL | Non-Consumable | Oto Servis: 4/4 OBD, 2x lift hızı, oto tork, %50 ucuz işçilik, 2x XP, +%40 tamirhane kârı |
| `com.dogusipeksac.ourworld.sim_wash_turbo` | 50 TL | Non-Consumable | Oto Yıkama: 2x yıkama gücü, sıfır boya hasarı, sonsuz köpük/cila stoğu, 2x hız, +%40 kâr |
| `com.dogusipeksac.ourworld.sim_valet_vip` | 50 TL | Non-Consumable | AVM Vale: Çizik kalkanı (0 ceza), oto sensör/telsiz/halı, bol lüks araç, +%50 bahşiş, 2x XP |
| `com.dogusipeksac.ourworld.sim_parking_pilot` | 50 TL | Non-Consumable | Park Sınavı: Bedava otopark/vale, ceza yok, 360° kamera, asistanla tam XP, +%50 sınav ödülü |
| `com.dogusipeksac.ourworld.sim_sports_pro` | 50 TL | Non-Consumable | Spor: 5 sporda +%20 hız/güç, geniş şut alanı, 2x enerji, %50 ucuz antrenman, +%50 ödül |
| `com.dogusipeksac.ourworld.sim_carrace_nitro` | 50 TL | Non-Consumable | Araba Yarışı: Bedava GT girişi, %100 başlangıç nitrosu, 2x dolum, +%35 güç, +%50 podyum |
| `com.dogusipeksac.ourworld.sim_motorace_gp` | 50 TL | Non-Consumable | Motor Yarışı: Bedava MotoGP girişi, %100 aero nitro, 2x dolum, +%35 güç, +%50 podyum |
| `com.dogusipeksac.ourworld.outfit_gold_tuxedo` | 25 TL | Non-Consumable | Kıyafet: Siyah-altın VIP smokin, 3D papyon, altın broş, pilot gözlük ve altın saat |
| `com.dogusipeksac.ourworld.outfit_cyber_street` | 30 TL | Non-Consumable | Kıyafet: Gece parlayan neon siber ceket, yüksek karbon yaka, ayna vizör ve holo-saat |
| `com.dogusipeksac.ourworld.outfit_bosphorus_captain` | 20 TL | Non-Consumable | Kıyafet: Beyaz yat kaptanı üniforması, 4 şerit altın apolet, kaptan şapkası ve gözlük |
| `com.dogusipeksac.ourworld.outfit_gt_racer` | 25 TL | Non-Consumable | Kıyafet: Kırmızı-karbon GT yarış tulumu, tam kapalı aynalı kask ve karbon HANS yaka |
| `com.dogusipeksac.ourworld.outfit_street_king` | 25 TL | Non-Consumable | Kıyafet: 3D ağır altın Küba zincir & madalyon, monogram sokak kombini ve altın şapka |
| `com.dogusipeksac.ourworld.outfit_obsidian_biker` | 20 TL | Non-Consumable | Kıyafet: Kapitone siyah deri motorcu ceketi, krom zımbalı yakalar, gümüş zincir ve gözlük |
| `com.dogusipeksac.ourworld.outfit_royal_ottoman` | 30 TL | Non-Consumable | Kıyafet: Zümrüt-bordo kadife altın işlemeli kaftan, omuz pelerini ve mücevherli altın taç |
| `com.dogusipeksac.ourworld.outfit_riviera_boss` | 20 TL | Non-Consumable | Kıyafet: Krem keten yazlık blazer, lacivert polo, pembe altın zincir, gözlük ve saat |
| `com.dogusipeksac.ourworld.money_5000` | 25 TL | Consumable | 5.000 oyun TL |
| `com.dogusipeksac.ourworld.money_10000` | 50 TL | Consumable | 10.000 oyun TL |
| `com.dogusipeksac.ourworld.money_100000` | 250 TL | Consumable | 100.000 oyun TL |
| `com.dogusipeksac.ourworld.support_dev_10` | 10 TL | Consumable | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_50` | 50 TL | Consumable | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_100` | 100 TL | Consumable | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_200` | 200 TL | Consumable | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_500` | 500 TL | Consumable | Yalnız teşekkür |

Oyun, fiyatı mağazadan okuyup gösterir; konsolda fiyat değişirse oyunda da değişir. App Store fiyatı listeden seçtirir: Türkiye baz fiyatı (10, 20, 25, 30, 50, 100, 200, 250, 500 TL) üzerinden diğer ülkeleri otomatik hesaplatır.

## Ad ve açıklamalar

App Store sınırları: ad en fazla 30, açıklama en fazla 45 karakter. Aşağıdakilerin tümü bu sınırlara uyar.

| Kimliğin son kısmı | Türkçe ad | Türkçe açıklama | İngilizce ad | İngilizce açıklama |
|---|---|---|---|---|
| sim_diving_scuba | Özel Dalış Tüpü (1 Saat) | 1 saat oksijen, hızlı yüzme ve +%50 ödül. | Special 1-Hr Scuba Tank | 1-hr air, faster swim & +50% dive rewards. |
| sim_agro_master | Süper Çiftlik Paketi | 2x büyüme ve hasat, yarı sürede inşaat. | Super Farm Booster | 2x crop growth & yield, half build times. |
| sim_fishing_sonar | Pro Balıkçı & Sonar Set | 2x hızlı vuruş, güçlü misina ve +%40 satış. | Pro Angler & Sonar Kit | 2x faster bites, strong line & +40% sales. |
| sim_auto_prokit | Usta Tamir & OBD Pro | Tam OBD tarama, 2x hızlı tamir ve +%40 kâr. | Master Auto Repair Kit | Max OBD scan, 2x repair speed & +40% pay. |
| sim_wash_turbo | Turbo Oto Yıkama Seti | 2x yıkama gücü, sonsuz köpük ve +%40 kâr. | Turbo Car Wash Suite | 2x wash power, endless foam & +40% profit. |
| sim_valet_vip | VIP Vale Master Paketi | Çizik kalkanı, çok VIP araç ve +%50 bahşiş. | VIP Valet Master Kit | Scratch shield, VIP cars & +50% valet tips. |
| sim_parking_pilot | Akıllı Park Pilotu Pro | Ücretsiz otopark, 360 kamera ve +%50 ödül. | Smart Park Pilot Pro | Free parking, 360 cam & +50% exam rewards. |
| sim_sports_pro | Şampiyon Sporcu Paketi | +%20 hız/güç, geniş şut alanı ve +%50 ödül. | Pro Athlete Booster | +20% speed/power, wide aim & +50% prizes. |
| sim_carrace_nitro | GT Pist Nitro & Turbo | Bedava giriş, 2x nitro dolumu ve +%50 ödül. | GT Track Nitro & Aero | Free entry, 2x nitro charge & +50% prizes. |
| sim_motorace_gp | MotoGP Süper Yarış Kiti | Bedava giriş, 2x aero nitro ve +%50 ödül. | MotoGP Pro Race Kit | Free entry, 2x aero boost & +50% prizes. |
| outfit_gold_tuxedo | Altın VIP Smokin | Siyah-altın smokin, papyon ve altın saat. | Gold VIP Tuxedo | Black-gold tux, bow tie & luxury gold watch. |
| outfit_cyber_street | Gece Siber Ceket | Işıklı neon yaka, siber vizör ve zırh stil. | Cyber Night Jacket | Glowing neon collar, cyber visor & tech gear. |
| outfit_bosphorus_captain | Boğaz Yat Kaptanı | Beyaz üniforma, altın apolet ve kaptan şapka. | Yacht Captain Set | White uniform, gold epaulets & captain cap. |
| outfit_gt_racer | GT Şampiyon Tulumu | Kırmızı-karbon yarış tulumu ve aero kask. | GT Champion Suit | Crimson-carbon race suit & tinted helmet. |
| outfit_street_king | Sokak Kralı & Zincir | Altın küba zincir, lüks şapka ve sokak stil. | Street King & Chain | Cuban gold chain, designer cap & hype style. |
| outfit_obsidian_biker | Siyah Deri Motorcu | Deri ceket, krom gözlük ve motorcu stili. | Obsidian Biker Set | Black leather jacket, shades & biker style. |
| outfit_royal_ottoman | Sultan Kadife Kaftan | Zümrüt-altın kadife ceket ve kraliyet tacı. | Royal Velvet Coat | Emerald-gold velvet coat & sovereign crown. |
| outfit_riviera_boss | Riviera Beyaz Blazer | Krem-altın yazlık blazer, gözlük ve saat. | Riviera White Suit | Cream-gold luxury blazer, shades & watch. |
| money_5000 | 5.000 Oyun TL | Oyundaki cüzdanına 5.000 TL ekler. | 5,000 Game TL | Adds 5,000 TL to your in-game wallet. |
| money_10000 | 10.000 Oyun TL | Oyundaki cüzdanına 10.000 TL ekler. | 10,000 Game TL | Adds 10,000 TL to your in-game wallet. |
| money_100000 | 100.000 Oyun TL | Oyundaki cüzdanına 100.000 TL ekler. | 100,000 Game TL | Adds 100,000 TL to your in-game wallet. |
| support_dev_10 | Çay Ismarla | Geliştiriciye küçük bir destek. | Buy Me a Tea | A small thank-you to the developer. |
| support_dev_50 | Kahve Ismarla | Geliştiriciye bir kahve desteği. | Buy Me a Coffee | A coffee for the developer. |
| support_dev_100 | Güzel Destek | Yeni güncellemelere destek. | Kind Support | Helps make new updates. |
| support_dev_200 | Büyük Destek | Yeni güncellemelere büyük destek. | Big Support | Big help for new updates. |
| support_dev_500 | Efsane Destek | Geliştiriciye efsane destek. | Legendary Support | Legendary help for the developer. |

App Store inceleme notu (her ürün için kullanılabilir):

> Open the Main Menu and tap Store (or open Barber & Style Studio / Moda Kıyısı Boutique / any simulation panel). The Sim Specials tab sells 10 permanent Non-Consumable upgrades, the Outfits tab sells 8 permanent 3D cosmetic outfits (restorable via Restore Purchases), Game Money adds in-game currency, and Support items are optional thank-you tips.

İnceleme ekran görüntüsü: Mağaza ekranı.

## Mağazaya girmeden önce

- "Bağış" yerine "destek" yazıldı: mağazalar bağış sözünü hayır kurumları için ayrı kurallara bağlar.
- İki mağazada da ücretli uygulama sözleşmesi, banka ve vergi bilgileri tamamlanmış olmalı; yoksa ürünler oyuna gelmez.
- Yeni `sim_*` ürünleri (10 adet Non-Consumable) iki mağazada oluşturulduktan sonra yeni uygulama sürümüyle birlikte incelemeye gönderilmelidir.
- Google Play'de ürünleri "Etkin" yap ve lisans testi hesabıyla dene. App Store için TestFlight ya da Sandbox hesabı kullan.
- Gizlilik politikası: https://dogusipeksac.com/privacy-policy/ourworld/

## Gizlenen eski ürünler

Önceki 10 ürün (silah kaplamaları, garaj ve yat, evcil hayvan paketi, 7 küçük paket) kodda duruyor ama satılmıyor ve menülerde görünmüyor. Yalnız daha önce almış oyuncu kendi paketini görür ve kullanır. Mağazada açılmış olanları silme: eski sahiplerin hakkı bu kayıtlarla geri yüklenir. Satıştan kaldırmak yeterlidir.

Yeniden satmak için `OurWorldIapCatalog.IsOnSale` içine kimliği ekle ve Mağaza ekranına kartını koy.
