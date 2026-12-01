# Ses sistemi (Fatih)

Oyunun sesi uçuş fiziğinden gelen değerlerle sürülür (GDD bölüm 9). Sahneye hiçbir şey koymanız gerekmez:
ses yöneticisi her sahnede kendiliğinden açılır. Sizden istenen tek şey, fizik değerlerini bildirmek.

## Prototipe bağlı (hiçbir şey yapmanız gerekmiyor)

`KiwiAudioBridge` her sahnede kendiliğinden açılır, sahnedeki `KiwiController`'ı bulur ve durumunu her fizik
adımında sese bildirir. `KiwiController`, `Main.unity` ve prefab'lar değişmedi.

- Okudukları: hız, `Wind`, `Turbulence`, `Tuck`, `Roll`, kanat tasarımının malzeme oranları, `WingHP`, `WindField`.
- Dinlediği olaylar: `HardImpact`, `Splashed`, `WingsBrokeEvent`, `UnfoldPopped` (pull-up), `WallJumped`.
- Kendi çıkardıkları: kanat çırpma (`Flaps` sayacı düşünce), kalkış, iniş, tezgâh ekranı (`WingDesignerUI.IsOpen`).
- Prototipin `WindAudio` bileşenini çalışırken **kapatır** (iki rüzgâr üst üste çalmasın diye). Dosya duruyor;
  silmek isterseniz sahne sahibi kaldırabilir.

Not: sonic burst ve near miss artık oyunda var (`docs/MOVES.md`, `KiwiMoves`); sesleri oradan çağrılıyor ve aşağıdaki
yedek tetikleme kendiliğinden devre dışı kalıyor. `KiwiMoves` kapatılırsa yeniden devreye girer.

**Oyun çağırmıyorsa köprünün kendiliğinden tetikledikleri** (`FlightAudioSettings` > "Oyun henüz çağırmıyorsa"):

| Ses | Köprü şimdilik nasıl tetikliyor | Oyun mekaniği gelince |
|---|---|---|
| Sonic gerilimi ve patlaması | Bağıl hava hızı eşiği geçince (`sonicSpeed`), tekrar kurulması için `sonicRearmSpeed` altına düşmeli | `FlightAudio.SetSonicCharge(0..1)` ve `FlightAudio.SonicBurst()` çağırın; köprününki kendiliğinden kapanır |
| Near miss vınlaması | Hızlı uçarken yanından, altından ya da üstünden `nearMissDistance` içinde bir engel geçince | `FlightAudio.NearMiss(side)` çağırın; köprününki kendiliğinden kapanır |

## Yeni mekaniklerin sesleri (KIWIND)

Hepsi koddan üretilir; aynı adda bir kayıt `Audio/SFX` içine gelirse onun yerine kayıt çalar.

| Çağrı | Ses | Kayıt adı |
|---|---|---|
| `FlightAudio.SetSonicCharge(0..1)` | Patlamadan önce yükselen basınç ve tonal gerilim | |
| `FlightAudio.SonicBurst()` | Çift vuruşlu patlama, geniş kuyruk; ardından rüzgâr bir an çekilir | `sonic_burst` |
| `FlightAudio.FalconStrike(power)` | Keskin hava yarılması | `falcon_strike` |
| `FlightAudio.Impact(speed, position)` | Tok çarpma; kanat da cevap verir (odun çatırtısı, metal çınlaması) | `kiwi_hit` |
| `FlightAudio.PullUp(power)` | Basınçlı hava, kanat gerilmesi | `pull_up` |
| `FlightAudio.NearMiss(side, power)` | Kulağın yanından geçen kısa vınlama | `near_miss` |
| `FlightAudio.Boost(power)` | Wind ring / slingshot: yükselen fırlatma sesi | `boost` |
| `FlightAudio.Combo(step)` | Her adımda bir nota yükselen çan (kayalarla aynı gamda) | `combo_note` |
| `FlightAudio.ComboBreak()` | Notanın aşağı kayıp sönmesi | `combo_break` |
| `FlightAudio.WingBreak()` | Kanadın kırılması, kumaşın yırtılması | `wing_break` |
| `FlightAudio.Splash(power)`, `FlightAudio.Land(power)` | Suya düşüş, iniş | `splash`, `kiwi_land` |

