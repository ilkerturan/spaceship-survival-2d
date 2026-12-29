# Steamworks & Steam Direct Entegrasyon Rehberi

Bu proje **bağımsız (Standalone)** çalışacak şekilde tasarlanmıştır (`IPlatformService` → `StandalonePlatformService`). Steam Direct AppID'ni aldıktan sonra Steamworks entegrasyonunu sıfır mimari kırılma ile etkinleştirebilirsin.

## 1. Steam Direct AppID & SDK Seçimi (`DOĞRULANMADI / KULLANICI GİRDİSİ GEREKLİ`)
1. Steamworks Partner panelinden resmi **AppID** ve platform **Depot ID**'lerini al.
2. C# Steamworks kütüphanesi olarak `Facepunch.Steamworks` (önerilen, modern C#) veya `Steamworks.NET` paketini `SpaceshipSurvival2D.csproj` içine yalnızca `STEAM_BUILD` koşuluyla ekle:
   ```xml
   <ItemGroup Condition="$(DefineConstants.Contains('STEAM_BUILD'))">
     <PackageReference Include="Facepunch.Steamworks" Version="2.3.3" />
   </ItemGroup>
   ```
3. `scripts/Platform/SteamPlatformService.cs` içindeki `TODO (Steamworks SDK)` satırlarını aç ve `PlaceholderAppId` değerini kendi resmi AppID'n ile değiştir.
4. Yerel test için proje klasörüne geçici `steam_appid.txt` oluştur (`.gitignore` tarafından hariç tutulur; **Steam deposuna yükleme**).

## 2. Steam Auto-Cloud Kayıt Yolları
Steamworks → **Steam Cloud → Auto-Cloud** ayarlarına aşağıdaki yolları ekle:

| Platform | Root | Subdirectory | Pattern |
| :--- | :--- | :--- | :--- |
| **Windows** | `WinAppDataRoaming` | `Godot/app_userdata/Uzayda Hayatta Kal 2D` | `*.json` |
| **macOS** | `MacAppSupport` | `Godot/app_userdata/Uzayda Hayatta Kal 2D` | `*.json` |
| **Linux / SteamOS** | `LinuxXdgDataHome` | `godot/app_userdata/Uzayda Hayatta Kal 2D` | `*.json` |

## 3. Steam Başarımları (Achievements)
Steamworks → **Stats & Achievements** ekranında `scripts/Platform/AchievementIds.cs` içinde tanımlı 12 API kimliğini birebir oluştur:
`ACH_FIRST_MODULE`, `ACH_FIRST_UPGRADE`, `ACH_FIRST_TECH`, `ACH_TIER5_TECH`, `ACH_SURVIVE_24H`, `ACH_SURVIVE_168H`, `ACH_ZERO_DEATHS_72H`, `ACH_HEAL_COLONIST`, `ACH_REPEL_PIRATES`, `ACH_FIRST_EXPEDITION`, `ACH_EXPAND_HULL`, `ACH_REACH_NEW_EARTH`.

## 4. Build & SteamPipe Yükleme Komutları
```bash
# 1. Doğrulama
./tools/verify_release.sh

# 2. Standalone release build
./tools/build_release.sh all

# 3. Steam etkin build (SDK eklendikten sonra)
./tools/build_release.sh all --steam
```
Çıktılar `builds/windows/`, `builds/linux/` ve `builds/macos/` altına üretilir; SteamPipe `steamcmd` ile ilgili Depot ID'lere yüklenir.
