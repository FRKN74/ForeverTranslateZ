# ForeverTranslateZ

World of Warcraft Forever (`_forever_`, Interface `16001` ve Classic/Retail) için **~55 KB tek dosya** canlı **EN ↔ TR** chat çeviri sistemi. Python, model indirme veya API anahtarı gerekmez.

## Özellikler

- **Canlı Türkçe Sohbet Overlay:** Oyun içindeki Say, Yell, Party, Raid, Instance, Guild, Whisper (ve isteğe bağlı Trade/General/LFG) mesajları **anlık (< 0.4 sn)** olarak Türkçeye çevrilip oyunun üstünde şeffaf pencerede görünür.
- **4 Sekmeli & Tıklanabilir Arayüz:** `Tümü | Genel | Parti | Whisper` (`Alt+1..4` ile veya doğrudan tıklayarak geçiş), okunmamış sayaçları, `▲`/`▼` ve sağ kenar kaydırma çubuğu.
- **Sadece WoW Öndeyken Görünür:** Alt+Tab yaptığında veya başka uygulamaya geçtiğinde overlay otomatik gizlenir; WoW'a dönünce geri gelir.
- **Sürükle & Boyutlandır:** Başlıktan tutup istediğin yere taşı, sağ alt `◢` köşesinden büyüt/küçült (konum ve boyut otomatik kaydedilir).
- **Anlık Yazı Çevirisi (`Alt+T` / `Ctrl+T` / `F9`):** Chat kutusuna Türkçe yaz → kısayola bas → metni İngilizceye çevirip doğrudan kutuya yapıştırır (otomatik `Enter` varsayılan **kapalıdır**, okuyup kendin gönderirsin).
- **Tıklanabilir `[TR]` Linki (`Alt+R`):** Chat'te her mesajın başındaki `[TR]` linkine tıkla → `Alt+R` bas → anında Türkçe karşılığını gör.
- **Otomatik Güncelleyici:** Açılışta GitHub Releases'ten yeni sürüm kontrolü yapar; tek onayla hem addon'u hem `.exe`'yi günceller.

---

## Kurulum (Arkadaşlar İçin — 1 Dakika)

### 1. En Son Sürümü İndir
[Releases sayfasından](https://github.com/FRKN74/ForeverTranslateZ/releases/latest) **tek kurucu** `ForeverHub_Updater.exe` dosyasını indirip çalıştır — hem **QuestGoToZ** hem **ForeverTranslateZ**'yi tek tıkla kurup güncelleyebilirsin!

Alternatif olarak manuel kurulum için:
- `ForeverTranslateZ-vX.Y.Z.zip` (WoW Addon)
- `ForeverTranslateZ-vX.Y.Z.exe` (Windows uygulaması, ~57 KB)

### 2. Addon'u Kur (İki Yoldan Biri)
- **Yol A — WowUp ile (Önerilen, otomatik güncelleme):**
  1. WowUp'ı aç → **Get Addons** → **Install from URL**
  2. Şu adresi yapıştır: `https://github.com/FRKN74/ForeverTranslateZ`
  3. **Install**'a tıkla.
- **Yol B — Manuel:**
  - `ForeverTranslateZ-vX.Y.Z.zip` içindeki `ForeverTranslateZ` klasörünü şu dizine çıkar:
    `C:\Program Files (x86)\World of Warcraft\_forever_\Interface\AddOns\`

### 3. Oyunu Ayarla ve Başlat
1. **Önemli:** WoW grafik ayarlarında ekran modunu **Windowed (Fullscreen)** / **Borderless** yap.
2. `ForeverTranslateZ.exe` dosyasını çalıştır (sağ altta **`FT`** ikonu görünür; pencereyi kapatınca arka planda çalışmaya devam eder).
3. WoW'a gir (veya `/reload` yap) — overlay'de `"Canli kopru baglandi (v2.1.0)"` yazdığında her şey hazırdır!

---

## Kısayollar ve Komutlar

| Kısayol / Komut | İşlev |
|---|---|
| `Alt + T` *(veya panelden `Ctrl + T`, `F9`)* | Chat kutusunda yazdığın Türkçeyi İngilizceye çevirir (göndermez, `Enter` sana ait) |
| `[TR]` tıkla → `Alt + R` | Seçili İngilizce mesajı Türkçeye çevirir |
| `Alt + 1..4` | Overlay sekmeleri (`Tümü`, `Genel`, `Parti`, `Whisper`) |
| `Alt + L` | Overlay kilidini aç/kapat (başlıktan her zaman taşınabilir) |
| `Alt + Y` | Chat log'undan son mesajları yenile |
| `/ftr toggle` | Chat mesajlarındaki `[TR]` linkini aç/kapat |
| `/ftr version` | Addon ve istemci sürüm bilgisi |

---

## Gizlilik & Sorun Giderme

- **Gizlilik:** Çeviri servisine yalnızca ham mesaj metni gönderilir; hesap adı, sunucu veya kişisel bilgi gönderilmez.
- **Mesajlar overlay'e düşmüyor:** WoW'un **Windowed (Fullscreen)** modda olduğundan emin ol ve oyun içinde `/reload` yap.
- **Kendin Derlemek İçin:** Windows'ta yerleşik .NET Framework derleyicisiyle tek komut:
  ```powershell
  .\tools\build.ps1
  ```