G-force stresi (odun gıcırtısı, metal rezonansı) ve dalış hızlanması ayrı çağrı istemez: ivmeden ve hızdan kendiliğinden gelir.

Müzik katmanları artık **Combo** ve **SonicCharge** değerlerine de bağlanabilir (hız ve yükseklik zaten vardı):
hızlandıkça perküsyon, combo yükseldikçe bas gibi.

## Kayıtlar (Fatih'in `~/Desktop/VortexGameAudio` klasöründen, 1 Ara 2026)

Orijinaller değişmedi; projeye kopyaları alındı (`Assets/_Project/Audio/SFX/`).

| Dosya (projede) | Kaynak | Nerede çalar | Not |
|---|---|---|---|
| `pull_up.wav` | `claw_airhit_audio2_big.wav` | Dalıştan sonra Shift bırakılınca (ilk güçlü kanat vuruşu) | Sentezdeki pull-up sesinin yerine. Sondaki 334 ms sessizlik kesildi |
| `wing_dash.wav` | `dash_audio.wav` | Yerden havalanış; W ile itkiye başlarken ilk vuruş (daha kısık) | Yavaş ilk 120 ms kesildi, 12 ms giriş yumuşatması: tepe noktası 360 ms yerine 240 ms'de |
| `sonic_sub.wav` | `sonic_ses_sonrasi_tatminedicibass_audio.wav` | Sonic burst'ün altında; falcon strike'ta daha kısık | Sentez patlamasının yanında çalar (yerine değil); sentez %75'e iner. 1,2 sn içinde iki kez çalmaz |

Seviyeler (olay dosyalarında, `Audio/Events/`): `pull_up` 0,62-0,70; `wing_dash` 0,80-0,90; `sonic_sub` 0,60 (perde rastgeleliği yok).
`boyutsal_kesiş_sesi.wav` aynı klasörde duruyor, kullanılmadı.

**Sonic öncesi yükseliş** (sentez, `MomentSynthCore`): iki akortsuz testere dişi ve bir beşli, açılan rezonanslı bir filtreden
geçer; dolum arttıkça iki oktav tırmanır, titreşimi hızlanır, üstünde yukarı süpüren bir hışırtı ve altında alçak bir kabarma
vardır. Tam dolumda −16 dB RMS (patlama −9). `FlightAudioSettings` > moments > `sonicCharge` ile seviyesi ayarlanır.

## Geliştiriciler için: bağlamak 3 satır

Prototipteki `KiwiController` için gerekmez (köprü yapıyor). Başka bir uçan nesne, yeni bir kontrolcü ya da
ikinci oyuncu için:

**Yol 1, kodla (önerilen).** Uçuş kontrolcüsünün `FixedUpdate`'inde:

```csharp
using Antjam.Audio;

FlightAudio.Report(new FlightAudioState {
    position   = rb.position,
    velocity   = rb.linearVelocity,   // dünyaya göre hız (m/s)
    wind       = wind,                // oyuncunun bulunduğu yerdeki rüzgâr vektörü (m/s)
    turbulence = turbulence01,        // 0..1
    grounded   = grounded,            // yerdeyken true
    dive       = diving ? 1f : 0f,    // Shift ile kanat kapatma (yoksa hiç yazmayın)
    bank       = bank,                // -1..1 yatış (yoksa hiç yazmayın)
});
```

Bağıl hava hızını (`velocity - wind`), yükselen havayı (`wind.y`), girdap gücünü (`|wind|`) ve kanat yükünü
(ivmeden) ses tarafı kendi hesaplar. Ayrıca bir şey göndermeniz gerekmez.

**Yol 2, kodsuz.** Oyuncunun Rigidbody'sine `FlightAudioProbe` bileşenini ekleyin. Hızı kendisi okur.
Rüzgâr için ya bileşenin `wind` / `turbulence` alanlarını yazın ya da rüzgâr alanınızı bir kez tanıtın:

```csharp
FlightAudio.WindAt = position => windField.Sample(position);   // delikli kayalar da bunu kullanır
```

**Diğer çağrılar** (hepsi isteğe bağlı, ses dosyası olmasa da hata vermez):

