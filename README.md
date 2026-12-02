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
| Fare | Hassasiyet (0,5–8, varsayılan 3), Y eksenini ters çevir, fareyle nişan (F2 ile aynı ayar) |

Şimdilik bilerek basit tutuldu (ses + fare); görüntü ayarları sonra eklenebilir.

Değerler `PlayerPrefs`'te (`antjam.settings.*`) saklanır ve her sahne açılışında kendiliğinden uygulanır; sahneye bir şey eklemek gerekmez.
Kod: `Assets/_Project/Scripts/UI/SettingsMenu.cs` (statik, IMGUI). Çizmek için `UIKit.Begin()` sonrası `SettingsMenu.Draw()`, açmak için `SettingsMenu.Open()`.

**Takıma not:** Ses sisteminize yeni bir kanal eklerseniz `SettingsMenu.Apply()` içine bağlayın.
Değişen ortak dosyalar: `GameManager.cs` (Esc ayarları önce kapatır), `GameHUD.cs` (duraklatmada Ayarlar butonu),
`MainMenu.cs` (Ayarlar butonu), `WindAudio.cs` (`volumeScale` çarpanı). Merge ederken bu dosyalarda çakışma olabilir.

## Hub'a otomatik konma, kamera geçişi, yerde kanat animasyonu (Emir, `dev/emir`)

- **Hub'a otomatik konma** (`Level/HubAutoLand.cs`, kiwiye kendiliğinden eklenir): kanatlı kiwi daha önce konmadığı bir hub'ın
  checkpoint alanına (yatayda `checkpointRadius`, platformun 1 m altı – `checkpointAbove` üstü) girince kontrol 0,7–1,8 sn alınır,
  kiwi o anki hızından başlayan yumuşak bir eğriyle tezgâhın önüne konar. Bu sırada rüzgâr etkilemez (Scripted mod).
  Konulan / üstünde yürünen hub tekrar tetiklemez; R veya tezgâh ekranı konuşu iptal eder.
- **Kamera geçişi** (`Core/CameraRig.cs`): hava ↔ yer kamerası arasında `modeBlendTime` (0,7 sn) süren yumuşak geçiş; Scripted mod
  havadaki kamerayla izlenir. Respawn ve tezgâh dönüşünde geçiş yok (doğrudan kiwinin arkası). 0 = eski anlık geçiş.
- **Yerde kanat animasyonu** (`Wings/WingRig.cs`, "Yerde / yürürken" ayarları): yerde/suda kanatlar hafif toplanıp sarkar, adımlarla
  inip kalkar, dururken nefes alır gibi oynar. Sadece `rightPivot` / `leftPivot`'u döndürür; **yeni kiwi modelinde bu iki pivot
  omuzlara konduğu sürece aynen çalışır**. `groundAnimation` kapatılınca eski davranış.
- **Enerji (stamina) çubuğu** (`Gameplay/Moves/MovesHud.cs`): kanat takılıyken yerde de görünür, daha kalın ve alt kenardan yukarıda.

**Takıma not:** Değişen ortak dosyalar: `KiwiController.cs` (`wingRig.SetGroundMotion` çağrısı), `CameraRig.cs`, `MovesHud.cs`, `WingRig.cs`.
Merge ederken bu dosyalarda çakışma olabilir.

## Çarpışmalarda kamera kesilmesi düzeltmesi (Emir, `dev/emir`)

- `Core/CameraRig.cs`: kiwi bir karede hızının açıklayamayacağı kadar yer değiştirirse (kayadan dışarı itilme vb.) kamera farkı emip
  `jumpSmoothTime` (0,25 sn) içinde yumuşakça yetişir. `jumpMaxDistance` (12 m) üstü sıçramalar ışınlanma sayılır, doğrudan geçer.
- `Gameplay/Moves/MovesFx.cs`: `FovPunch` artık FOV'u tek karede değil ~0,08 sn'de açar (bütün çarpma/sonic/falcon efektleri).

## Malzeme dengesi, gagalama, kanat boyama, göle dağılan düşüş (Emir, `dev/emir`)

- **Malzeme terazi dengesi** (`Wings/WingDesign.cs` → `WingMaterials` tablosu): metal hızlı ivmelenir (itki 1,5×) ama çabuk yorar
  (enerji 1,7×), kayada az sersemler ve kayayı kolay kırar; kumaş yavaş ivmelenir ama idareli (enerji 0,6×), süzülürken havada asılı
  kalır, çeviktir; odun dengeli. Uygulandığı yerler: `FlightAssist.cs` (itki/enerji/süzülme), `KiwiController.cs` (dönüş),
  `RockObstacle.cs` (sersemleme/kırma). Tezgâhta "MALZEME DENGESİ" çubukları.
- **Gagalayarak toplama** (`Survival/PeckHarvest.cs`, kiwiye kendiliğinden eklenir): yerdeyken sol tık → gaga; ağaç 4, saz 2,
  hurda 2 vuruşta toplanır. E ile toplama aynen çalışır. **`Inventory.Unlimited` varsayılanı artık `false`**: malzemeler toplanıp
  kanat yaparken harcanıyor (test için F4 hâlâ sınırsız modu açar).
