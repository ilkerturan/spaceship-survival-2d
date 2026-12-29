# Playtest Smoke-Test Kontrol Listesi (Windows & macOS)

> **Hedef Sürüm:** `v1.1.0-2D` (`SaveVersion = 4`, Standalone)  
> Her kutucuk ilgili platformun temiz kurulum paketinde test edilip işaretlenir.

## 1. Paket Bütünlüğü & Açılış
- [ ] **Checksum:** `SHA256SUMS.txt` doğrulaması hatasız geçer (`shasum -a 256 -c` / `Get-FileHash`).
- [ ] **Windows (`win-x64`):** ZIP tamamen yeni klasöre çıkarılır (`exe` + `pck` + `data_...` klasörü eksiksiz). SmartScreen istisnası sonrası pencere açılır *(temiz Windows 10/11 cihazında doğrulanmalı)*.
- [ ] **macOS (`universal`):** `ditto` ile paketlenen `.app` karantina kaldırıldıktan sonra açılır; `lipo -info` çıktısı `arm64` / `x86_64` mimarisini doğrular.
- [ ] **Başlangıç Ekranı:** Çift dil (`TR` / `EN`) anında tüm metinleri günceller; 3 zorluk (`Kolay`, `Standart`, `Acımasız`) seçilebilir.

## 2. Yeni Oyun & Oynanış Akışı
- [ ] **Kolay (Rehberli):** Yeni seferde `Su Arıtıcı (A3)`, `Revir (Ü4)` ve `Dinlenme Alanı (A4)` aktif kurulu, 6 teknoloji açık, 5 adımlı rehber görünür ve `24s` güvenli hazırlık rozeti aktiftir.
- [ ] **Standart & Acımasız:** Standartta 2 teknoloji + `12s`, Acımasızda 0 teknoloji + `4s` hazırlık ile başlar; açılış brifingi onaylanmadan simülasyon ilerlemez.
- [ ] **Auto-Pause & Hız:** `B/G/T/R/M` modalları açıldığında oyun otomatik duraklar, kapanınca önceki hıza döner; `0.5x / 1x / 2x / 3x` ve `Space` sorunsuz çalışır.
- [ ] **Paralel İnşaat + Ar-Ge & 5 Dallı Tech:** Aynı anda hem oda inşaatı hem araştırma yürür; 5 sekmede toplam 48 teknoloji hatasız listelenir; depo kapasitesi yetmeyen teknolojide uyarı görünür.
- [ ] **RPG & Kriyo:** Bir koloniste sağ tıkla 4 yönlü hareket verilir, inceleyicide Arketip + `Toplam/25` stat görünür; Kriyo Salonu'nda 3 aday kapsülden biri seçilip uyandırılabilir.

## 3. Save / Load Bütünlüğü
- [ ] Birkaç oyun saati ilerleyip oda/rol/araştırma değişikliği yaptıktan sonra Menü → Çıkış yapılır.
- [ ] Oyun tekrar açıldığında **"Kaldığım Yerden Devam Et"** görünür ve saat, kaynaklar, odalar, `STR/DEX/INT` statları, Arketipler, Kriyo adayları ve aktif araştırmalar birebir geri yüklenir.
- [ ] Kayıt dosyası platform yolunda oluşur (`spaceship_survival_2d_save.json` + `.bak` + `settings.json`).

## 4. Görüntü, Çözünürlük, Ölçekleme & Ses Politikası
- [ ] Pencere → Çerçevesiz Tam Ekran → Tam Ekran geçişleri donma/taşma yapmaz (`Ayarlar`).
- [ ] Arayüz Ölçeği (`%85`, `%100`, `%115`, `%130`) değiştirildiğinde metinler ve paneller okunaklı kalır.
- [ ] **Ses / Görsel Politikası:** Çalışma anında ses çalmaz (`AssetPolicy.UseAudio = false`) ve eksik dosya hatası vermeden prosedürel karakterler + metin olay kartları render edilir (`AssetPolicy.UseExternalImages = false`).

## 5. Crash & Log Doğrulaması
- [ ] En az 5 dakika aktif oyun + tüm modallar + katmanlar (`Normal / O₂ / Enerji / Hasar`) + `Esc` kademeli kapatma sonrası `logs/godot.log` incelenir.
- [ ] `godot.log` içinde C# istisnası (`Unhandled Exception`, `NullReferenceException`), `TechCatalog DAG error` veya eksik kaynak (`ResourceLoader`) hatası bulunmaz.
- [ ] Windows'ta `calistir_loglu.bat` çalıştırıldığında aynı dizinde `playtest_log.txt` dosyası oluşur.