| Çağrı | Ne zaman |
|---|---|
| `FlightAudio.SetWing(wood, metal, fabric)` | Kanat tezgâhta tamamlanınca. Oran olarak: `(40, 20, 40)` ya da `(0.4, 0.2, 0.4)` |
| `FlightAudio.SetDamage(0..1)` | Kanat hasarı değişince |
| `FlightAudio.SetAltitudeRange(bottomY, topY)` | Bölüm açılırken bir kez: çukurun dibi ve çıkışın Y değeri (müzik katmanları buna göre açılır) |
| `FlightAudio.SetCrafting(true/false)` | Tezgâh ekranı açılıp kapanınca (rüzgâr geri çekilir) |
| `FlightAudio.Flap()` | Space ile kanat çırpınca |
| `FlightAudio.Impact(speed, position)` | Oyuncu bir şeye çarpınca |
| `FlightAudio.Play(Sfx.CraftBuild)` | Tek seferlik sesler. Kimlikler `Sfx` sınıfında |

**Delikli kaya:** kaya prefab'ına `WindWhistleRock` ekleyin, `degree` alanına 0-9 arası bir nota verin.
Rüzgâr üzerinden geçtikçe o notada ıslık çalar (3B, ses dosyası gerekmez). Rüzgârı `FlightAudio.WindAt`'ten okur.

Okuyabileceğiniz değerler (UI, VFX için): `FlightAudio.Speed01`, `FlightAudio.Vortex01`, `FlightAudio.Altitude01`.

## Nasıl çalışıyor

- **Rüzgâr ve kanat sesi koddan üretilir** (`WindSynthCore`), ses dosyası yoktur. 9 katman:
  girdap gövdesi, hava akışı, ıslık, kumaş çırpınması, odun gıcırtısı, metal tınlaması, hasar tıkırtısı,
  yükselen hava, kanat çırpma. Hangi katmanın ne kadar duyulacağını kanadın malzeme oranları ve fizik belirler.
