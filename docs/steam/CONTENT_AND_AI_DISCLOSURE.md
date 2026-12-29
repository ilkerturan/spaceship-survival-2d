# Steam İçerik Anketi, Yaş Derecelendirme & AI Beyan Taslağı

> **Durum:** Taslak — Steamworks Partner panelindeki resmi anket yayıncı/geliştirici tarafından doğrulanıp onaylanmalıdır (`DOĞRULANMADI / KULLANICI GİRDİSİ GEREKLİ`).

---

## 1. Steam Mature Content Survey (İçerik Değerlendirmesi Taslağı)
- **Şiddet / Kan:** Düşük / Soyutlanmış. Gerçekçi kan, vahşet veya grafik şiddet yoktur. Korsan saldırıları, gemi arızaları ve oksijen/açlık/tedavi edilemeyen yaralanma kaynaklı **metin tabanlı kolonist ölümü** kayıtları bulunur.
- **Cinsellik / Çıplaklık:** Yok.
- **Alkol / Uyuşturucu / Kumar:** Yok (gerçek para veya oyun içi kumar mekaniği yoktur).
- **Kötü Dil / Küfür:** Yok.
- **Çevrimiçi Etkileşim / Kullanıcı İçeriği:** Yok (tamamen tek oyunculu / singleplayer).
- **Tahmini Yaş Sınırı:** PEGI 7–12 / ESRB E10+ bandı *(resmi derecelendirme Steamworks anketi sonrası belirlenir)*.

---

## 2. Steam Zorunlu AI-Generated Content Disclosure Taslağı

Valve'ın güncel Steam Direct politikasına göre oyunda (veya mağaza görsellerinde) **önceden üretilmiş (Pre-Generated)** yapay zeka varlıkları yer alıyorsa mağaza sayfasında açıkça beyan edilmesi zorunludur:

- **Live-Generated AI (Oyun içi gerçek zamanlı yapay zeka):** **HAYIR** — Oyun çalışırken hiçbir AI API veya model çağrısı yapılmaz.
- **Pre-Generated AI Content (Geliştirme sürecinde üretilmiş görsel varlıklar):**
  - `assets/sprites/crew_spritesheet_4x6.png` ve `assets/sprites/crew_modular_parts_4x4.png`: Geliştirme sürecinde yapay zeka görsel üretim aracı ile oluşturulup Godot betiği ile şeffaf arka plana ve 256×256 ızgaraya dönüştürülmüştür.
  - `assets/events/*.jpeg` (19 olay görseli): Üretim kaynağı/telif belgesi **DOĞRULANMADI / KULLANICI GİRDİSİ GEREKLİ** — eğer bunlar da AI üretimi ise beyana dahil edilmelidir.

### Örnek Steam Beyan Metni (EN — Steamworks "AI-Generated Content Disclosure" Kutusu)
> *During development, pre-generated AI image tools were used to create select 2D character sprite sheets and event illustrations, which were subsequently post-processed, aligned, and edited by the developer for use in the game. No generative AI models run during gameplay.*

### Örnek Steam Beyan Metni (TR)
> *Geliştirme sürecinde bazı 2D karakter sprite sheet'leri ve olay illüstrasyonlarının üretiminde ön-üretimli yapay zeka görsel araçlarından yararlanılmış, ardından geliştirici tarafından düzenlenerek oyuna entegre edilmiştir. Oyun sırasında herhangi bir üretken yapay zeka modeli çalışmaz.*
