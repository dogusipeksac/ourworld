# Uygulama içi ürün listesi (App Store Connect ve Google Play Console)

Kimlikler kodda tek yerde durur: `Assets/GRIDROAM/Scripts/Core/OurWorldIapCatalog.cs`. İki mağazaya da **aynı kimliği** harfi harfine gir. Kimlik kaydedildikten sonra değiştirilemez ve silinse bile yeniden kullanılamaz.

Tür, sekizi için de aynı:
- **App Store Connect:** Consumable (Tüketilebilir)
- **Google Play Console:** Tek seferlik ürün (uygulama ürünü). Kod ürünü tüketir, böylece tekrar alınabilir.

Durum (23 Aralık 2026): sekiz ürün iki mağazada da oluşturuldu. App Store'da incelemeye gönderilmedi, Google Play'de taslak. Betikler bu dosyayı okur: `release/setup_ourworld_store_asc.rb` ve `release/setup_ourworld_store_play.py` (`--activate` satışa açar).

## Ürünler ve fiyatlar

| Ürün kimliği | Fiyat (Türkiye) | Ne verir |
|---|---|---|
| `com.dogusipeksac.ourworld.money_5000` | 25 TL | 5.000 oyun TL |
| `com.dogusipeksac.ourworld.money_10000` | 50 TL | 10.000 oyun TL |
| `com.dogusipeksac.ourworld.money_100000` | 250 TL | 100.000 oyun TL |
| `com.dogusipeksac.ourworld.support_dev_10` | 10 TL | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_50` | 50 TL | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_100` | 100 TL | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_200` | 200 TL | Yalnız teşekkür |
| `com.dogusipeksac.ourworld.support_dev_500` | 500 TL | Yalnız teşekkür |

Oyun, fiyatı mağazadan okuyup gösterir; konsolda fiyat değişirse oyunda da değişir. App Store fiyatı listeden seçtirir: listede tam 25 TL gibi bir değer yoksa en yakınını seç. Diğer ülkelerin fiyatını mağazaya otomatik hesaplattırabilirsin.

## Ad ve açıklamalar

App Store sınırları: ad 30, açıklama 45 karakter. Aşağıdakiler bu sınırlara uyar.

| Kimliğin son kısmı | Türkçe ad | Türkçe açıklama | İngilizce ad | İngilizce açıklama |
|---|---|---|---|---|
| money_5000 | 5.000 Oyun TL | Oyundaki cüzdanına 5.000 TL ekler. | 5,000 Game TL | Adds 5,000 TL to your in-game wallet. |
| money_10000 | 10.000 Oyun TL | Oyundaki cüzdanına 10.000 TL ekler. | 10,000 Game TL | Adds 10,000 TL to your in-game wallet. |
| money_100000 | 100.000 Oyun TL | Oyundaki cüzdanına 100.000 TL ekler. | 100,000 Game TL | Adds 100,000 TL to your in-game wallet. |
| support_dev_10 | Çay Ismarla | Geliştiriciye küçük bir destek. | Buy Me a Tea | A small thank-you to the developer. |
| support_dev_50 | Kahve Ismarla | Geliştiriciye bir kahve desteği. | Buy Me a Coffee | A coffee for the developer. |
| support_dev_100 | Güzel Destek | Yeni güncellemelere destek. | Kind Support | Helps make new updates. |
| support_dev_200 | Büyük Destek | Yeni güncellemelere büyük destek. | Big Support | Big help for new updates. |
| support_dev_500 | Efsane Destek | Geliştiriciye efsane destek. | Legendary Support | Legendary help for the developer. |

App Store inceleme notu (her ürün için kullanılabilir):

> Open the phone in the game, choose the Stats tab, then tap Store. Money packs add in-game money. Support items are optional tips to the developer and give nothing in the game.

İnceleme ekran görüntüsü: Mağaza ekranı.

## Mağazaya girmeden önce

- "Bağış" yerine "destek" yazıldı: mağazalar bağış sözünü hayır kurumları için ayrı kurallara bağlar.
- İki mağazada da ücretli uygulama sözleşmesi, banka ve vergi bilgileri tamamlanmış olmalı; yoksa ürünler oyuna gelmez.
- 1.3.7 sürümünde bu ekran yok. Ürünler yeni bir sürümle birlikte incelemeye gönderilmeli.
- Google Play'de ürünleri "Etkin" yap ve lisans testi hesabıyla dene. App Store için TestFlight ya da Sandbox hesabı kullan.
- Gizlilik politikası: projedeki sayfa (`Docs/privacy_policy.html`) 24 Aralık 2026'da düzeltildi (satın alma, otomatik bulut yedeği, Analytics). **Yayındaki sayfa hâlâ eski metni gösteriyor** (https://dogusipeksac.com/privacy-policy/ourworld/); yeni sürümden önce bu dosya siteye yüklenmeli.

## Gizlenen eski ürünler

Önceki 10 ürün (silah kaplamaları, garaj ve yat, evcil hayvan paketi, 7 küçük paket) kodda duruyor ama satılmıyor ve menülerde görünmüyor. Yalnız daha önce almış oyuncu kendi paketini görür ve kullanır. Mağazada açılmış olanları silme: eski sahiplerin hakkı bu kayıtlarla geri yüklenir. Satıştan kaldırmak yeterlidir.

Yeniden satmak için `OurWorldIapCatalog.IsOnSale` içine kimliği ekle ve Mağaza ekranına kartını koy.
