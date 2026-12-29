# Varlık Envanteri, Boyut ve Telif / Lisans Denetimi

## 1. Godot 2D Projesi (`spaceship-survival-2d/assets/`)

| Varlık Grubu | Adet | Çözünürlük & Format | Disk Boyutu | Optimizasyon Durumu | Lisans / Köken Durumu |
| :--- | :---: | :--- | :---: | :--- | :--- |
| `assets/events/*.jpeg` | 19 | `1280×720` JPEG (q85) | **7.3 MB** | `2752×1536` (79 MB) → `1280×720` (7.3 MB) optimize edildi; orijinaller `assets_raw/events/` içinde saklandı | **DOĞRULANMADI / KULLANICI GİRDİSİ GEREKLİ** |
| `assets/sprites/crew_spritesheet_4x6.png` | 1 | `1024×1536` RGBA PNG | ~0.6 MB | Şeffaf arka plan, 4×6 `256×256` sabit çapa | AI üretimi + özel Godot RGBA post-process (Steam AI beyanı gerekli) |
| `assets/sprites/crew_modular_parts_4x4.png` | 1 | `1024×1024` RGBA PNG | ~0.4 MB | Şeffaf arka plan, 4×4 `256×256` nötr gri taban | AI üretimi + özel Godot RGBA post-process (Steam AI beyanı gerekli) |
| `assets/shaders/crew_tint.gdshader` | 1 | Godot Shading Language | <1 KB | Koyu dış çizgileri koruyan hafif palette-tint shader | Orijinal proje kodu |
| `icon.svg` | 1 | SVG | ~1 KB | Vektör | Orijinal proje kodu |
| Ses / Müzik (`*.ogg`, `*.wav`) | **0** | — | 0 MB | **EKSİK** — Çıkış öncesi CC0/lisanslı ses paketi önerilir | **DOĞRULANMADI / KULLANICI GİRDİSİ GEREKLİ** |
| Özel Yazı Tipi (`*.ttf`, `*.otf`) | **0** | Godot FallbackFont (MSDF) | 0 MB | Çalışır durumda; ticari sürümde açık lisanslı (SIL OFL) özel font önerilir | Godot Engine MIT |

## 2. Kök Web Prototipi Notu (`../src`, `../public`)
Aşağıdaki öğeler yalnızca üst klasördeki eski web prototipinde bulunur ve Godot/Steam paketine **dahil edilmez** (`spaceship-survival-2d` bağımsızdır):
- `../src/store/gameStore.ts` (satır 932 ve 1131): 2 adet harici `https://images.unsplash.com/...` URL'si (Godot projesine taşınmadı).
- `../src/assets/vite.svg`, `react.svg`, `hero.png`: Vite/React şablon artıkları (Godot projesine taşınmadı).
