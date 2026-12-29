# Release Öncesi Smoke-Test & QA Kontrol Listesi (25 Madde)

## A. Kurulum, Başlatma & Paketleme
1. [ ] `tools/verify_release.sh` hatasız geçiyor (`0 Error`, `0 Warning`).
2. [ ] Temiz kurulumda (kayıt dosyası yokken) oyun açılıyor ve Başlangıç Ekranı görünüyor.
3. [ ] Paketlenmiş `.pck` build'inde tüm 19 olay görseli ve 4×6 kolonist sprite sheet'i eksiksiz yükleniyor.
4. [ ] Oyun içi hiçbir harici ağ çağrısı yapılmadan tamamen çevrimdışı çalışıyor.

## B. Çekirdek Oynanış & Soft-Lock Kontrolleri
5. [ ] Her iki mod (*Sonsuz Hayatta Kalma* ve *Yeni Dünya*) ve 4 Kaptan Geçmişi hatasız başlıyor.
6. [ ] Boş bölmeye çift tık / İnşa Et ile yeni modül (Laboratuvar, Revir, Radar, Keşif Mekiği vb.) inşa ediliyor ve inşaat personeli sahaya yürüyüp kıvılcımla tamamlıyor.
7. [ ] Devam eden bir inşaat **İnşaatı İptal Et (%50 İade)** butonuyla sorunsuz iptal edilip kaynak iadesi yapılıyor.
8. [ ] Aktif araştırma **Duraklat** ile ilerleme kaybetmeden durdurulup sonra kaldığı yerden devam ettirilebiliyor.
9. [ ] 31 teknoloji ağacında ön koşullar, kaynak düşümü ve `Gemi Genişletme Modülü I/II` ile `G1`/`G2` kapılarının açılıp kolonistlerin yürüyebildiği doğrulandı.
10. [ ] Tüm 7 radar anomalisi (özellikle Korsan Pususu ve Gezici Tüccar) test edildi.
11. [ ] Keşif Mekiği görevi başlatıldı, görev sürerken oyun kapatılıp yeniden açıldı ve ekip döndüğünde personel `Idle` durumuna eksiksiz geri döndü.
12. [ ] 0 Hurda + tüm Yakalayıcılar bozuk durumunda soft-lock yerine temiz Görev Başarısız ekranı tetikleniyor.
13. [ ] Yeni Dünya modunda Warp Drive %100'e ulaştığında Zafer ekranı ve `ACH_REACH_NEW_EARTH` başarımı tetikleniyor.

## C. Kayıt / Yükleme & Ayarlar
14. [ ] Oyun kapatılıp açıldığında `Kaldığım Yerden Devam Et` kaynakları, odaları, aktif keşifleri, anomalileri ve logları eksiksiz yüklüyor.
15. [ ] Bozuk `spaceship_survival_2d_save.json` simülasyonunda `.bak` yedeğinden otomatik kurtarma çalışıyor.
16. [ ] Ayarlar penceresinden Pencere / Çerçevesiz Tam Ekran / Tam Ekran, VSync, UI Ölçeği (`%85–%130`) ve Dil (`TR/EN`) değişimleri anında uygulanıp yeniden başlatmada korunuyor.

## D. Girdi, Kamera & Steam Deck (`1280×800`)
17. [ ] 4 yönlü kamera hareketi (`WASD`, Oklar, sürükleme, Trackpad 2 parmak) ve kolonist sağ-tık 4 yönlü hareket emri sorunsuz çalışıyor.
18. [ ] Yakınlaştırma/uzaklaştırma (Pinch, Fare Tekerleği, `E`/`Q`, `+`/`-`, `0`, alt bar `−/%/+`) akıcı çalışıyor.
19. [ ] Xbox / DualSense / Steam Deck kontrolcüsünde Sol Çubuk (pan), Sağ Çubuk/Tetikler (zoom), L1/R1 (hız), Start (duraklat) test edildi.
20. [ ] `1280×800` (Steam Deck 16:10), `1920×1080` (16:9) ve `2560×1440` tam ekranlarda hiçbir yazı taşmıyor veya aşırı küçülmüyor.
21. [ ] Modal pencere (Teknoloji Ağacı / Mürettebat) açıkken saatlik tick geldiğinde scroll konumu sıfırlanmıyor.

## E. Steamworks, Kararlılık & Performans
22. [ ] `STEAM_BUILD` ile Steam Overlay (`Shift+Tab`) açıldığında oyun otomatik duraklayıp kapanınca devam ediyor *(gerçek Steam istemcisinde test: `DOĞRULANMADI / KULLANICI GİRDİSİ GEREKLİ`)*.
23. [ ] En az 1 başarım gerçek Steam hesabında tetiklenip Steam bildirim penceresi göründü.
24. [ ] Steam Auto-Cloud ile iki cihaz arasında kayıt dosyası (`spaceship_survival_2d_save.json`) senkronize edildi.
25. [ ] 3x hızda kesintisiz 30 dakikalık soak testinde bellek sızıntısı, FPS düşüşü veya C# hatası görülmedi.
