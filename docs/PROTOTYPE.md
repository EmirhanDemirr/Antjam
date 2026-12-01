# Prototip v0.1 — Sistem Haritası

Oynamak için: `Assets/_Project/Scenes/MainMenu.unity` aç → Play.

## Oyun akışı

1. **Ana menü:** Kiwi girdapta düşüyor, yeşil sarmal çizgiler ve enkaz yukarı akıyor (konsept çizimi).
2. **Giriş:** Kiwi kanatsız şekilde göle düşer (Space ile atlanabilir) → kıyıya yüzer.
3. **Tezgâh (E):** 6 kontrol noktasıyla kanat çizilir, odun/metal/kumaş oranı ayarlanır, statlar canlı hesaplanır, kiwide canlı önizlenir.
4. **Uçuş:** Yeşil partiküller = yükselen akım, kırmızı = çöken. Halka bölgesinde daire çizerek yüksel, duvar çıkıntılarındaki tezgâhlarda checkpoint al / kanadı onar.
5. **Final:** 214 m'yi geçince "PLAYER 1" kiwisi çarpar → "YOU ESCAPED THE VORTEX." → menü.

## Kod haritası (`Assets/_Project/Scripts/`)

| Klasör | Dosya | Ne yapar |
|---|---|---|
| Wind | `WindField.cs` | Girdap = Rankine teğetsel + dikey halka + radyal + Perlin türbülans. **Ana denge ayarları burada.** |
| Wind | `WindVolume.cs` | Level tasarımı için yerel rüzgâr kutusu/küresi (delikli kaya akımı vb.) |
| Wind | `WindParticles.cs`, `VortexSwirlLines.cs` | Rüzgârı görünür yapan partiküller ve sarmal çizgiler |
| Flight | `KiwiController.cs` | Yürüme / yüzme / uçuş. Lift & drag bağıl hava hızıyla, stall, çırpma, dalış, hasar |
| Wings | `WingDesign.cs` | Kanat verisi + materyal sabitleri + `WingStats` (alan, AR, kütle, HP, L/D, CL/CD eğrileri) |
| Wings | `PolygonUtil.cs`, `WingMeshBuilder.cs` | Shoelace alan, kesişim kontrolü, ear-clipping, 3D mesh |
| Wings | `WingRig.cs`, `WingDesignerUI.cs` | Kanat görseli/animasyonu ve tezgâh ekranı |
| Level | `PitGenerator.cs`, `Lake.cs` | Prosedürel çukur (editörde de görünür) ve göl |
| Level | `Workbench.cs`, `DebrisField.cs` | Tezgâh/checkpoint, girdapta dönen enkaz |
| Core | `GameManager.cs`, `CameraRig.cs`, `GameHUD.cs` | Akış, kamera (FOV/yatış/sarsıntı), HUD |
| Audio | `WindAudio.cs` | Ses dosyasız parametrik rüzgâr (body / airflow / whistle) |
| UI | `UIKit.cs`, `MainMenu.cs` | IMGUI yardımcıları, ana menü |
| Editor | `PrototypeSetup.cs` | Sahneleri/prefabları/materyalleri sıfırdan kurar. **Sahneleri ezer, artık çalıştırmayın.** |

## Ölçülen uçuş değerleri (otopilot testi, 1 Ara 2026)

| Şablon | Alan | AR | Kütle | HP | L/D maks | Halkada 25 sn tırmanış (30 m'den) |
|---|---|---|---|---|---|---|
| Dengeli | 0,82 m² | 8,4 | 3,9 kg | 70 | 12,2 | +49 m |
| Süzülücü | 0,77 m² | 17,9 | 3,4 kg | 33 | 17,5 | +60 m |
| Geniş | 1,61 m² | 4,0 | 3,9 kg | 67 | 7,7 | +73 m |
| Zırhlı | 0,65 m² | 6,9 | 4,8 kg | 134 | 12,9 | +9 m |

## Bilinen eksikler (GDD MVP'ye göre)

- UI IMGUI ile yazıldı (hızlı prototip). Final görünüm için uGUI / UI Toolkit'e geçilebilir.
- Built-in render pipeline. Stilize görünüm için URP'ye geçiş kararı sanat tarafının.
- Materyal toplama yok (materyaller sınırsız). Kanat hasarı var ama basit.
- Orta bölgede delikli kaya, dar geçit gibi rota tasarımı henüz yok. Sadece 6 çıkıntı, 1 örnek WindVolume ve enkaz var.
- 2D giriş/final animasyonları yok. Şu an 3D sahne + altyazı + kararma kullanılıyor.
- Ses: sadece prosedürel rüzgâr. Materyal sesleri (gıcırtı, metal rezonansı, kumaş) yok.

## Önerilen iş bölümü (dosya çakışmasını önlemek için)

| Alan | Dosyalar | Sahip |
|---|---|---|
| Uçuş hissi ve fizik dengesi | `Flight/`, `Wind/WindField.cs`, `Core/CameraRig.cs` | ? |
| Kanat tasarım sistemi ve UI | `Wings/`, `UI/`, `Core/GameHUD.cs` | ? |
| Level design | `Level/`, Main.unity (sahne sahibi) | ? |
| Sanat: kiwi modeli, materyaller, çevre | `Art/`, `Prefabs/KiwiVisual.prefab` | ? |
| Ses ve sinematikler | `Audio/`, `GameManager` final/giriş kısmı | ? |
