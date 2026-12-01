# Antjam

Game jam projesi. Unity **6000.6.11f1** ile geliştiriliyor.

**Takım:** Emir · Furkan · Emirhan · Fatih · Aysu

## İlk kurulum (herkes bir kez yapar)

1. **Unity Hub** üzerinden tam olarak **6000.6.11f1** sürümünü kurun. Farklı sürümle açmayın, yoksa projeyi yükseltir ve herkesle çakışır.
2. **Git LFS** kurulu olsun: `git lfs version`
3. Repoyu klonlayın ve kendi branch'inize geçin:
   ```powershell
   git clone <REPO_URL> Antjam
   cd Antjam
   powershell -ExecutionPolicy Bypass -File tools\setup-git.ps1
   git switch dev/<adiniz>      # örn. dev/aysu
   ```
4. Unity Hub → **Add project from disk** → `Antjam` klasörü.
5. Kendi sandbox sahnenizi açın: `Assets/_Project/Scenes/Sandbox/<Adınız>/Sandbox_<Adınız>.unity`

`setup-git.ps1` Unity Smart Merge (sahne/prefab çakışmalarını çözen araç) ve LFS ayarlarını yapar. Bunu atlarsanız sahne merge'leri bozulur.

## Klasör yapısı

```
Assets/
  _Project/            ← bizim her şeyimiz burada
    Art/               Sprites, Models, Materials, Animations, VFX
    Audio/             Music, SFX
    Prefabs/
    Scenes/
      Main.unity       ← oyunun gerçek sahnesi (sahiplik kuralına tabi)
      Sandbox/<Ad>/    ← herkesin kendi deneme sahnesi, istediğinizi yapın
    Scripts/           Core, Gameplay, UI, Editor
    Data/              ScriptableObject'ler
    UI/
  ThirdParty/          ← Asset Store / dış paketler
```

Çalışma kuralları için: **[docs/WORKFLOW.md](docs/WORKFLOW.md)**

## Ayarlar ekranı (Emir, `dev/emir`)

Ana menüde **AYARLAR** butonu, oyun içinde **Esc → Ayarlar**. Ayarlar açıkken Esc önce ayarları kapatır.

| Bölüm | Ayarlar |
|---|---|
| Ses | Ana ses, müzik, efektler, rüzgâr |
| Kontrol | Fare hassasiyeti (0,5–8, varsayılan 3), Y eksenini ters çevir, fareyle nişan (F2 ile aynı ayar) |
| Görüntü | Çözünürlük ve tam ekran ("Görüntüyü uygula" ile, sadece build'de etkili), grafik kalitesi, VSync |

Değerler `PlayerPrefs`'te (`antjam.settings.*`) saklanır ve her sahne açılışında kendiliğinden uygulanır; sahneye bir şey eklemek gerekmez.
Kod: `Assets/_Project/Scripts/UI/SettingsMenu.cs` (statik, IMGUI). Çizmek için `UIKit.Begin()` sonrası `SettingsMenu.Draw()`, açmak için `SettingsMenu.Open()`.

**Takıma not:** Ses sisteminize yeni bir kanal eklerseniz `SettingsMenu.Apply()` içine bağlayın.
Değişen ortak dosyalar: `GameManager.cs` (Esc ayarları önce kapatır), `GameHUD.cs` (duraklatmada Ayarlar butonu),
`MainMenu.cs` (Ayarlar butonu), `WindAudio.cs` (`volumeScale` çarpanı). Merge ederken bu dosyalarda çakışma olabilir.
