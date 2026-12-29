# Uzayda Hayatta Kal — Godot 4.8 / C# (RimWorld Tarzı 2D)

Bu klasör, ana projedeki (`../src`) React + Zustand tabanlı **Uzayda Hayatta Kal (v0.9.0)** oyununun **Godot 4.8 (.NET 10 / C#)** ile **tepeden görünüşlü (RimWorld tarzı) 2D koloni simülasyonuna** dönüştürülmüş projesidir.

## Gereksinimler
- **Godot 4.8 (.NET / Mono)** (`/Applications/Godot_mono.app`)
- **.NET 10 SDK** (`Godot.NET.Sdk/4.8.0`)

## Orijinal v0.9.0 → Godot/C# 2D Dönüşüm Haritası

| Orijinal React v0.9.0 | Godot 4.8 / C# 2D Karşılığı |
| :--- | :--- |
| `src/types/game.ts` | `scripts/Data/GameTypes.cs` |
| `src/utils/moduleUtils.tsx` (14 modül, 5 eksikti) | `scripts/Data/ModuleCatalog.cs` (20+ tam modül; `warp_drive`, `shuttle_bay`, `recreation_room`, `armory`, `comms_array` dahil) |
| `INITIAL_TECH` (31 teknoloji) | `scripts/Data/TechCatalog.cs` (3 kategori × 5 aşama, 31 teknoloji) |
| Soyut modül listesi (`m1..m10`) | `scripts/Data/ShipBlueprint.cs` — 46×34 ızgaralı tepeden görünüş uzay gemisi: Çift İyon Motoru, Kriyo Salonu (300 kapsül), Merkez Omurga Koridoru, Reaktör Alpha, Yaşam Destek, Sera A, Yakalayıcı, Batarya, 5 Boş Bölme, 2 Teknolojiyle Açılan Gövde Bölmesi (G1/G2) ve Komuta Köprüsü |
| Sayısal `crewAllocation` | `scripts/World/ColonistPawn.cs` — Bireysel isimli, rol üniformalı, Godot `AStarGrid2D` ile koridor ve otomatik kayar kapılardan geçerek odalarda çalışan fiziksel mürettebat |
| `gameStore.ts` (`tick()`) | `scripts/Core/SimulationManager.cs` — Saatlik hayatta kalma ekonomisi, olaylar, anomaliler, keşifler, moral/isyan, Yeni Dünya warp motoru ve `user://spaceship_survival_2d_save.json` kayıt sistemi |
| 3 sütunlu web arayüzü | `scripts/World/ShipWorld.cs` + `CameraController.cs` + `scripts/UI/GameHud.cs` + `ModalWindows.cs` — Tam ekran interaktif 2D gemi, WASD/sürükle kamera & yakınlaştırma, RimWorld üst kolonist şeridi, bağlamsal denetçi, alt mimari çubuğu, sağ olay kartları ve Görünüm Katmanları (Normal / O₂ / Enerji / Hasar) |

## Proje Yapısı

```text
spaceship-survival-2d/
├── project.godot
├── SpaceshipSurvival2D.csproj
├── SpaceshipSurvival2D.sln
├── icon.svg
├── assets/events/              # Orijinal oyundan aktarılan 19 olay görseli (.jpeg)
├── scenes/
│   ├── Main.tscn               # Ana sahne (SimulationManager + ShipWorld + Camera2D + GameHud)
│   └── ColonistPawn.tscn       # Mürettebat (Pawn) sahnesi
└── scripts/
    ├── Data/
    │   ├── GameTypes.cs        # Tüm enum ve veri modelleri
    │   ├── ModuleCatalog.cs    # 20+ modül tanımı, maliyet, kapasite, renk ve yükseltme bilgisi
    │   ├── TechCatalog.cs      # 31 teknoloji (5 Aşama)
    │   ├── CrewNames.cs        # Mürettebat kimlikleri ve renk paletleri
    │   └── ShipBlueprint.cs    # 46x34 gemi ızgara haritası ve oda yerleşimi
    ├── Core/
    │   ├── AStarPathfinder.cs  # Godot AStarGrid2D tabanlı yol bulma motoru
    │   └── SimulationManager.cs# Ana oyun durumu, saatlik simülasyon, JSON kayıt/yükleme
    ├── World/
    │   ├── ShipWorld.cs        # 2D gemi çizimi, kapı animasyonları, mobilyalar, parçacıklar, tıklama
    │   ├── ColonistPawn.cs     # Otonom RimWorld kolonist yapay zekası ve çizimi
    │   └── CameraController.cs # Kamera kaydırma, imlece yakınlaştırma, kolonist takip
    └── UI/
        ├── GameHud.cs          # Üst kaynak/kolonist şeridi, hız, katmanlar, denetçi, olay günlüğü
        └── ModalWindows.cs     # İnşa, Mürettebat, Teknoloji Ağacı, Radar ve Keşif pencereleri
```

## Çalıştırma

1. **Godot Editör ile:** `/Applications/Godot_mono.app` uygulamasını açın, `spaceship-survival-2d/project.godot` dosyasını içe aktarın ve **F5 (Çalıştır)** tuşuna basın.
2. **Terminal ile derleme doğrulaması:**
   ```bash
   cd spaceship-survival-2d
   dotnet build
   ```
3. **Kontroller:**
   - **Sol Tık:** Kolonist veya oda seç (Boş odaya çift tıkla → İnşa Menüsü)
   - **Sürükle (Sol/Orta/Sağ) veya WASD / Ok Tuşları:** Kamera kaydır
   - **Fare Tekerleği:** İmlece yakınlaştır / uzaklaştır
   - **Space / 1 / 2 / 3:** Duraklat / 1x / 2x / 3x hız
   - **C veya Home:** Kamerayı gemiye ortala
