# KSG AEGIS-IV // Uzayda Hayatta Kal 2D (Spaceship Survival 2D)

Godot 4.8 Mono + C# (.NET 10) ile geliştirilmiş, **RimWorld** tarzı tepeden görünüşlü 2D koloni gemisi hayatta kalma simülasyonu (**IXION** atmosferi, **TR + EN** çift dil desteği).

---

## Playtest İndirme (Windows & macOS)

Hazır kurulumsuz playtest paketleri **[Releases (`v1.1.0`)](https://github.com/ilkerturan/spaceship-survival-2d/releases/latest)** sayfasındadır:

- **Windows (PC — 64-bit `x86_64`):** `SpaceshipSurvival2D-v1.1.0-win-x64.zip` — Kurulum: [`docs/playtest/KURULUM_PC.txt`](docs/playtest/KURULUM_PC.txt)
- **macOS (Universal — Apple Silicon + Intel):** `SpaceshipSurvival2D-v1.1.0-macos-universal.zip` — Kurulum: [`docs/playtest/KURULUM_MAC.txt`](docs/playtest/KURULUM_MAC.txt)
- **Arkadaşlar İçin Tek Sayfa Test Rehberi:** [`docs/playtest/PLAYTEST_REHBERI.md`](docs/playtest/PLAYTEST_REHBERI.md)
- **Smoke-Test Kontrol Listesi:** [`docs/playtest/SMOKE_TEST_PLAYTEST.md`](docs/playtest/SMOKE_TEST_PLAYTEST.md)

> **Not (Playtest Durumu):** Paketler henüz kod sertifikası ile imzasızdır (Windows SmartScreen / macOS Gatekeeper istisnası için ilgili `KURULUM_*.txt` dosyasına bakın). Ses efektleri ve harici görseller lisans değerlendirmesi tamamlanana kadar bilinçli olarak kapalıdır (`AssetPolicy`).

---

## Öne Çıkan Özellikler (`v1.1.0-2D`)
- **3 Zorluk Seviyesi:**
  - *Kolay (Rehberli)*: `Revir`, `Su Arıtıcı` ve `Dinlenme Alanı` hazır kurulu, 6 açık teknoloji, 24s güvenli hazırlık ve 5 adımlı rehber.
  - *Standart*: 2 açık teknoloji, 12s güvenli hazırlık penceresi.
  - *Acımasız (IXION)*: 0 açık teknoloji, yüksek kıtlık ve erken kriz baskısı.
- **25 Toplam Statlı RPG Karakter Sistemi (`STR / DEX / INT`, Maks. Lv.20):**
  - 6 başlangıç statı + 19 seviye = 25 toplam stat; arketip tavanları, çatışmada `STR`/`DEX`, beyin işlerinde `INT`, yürüyüş ve çeviklikte `DEX` gelişimi; tüm aksiyonlarda yaralanma ve kalıcı ölüm riski.
- **5 Dallı / 48 Teknolojilik Araştırma Ağacı:** Yaşam & Kriyo, Tarım & Su, Güç & Gövde, Kaynak & Lojistik, Tarama & Savunma (inşaatla paralel yürür).
- **Strateji & QoL:** Auto-Pause (modal ve kritik olaylarda), `0.5x / 1x / 2x / 3x` hız kontrolü, Kriyo 3 aday kapsül seçici, tek tıkla uzman optimize edici, tam **TR / EN** dil geçişi, Gamepad/Steam Deck desteği ve `SaveVersion = 4`.

---

## Kaynaktan Derleme & Paketleme
Gereksinimler: **Godot 4.8 Mono (.NET)** + **.NET 10 SDK**.

```bash
# Doğrulama (Debug + Release + headless 30-kare test)
./tools/verify_release.sh

# Windows + macOS Standalone playtest paketlerini oluşturma
./tools/package_playtest.sh all --force
```

Mimari detaylar için: [`ARCHITECTURE.md`](ARCHITECTURE.md)