- **Müzik katmanlıdır**: bütün katmanlar aynı anda başlar, yükseklik (ya da hız, türbülans, tezgâh) arttıkça açılır.
- **Tek seferlik sesler** `Assets/ThirdParty/GameAudioToolkit` üzerinden çalar (Fatih'in kendi araç seti).

| Dosya | Görevi |
|---|---|
| `Scripts/Audio/FlightAudio.cs` | Oyunun çağırdığı API |
| `Scripts/Audio/FlightAudioDirector.cs` | Kendiliğinden açılan yönetici: sentez, döngüler, müzik |
| `Scripts/Audio/WindSynthCore.cs` | Rüzgâr ve kanat sentezi (Unity'siz saf C#) |
| `Scripts/Audio/MomentSynthCore.cs` | Anlık seslerin sentezi (sonic burst, strike, çarpma, combo...) |
| `Scripts/Audio/KiwiAudioBridge.cs` | Prototipin `KiwiController`'ını sese bağlayan köprü |
| `Scripts/Audio/FlightAudioSettings.cs` | Ayar dosyasının tanımı |
| `Scripts/Audio/FlightAudioProbe.cs` | Kodsuz bağlama bileşeni |
| `Scripts/Audio/WindWhistleRock.cs` | Islık çalan kaya |
| `Scripts/Audio/FlightAudioTestBench.cs` | Test paneli (yalnızca `Sandbox_Fatih` sahnesinde görünür) |
| `Scripts/Editor/FatihAudioSetup.cs` | Tools > Fatih > Ses Kurulumu (yenile) |
| `Audio/Resources/FlightAudioSettings.asset` | Bütün ayarlar (Play sırasında canlı değişir) |

## Fatih için: dinlemek ve ayarlamak

1. `Assets/_Project/Scenes/Sandbox/Fatih/Sandbox_Fatih.unity` sahnesini aç, Play'e bas.
2. Soldaki panelde fizikten gelecek her değerin bir kaydırıcısı var. "Oto uçuş" 40 saniyelik bir uçuşu
   (süzülme, dalış, toparlama, yükselen hava, türbülans) kendisi oynatır.
3. Seviyeler ve tınılar: `Audio/Resources/FlightAudioSettings` > **synth**. Play sırasında değiştir, anında duyulur.
   Play'den çıkınca değerler kalır (asset olduğu için).

**Kendi kayıtlarını eklemek:**

- Tek seferlik ses: dosyayı `Assets/_Project/Audio/SFX/` içine at, **Tools > Fatih > Ses Kurulumu (yenile)**.
  Dosya adı kimliktir: `wing_flap_01.wav`, `wing_flap_02.wav` tek bir `wing_flap` sesinin varyasyonları olur.
- Bir sentez katmanının yerine kayıt döngüsü: `FlightAudioSettings` > **loops** listesine ekle
  (katman, klip, seviye, hıza göre perde). `replaceSynth` açıksa sentezin o katmanı susar.
- Müzik katmanı: aynı uzunlukta ve tempoda döngüler. `FlightAudioSettings` > **music** listesine ekle,
  neye göre açılacağını (`drive`) ve aralığını (`inFrom`, `inTo`) ver.
- Kayaların tonu: `rockRootHz` ve `rockScale` (varsayılan La minör pentatonik). Müziğin tonuna göre ayarla.

### Beklenen ses kimlikleri

Bu adlarda dosya geldiği anda oyunda çalar (çağrılar hazır olduğunda). Olmayan ses sessizce atlanır.

| Kimlik | Ne | Not |
|---|---|---|
| `wing_flap` | Kanat çırpma | Sentezde hazır; kayıt gelirse üstüne biner |
| `wing_open`, `wing_close` | Kanat açma, dalış için kapatma | |
| `wing_stall` | Tutunma kaybı | |
| `wing_crack`, `wing_break` | Hasar adımı, kanadın kırılması | |
| `kiwi_land`, `kiwi_step`, `kiwi_hit` | İniş, adım, çarpma | 3-5 varyasyon |
| `kiwi_happy`, `kiwi_scared`, `kiwi_effort` | Kiwi'nin sesleri | Karakterin sevimliliği burada |
| `craft_open`, `craft_close` | Tezgâh ekranı | |
| `craft_point_grab`, `craft_point_drop` | Kanat noktasını tutma, bırakma | |
| `craft_material` | Malzeme oranı kaydırıcısı | Kısa tık |
| `craft_build` | Kanadın tamamlanması | |
| `pickup_wood`, `pickup_metal`, `pickup_fabric` | Malzeme toplama | |
| `ui_hover`, `ui_click`, `ui_back` | Arayüz | |
| `checkpoint` | Platforma varış | |
| `escape_stinger` | Çıkışa ulaşma | |
| `player1_hit` | Finaldeki çarpma | |

## Durum

Çalışıyor ve denendi (editörde, Play modunda, macOS):

- Sandbox'ta: yönetici, rüzgâr sentezinin 9 katmanı, sonda, kayalar, müzik katmanları (deneme tonlarıyla),
  kayıt döngüsü, tezgâh modu.
- `Main` sahnesinde otopilotla: köprü kiwi'yi buluyor, giriş düşüşü ve suya düşüş, süzülme, kanat çırpma,
  kapalı kanatla dalışta gerilim ve 31 m/s'de sonic burst (ardından rüzgâr çekiliyor), dalıştan çıkışta pull-up,
  duvarın yanından geçerken near miss, duvara çarpma ve kanat kırılması. Konsolda hata yok.

Ölçüm (1 Ara 2026, otopilot): kapalı kanatla tam yükseklikten dalışta ulaşılan en yüksek bağıl hız dört şablonda
da 32-33 m/s, buna 5-6 saniyede ulaşılıyor. Köprünün sonic eşikleri buna göre: gerilim 24, patlama 31,
yeniden kurulma 22 m/s. Uçuş dengesi değişirse `FlightAudioSettings`'ten ayarlanır.

Henüz kulakla ayarlanmadı; seviyeler ölçümle dengelendi. Klavyeyle gerçek bir oynanışta denenmedi.
Falcon strike, boost (rüzgâr halkası) ve combo artık oyunda: `docs/MOVES.md`.
Projede henüz ses dosyası yok: müziğin tamamı ve istenirse seslerin kayıt sürümleri bekleniyor.
