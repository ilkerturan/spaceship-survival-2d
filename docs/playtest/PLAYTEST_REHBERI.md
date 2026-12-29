# KSG AEGIS-IV // Uzayda Hayatta Kal 2D — Arkadaş Playtest Rehberi

> **Sürüm:** `v1.1.0-2D` | **Save Şeması:** `v4` | **Derleme Etiketi:** `__BUILD_TAG__` | **Mod:** Standalone (Steam gerektirmez)

Test etmeye vakit ayırdığın için teşekkürler! Bu sürüm **oynanış dengesi, strateji temposu, 25 statlı karakter gelişimi, 5 dallı 48 teknolojilik Ar-Ge ağacı ve çift dil (TR/EN)** testine odaklanır.

---

## 1. Başlamadan Önce Bilinen Eksikler (Normal Durumlar)
- **Ses / Müzik Kapalı:** Ses efektleri ve müzik henüz lisans/tasarım aşamasında olduğu için bilinçli olarak kapalıdır.
- **Harici Görseller Kapalı:** Karakterler 4 yönlü prosedürel RimWorld tarzı çizimlerle, olay günlüğü ise IXION tarzı metin/telemetri kartlarıyla gösterilir (harici illüstrasyonlar daha sonra eklenecektir).
- **İmzasız Playtest Derlemesi:** Windows'ta SmartScreen, macOS'ta Gatekeeper uyarısı çıkması normaldir — kurulum adımları için `KURULUM_PC.txt` veya `KURULUM_MAC.txt` dosyasına bakın.

---

## 2. Önerilen İlk Test Akışı (10–20 Dakika)
1. Açılış ekranında dil (`TR` / `EN`), **Görev Modu** ve **Zorluk** (`Kolay [Rehberli]` ile başlaman önerilir; ardından `Standart` veya `Acımasız IXION` deneyebilirsin) seçip seferi başlat.
2. Herhangi bir panel açtığında oyunun **otomatik durakladığını (Auto-Pause)**, kapattığında devam ettiğini test et.
3. Mürettebata tıklayıp **`STR / DEX / INT`** statlarını (6 başlangıç + 19 seviye = **25 toplam**), arketip tavanlarını ve **Kriyo Salonu'ndan 3 aday arasından seçimli uyandırmayı** dene.
4. Oyundan çıkıp tekrar açtığında **Kaldığım Yerden Devam Et** ile kaydın sorunsuz yüklendiğini kontrol et.

---

## 3. Kontroller & Kısayollar

| Eylem | Klavye / Fare | Gamepad / Kontrolcü |
| :--- | :--- | :--- |
| **Kamera Hareketi (4 Yön)** | `W A S D` / Ok Tuşları / Sürükle / Trackpad | Sol Çubuk / D-Pad |
| **Yakınlaştır / Uzaklaştır** | Fare Tekerleği / `Q` - `E` / `+` - `-` / Pinch | Sağ Çubuk / `L2` - `R2` |
| **Kamerayı Ortala / Zoom Sıfırla** | `C` veya `Home` / `0` | `L3` |
| **Duraklat / Devam** | `Space` | `Start` / `Y` |
| **Hız (`0.5x / 1x / 2x / 3x`)** | `` ` `` (`0.5x`) • `1` • `2` • `3` | `L1` / `R1` |
| **Paneller (İnşa / Ekip / Ar-Ge / Radar / Mekik)** | `B` • `G` • `T` • `R` • `M` | D-Pad + `A` (Seç) / `B` (Kapat) |
| **Kolonist Takip / Geçiş / Manuel Yürüme** | `F` (Takip) • `Tab` (Sonraki) • **Sağ Tık** (Yürü) | — |
| **Geri / Seçimi Temizle / Menü** | `Esc` (Kademeli) | `B` |

---

## 4. Hata (Crash / Bug) Olursa Log ve Save Nasıl Gönderilir?
Bir sorun, donma veya mantık hatası görürsen şu klasördeki dosyaları ZIP'leyip bana gönderebilirsin:
- **Windows:** `%APPDATA%\Godot\app_userdata\Uzayda Hayatta Kal 2D\`
- **macOS:** `~/Library/Application Support/Godot/app_userdata/Uzayda Hayatta Kal 2D/`

Gönderilecek dosyalar:
1. `logs/godot.log` *(veya Windows'ta `calistir_loglu.bat` ile açtıysan yanındaki `playtest_log.txt`)*
2. `spaceship_survival_2d_save.json`
3. `settings.json`

---

## 5. Kısa Geri Bildirim Formu (Kopyala-Yapıştır)

```text
- Platform & Cihaz: (Windows 10/11 / macOS M1-M4 / macOS Intel) + Ekran Çözünürlüğü
- Oynanan Zorluk & Mod: (Kolay / Standart / Acımasız) & (Hayatta Kalma / Yeni Dünya)
- Oynama Süresi & Ulaşılan Saat:
- Kurulum/Açılışta Sorun Oldu mu?: (Evet/Hayır + detay)
- Tempo & Auto-Pause Hissi (1-5):
- 25 Stat / Seviye Sistemi Anlaşılır mıydı? (1-5):
- 5 Dallı Araştırma Ağacı Dengesi (1-5):
- En Çok Hoşuna Giden 1 Şey:
- En Çok Zorlayan / Mantıksız Gelen 1 Şey:
- Karşılaşılan Hata / Çökme (varsa ekran görüntüsü veya log ile):
```