- **Kanat boyama ve yazı** (`Wings/WingPaint.cs`): tezgâhta ŞEKİL / BOYA / YAZI sekmeleri. 6 renk kalıbı, fırça/silgi/kova/şerit,
  12 karakterlik 5×7 piksel yazı (Türkçe harfler dahil). Boya ve yazı oyunda kanat dokusu olarak görünür; yazı sol kanatta aynalanır.
  Kanatlar siyah-beyaz filtreden sonra çizilir, boyalar renkli kalır (`WingPaint.KeepColorsInBW`). Kanat UV'si boya ızgarasıyla hizalandı.
  Akış adım adım: Şekil → Boya → Yazı → Yap ve tak (Enter / büyük buton bir sonraki adıma geçer).
- **Göle dağılan düşüş**: oyuncu (`GameManager.introLandingSpread`) ve koloni kiwileri (`KiwiColony.fallSpread`) artık göl
  merkezine değil gölün rastgele bir yerine düşer. 0-0 = eski davranış.

**Takıma not:** Değişen ortak dosyalar: `FlightAssist.cs`, `KiwiController.cs`, `RockObstacle.cs`, `WingDesign.cs`, `WingDesignerUI.cs`,
`WingRig.cs`, `WingMeshBuilder.cs`, `Harvestable.cs`, `Inventory.cs`, `KiwiColony.cs`, `KiwiNPC.cs`, `GameManager.cs`.

## Menü dalışı ve yardım metinleri (Emir, `dev/emir`)

- Ana menüde "Oyna" sonrası dalış: yoldaki ağaçlar gizlenir, kamera zeminin içine girmez, kiwi zemine ya da çukurun ağzına
  yaklaşınca erken kararır (`MainMenu.cs`, `MenuSlopeBackground.HeightAboveGround / HideTreesNear`).
- F1 kontroller ve "Nasıl Oynanır": gagalama, fare/klavye modu (W/Q itki, S/sağ tık süzül, sol tık hedef, F2) eklendi.
- Gagalama suda da çalışır (sazlar kıyıda).
- Kanat tasarımı (Şekil): kenara tıkla → yeni nokta (3–16 nokta), sağ tık → noktayı sil; SIFIRLA tezgâh açıldığındaki kanada döner.

## İlk kanat ve eğitim akışı (Emir, `dev/emir`)

- Tezgâhta ilk E: Usta'nın hediye kanadı panel açılmadan takılır (`Onboarding.GiftPending`, `GameManager` tezgâh istemi).
- Uçuş eğitimi ikiye bölündü (`MovesTutorial`): temel adımlar (nişan, çırp, süzül) hediye kanatla; bitince
  `MovesTutorial.BasicsFinished`. Dalış bölümü (kapat-dal, burst, fırla, strike, halka) yeni kanatla
  `tutorialDiveHeight` yüksekliğine çıkınca kendiliğinden başlar.
- Temel eğitimden `Onboarding.freeFlightSeconds` (5 sn) sonra hediye kanat havada dağılır; inince Usta malzemelerin işini
  anlatır, yakındaki birer ağaç/hurda/saz işaretlenir (ODUN/METAL/KUMAŞ), toplanınca gerçek tasarım için tezgâha yönlendirilir.
- Usta'nın konuşma kutusu ekranın altına indi (takas istemiyle çakışmasın), takas/duraklatma sırasında bekler.
- Kanat tasarımında yetmeyen malzeme satırı kırmızı.
- Çukurdaki süzülen kaya sayısı 26 → 32 (`FloatingRocks.count`).

**Takıma not:** Değişen ortak dosyalar: `Onboarding.cs`, `MovesTutorial.cs`, `GameManager.cs`, `WingDesignerUI.cs`, `FloatingRocks.cs`.

## Diyaloglar, emojiler, tezgâh kuralları, checkpoint ikmali (Emir, `dev/emir`)

- Usta ve tüccar diyalogları kısaldı (hafif mağara adamı, tatlı); her sözün üstünde ilgili emojiler (`EmojiStrip`,
  malzeme ikonları dahil; `icon_metal.png` yok, yerine gri pul çizilir). Usta'nın büyük konuşmaları ikişer satır.
- Usta'nın ilk konuşması geçilemez ve bitene kadar kiwi kalkamaz. Hediye kanat kopana kadar tezgâh açılmaz
  (`Onboarding.BenchLocked`).
- Eğitimin devamı ("YÜKSEL" → dalış adımları) ana kanat yapılıp ilk kalkışta başlar (`MovesTutorial.WaitForMainWing`).
- Tezgâh / takas Esc ile kapanınca aynı karede duraklatma menüsü açılmaz.
- Başlangıç dışındaki her tezgâhın yanında küçük birer kütük yığını, hurda ve saz (1'er birim, yeniden çıkar):
  `ResourceField.PlaceBenchSupplies`. `Harvestable.pickup`: basılı tutma/devrilme olmadan anında alınan parça.

**Takıma not:** Değişen ortak dosyalar: `Onboarding.cs`, `CraftsmanKiwi.cs`, `KiwiTrader.cs`, `TradeUI.cs`, `WingDesignerUI.cs`,
`MovesTutorial.cs`, `GameManager.cs`, `ResourceField.cs`, `Harvestable.cs`, `PeckHarvest.cs`.
