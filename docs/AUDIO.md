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

## Müzik, kiwi sesleri, buton (Fatih'in `VortexGameAudio/newaudios` klasöründen, 2 Ara 2026)

Orijinaller değişmedi. Projeye kopyaları alındı: sesler `Audio/SFX/`, müzikler `Audio/Music/`.
Oyun kodunda hiçbir şey çağrılmıyor; hepsi kendiliğinden bağlanıyor (`AdaptiveMusic`, `GameVoices`, `KiwiAudioBridge`).

### Müzik: enerji seviyeleri (`AdaptiveMusic`)

Bütün stem'ler 150 BPM, Do minör, 1,6 sn'lik ölçü. Set değişimi **çalan setin bir sonraki ölçü çizgisinde** olur
(en çok 1,6 sn bekler): yeni set o örnekte başlar, eskisi 0,4 sn'de söner.

| Seviye | Set (dosyalar) | Ne zaman |
|---|---|---|
| Menü | `menu_theme.mp3` (The Bird's Descent) | `MainMenu` sahnesi |
| Zemin | `ground_theme.mp3` (203 sn, orman sesiyle açılır) | Baştaki düşüşten itibaren ve yerdeyken hep, kısık. Uçuşta duraklar, inişten sonra kaldığı yerden sürer. Her yeni koşuda baştan başlar |
| 0 sakin | `first_*` (6 ölçü: synth_reverb, synth, bass, drums) | Yalnızca uçuştan inişte, 20 sn (`musicCooldownSeconds`); sonra zemin parçasına dönülür |
| 1 uçuş | `high_a_*` ve `high_b_*` (16'şar ölçü: drums, bass, synth) | Kanatla 0,8 sn havada kalınca. İki set sırayla çalar: her girişte öbürü, ayrıca 2 turda bir değişir |
| 2 doruk | `max_*` (8 ölçü: drums, bass) | Sonic dolumu %64'ü geçince, sonic burst, falcon strike, combo 3+. En az 12,8 sn (bir tur) çalar |

- **Sakin setin katmanları kiwi'nin hareketine göre açılır:** dururken reverb'lü synth ve synth; yürürken bass ve davul.
- **Yere inince** 3 sn sonra sakin sete, ondan 20 sn sonra zemin parçasına dönülür. Atölye ya da takas açılırsa doğrudan
  zemin parçası çalar. `musicCooldownSeconds` 0 yapılırsa sakin set hiç çalmaz.
- **Zemin parçası** menü müziğinden yaklaşık 9 dB kısıktır (`groundMusicGain` 0,45). Zemin parçası atanmazsa (boş) yerde
  eskisi gibi sakin set çalar.
- **Sonic burst ve strike anında** müzik kısa süre çekilir (%45, 1,2 sn'de geri gelir) ki vuruş duyulsun.
- `max` setinde synth yok (kaynakta da yok). `high_b`'nin synth'i doruğa taşınabilir: `FlightAudioSettings` > Music Sets >
  max > synth > gain (şimdi 0).
- Combo ve kaya notaları Do minör pentatoniğe çekildi (`rockRootHz` 261,63).
- Ayarlar `FlightAudioSettings` asset'inde, "Müzik setleri" başlığı altında (eşikler, bekleme süreleri, set ve stem seviyeleri).
- Stem'ler projeye 16 bit olarak alındı (kaynak 24 bit; boyut 57 MB yerine 38 MB). Unity'de Vorbis, bellekte sıkıştırılmış.
- Zorlamak için (test, sinematik): `FlightAudio.Mood = MusicMood.Peak;` (geri almak: `MusicMood.Auto`).

### Kiwi sesleri (`GameVoices`, `KiwiAudioBridge`)

| Ses (projede) | Kaynak | Nerede çalar |
|---|---|---|
| `kiwi_hurt_01..03` | `kiwi_like_hurt_voice_audio1..3` | Oyuncu: sert çarpma (9 m/s+), sersemleme, kanat kırılması, başka kiwi'ye çarpma. Koloni: yere sert inen kiwi, havada çarpışan iki kiwi (3B, yerinden) |
| `kiwi_talk_01..04` | `kiwi_cute_talky1..4` | Oyuncunun yakınındaki koloni kiwileri ara sıra konuşur (3B); ilk karşılaşma; usta kiwi her yeni söz söylediğinde; takas açılınca ve takas olunca; koşarak havalanınca; strike, sonic burst ve combo 3+ sonrası sevinç; menüdeki kiwi 7-14 sn'de bir |
| `kiwi_nam` | `kiwi_cutest_talky_like_eating_nam_nam_audio` | Oyuncu odun, hurda, saz toplayınca (gagayla); yakındaki boşta bir kiwi ara sıra gagalarken |
| `ui_click` | `button_audio` | Oyundaki bütün ekran butonları (menü, ayarlar, duraklatma, takas, tezgâh) ve kaydırıcı bırakma |

Sondaki sessizlikler kesildi. Perde her çalışta biraz değişir (konuşma −2..+2,5 yarım ton), böylece dört kayıt bir koloni gibi duyulur.
Buton sesi için oyunun arayüz koduna dokunulmadı: basılan butonun bırakıldığı an yakalanıyor.

## Atmosfer, yeni kanat sesleri, yeniden dengeleme (`newaudios/kanatsesleri`, 2 Ara 2026)

Fatih'in dinleme notları üzerine: menüden sonra rüzgâr ve müzik birden yükseliyordu, rüzgâr zaman zaman öne geçiyordu.

| Ses (projede) | Kaynak | Nerede çalar |
|---|---|---|
| `Music/ground_theme.mp3` | `anamenusonrası_forestatmosferlebaslayan_kısıksesliarkaplanmusic.mp3` | Zemin parçası (yukarıdaki tablo) |
| `Ambience/forest_loop.wav` | `forestatmospher.wav` (512 sn'nin 264-356. saniyeleri, 88 sn, dikişsiz döngü, 16 bit) | Oyun sahnesinde hep arkada. Yerde tam; hızlandıkça %30'a, çukurun tepesine doğru %40'a iner |
| `wing_flap_01..04` | `kanat_cırpma_sesi1..4` | Her kanat vuruşu (itki vuruşları, yerden havalanma). Sentez kanat sesinin yerine çalar |
| `wing_flap_strong` | `hafif_guclu_kanat_cırpma_sesi5` | Güçlü vuruş: oyuncunun kendi kanat çırpışı (Space) |

- **Çukurun uğultusu** (sentez, dosya yok): Do ve Sol üzerinde iki alçak rezonans, uzak bir inilti, boğuk hava. Yerde tam,
  uçarken yarıya iner. `FlightAudioSettings` > synth > `pit` (0 = kapalı).
- **Giriş düşüşü:** sahne açılınca rüzgâr 2 sn'de gelir ve düşüş boyunca %60'ta tutulur (`introWindGain`). Ölçüm: düşüşte
  rüzgâr eskiden yaklaşık −17 dB, şimdi −31 dB.
- **Rüzgâr:** genel seviye 0,8 > 0,6; hava akışı daha geç ve daha boğuk açılır (üst sınır 3800 > 2800 Hz), ıslık %60,
  sağanak dalgalanması 0,75 > 0,5. Uçuşta rüzgâr müziğin 5-10 dB altında kalır (eskiden hızlıyken müzikle aynı seviyedeydi).
- **Müzik:** genel seviye 0,8 > 0,62 (yaklaşık −2 dB).
- Kanat kayıtlarının başındaki yavaş giriş ve sondaki boşluk kısaltıldı (vuruşun tepe noktası 150-200 ms'de).
  Orijinaller değişmedi.
- Kurulum aracı (`Tools > Fatih > Ses Kurulumu`) artık `Audio/Ambience` klasörünü de tarar.

## İkinci dinleme turu (2 Ara 2026, sabah)

Fatih'in notları üzerine değişenler. Yukarıdaki bölümlerde bununla çelişen yer varsa burası geçerlidir.

- **Menüden oyuna:** menü müziği Play'den sonra kesilmez; düşüş boyunca söner (`menuFallFadeSeconds` 4,5), suya düşünce
  kalanı 0,8 sn'de biter. Sonrasında **yerde müzik yok**, yalnızca orman, çukur uğultusu ve rüzgâr.
- **Zemin parçası kapalı** (`groundMusicGain` 0). Projedeki `ground_theme.mp3` artık Fatih'in "final" sürümü
  (`..._amafinalbunudene.mp3`); açmak için `groundMusicGain` > 0 yapmak yeter (0,45 önceki seviyeydi).
- **Uçuş müziği kademeli girer:** set 3 sn'de açılır ve önce yalnızca synth çalar; bass 4-6. saniyede, davul 9-12. saniyede
  girer (`musicBuildSeconds` 16; hızlı uçuş ve sonic dolumu bunu hızlandırır). Stem'lerin `from`/`to` değerleri uçuş
  setlerinde bu "kuruluş" değerine bakar.
- **Uçuş ve doruk setleri** bir tık kısıldı (set `gain` 0,85, yaklaşık −1,5 dB).
- **Art arda dalış:** doruk seti en çok 25,6 sn (iki tur) çalar, sonra en az 6,4 sn uçuş setine dönülür
  (`musicPeakMaxSeconds`, `musicPeakRestSeconds`). Ayrıca doruk setinin her ikinci turunda üstüne `first_synth` girer
  (stem `pass` = 2). `max` bası baştan sona Do'da kaldığı için `first` setinin synth'i ona uyar; `high_b` synth'i
  Do-Do-Mi♭-Fa yürüdüğü için kullanılmadı.
- **Suya düşme:** `splash.wav` (kaynak `waterfallsplash_audio.wav`, 11 kHz / 8 bit, olduğu gibi). Yalnızca gerçek düşüşte
  (9 m/s üstü) çalar; suda kıpırdanma ve Space sıçraması küçük sentez sıçramasında kalır.
- **Kiwiler:** koloni 2,5-6 sn'de bir konuşur (önceden 4-9), menzil 28 m, seviyeler yaklaşık +2 dB.
- **Combo notası** kısıldı (`moments.comboNote` 0,55, yaklaşık −5 dB).
- **Sonic sonrası sub:** kayıt 0,6 > 0,75; üstüne aynı kayıttan üretilmiş üst harmonik katmanı (`sonic_sub_edge.wav`,
  90 Hz-1,4 kHz: küçük hoparlörde de duyulsun diye); sentez patlaması sub varken %25'e indi; sub patlamadan 0,1 sn sonra
  başlar; müzik %70 çekilir ve 1,8 sn'de döner. Ölçüm: patlama anı tepe −1 dB (tavana vurmuyor), sub 2 sn boyunca −5 dB.
  Daha yükseği çıkışı kırptığı için bu seviyede bırakıldı.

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

## Düşen kiwilerin ıslığı: "viuuu" (2 Ara 2026)

Fatih'in iki kaydı (`kiwi_say_viuuuu1/2.wav`) projeye `Audio/SFX/kiwi_viu_01/02.wav` olarak kopyalandı (sondaki 0,4 sn
sessizlik kesildi, 1,62 sn; asıllar değişmedi). Olay: `kiwi_viu`. Acı sesi değil (o `kiwi_hurt`, inişte); hızla inen küçük
bir şeyin sesi.

- **Kim çalar:** koloninin düşen kiwileri (`KiwiNPC.State.Falling`) ve yanan meteor kiwiler (`MeteorKiwi`). Onların koduna
  dokunulmadı: `FallWhistles` (`GameVoices` ile birlikte kendiliğinden başlar) sahneyi izler.
- **Ne zaman:** kiwi dinleyene en yakın geçeceği andan (koloni kiwisinde: inişinden) yaklaşık 0,9 sn önce, o an 70 m içinde
  olacaksa. Her düşüşte en çok bir kez; iki ıslık arasında en az 1,5 sn; aynı anda en çok 3 ses. Meteorlar 4-8 sn'de bir
  düştüğü için yalnızca yarısı çalar. Giriş düşüşünde de açıktır.
- **Doppler:** ses kiwiyi takip eder; perdesi ikisinin yaklaşma hızına göre, gerçeğin 2,5 katı abartıyla kayar. Unity'nin
  kendi doppler'ı kullanılmıyor (kamera kesmelerinde perde zıplamasın diye), `FallWhistles` kendisi hesaplar.
- **İniş:** inen kiwinin ıslığı 0,12 sn'de kesilir, iniş sesi devralır.
- **Ayarlar** (`FlightAudioSettings` > "Düşen kiwilerin ıslığı"): `fallWhistle`, `fallWhistleVolume` (0,65), `fallWhistleRange`,
  `fallWhistleLead`, `fallWhistleDoppler` (0 = perde kaymaz), `fallWhistleMeteorChance` (0,5), `fallWhistleMinGap`.

**Ölçüm (Play modu, `Main`):** yerde 25 sn'de 4 ıslık, perde 1,13-1,19'dan 1,00'a iner (meteor yere yakın söner, geri
uzaklaşmaz). 110 m'de süzülürken yanından geçen meteor: 1,27'den 0,85'e. Düşürülen üç koloni kiwisinde ıslık inişten 1,0 sn
önce başladı, inişten 0,4 sn sonra ses yoktu. Islık anında çıkış tepesi -7 ile -18 dB arası. Kulakla dinlenmedi; sıklık ve
seviye tahmin, fazla gelirse `fallWhistleMeteorChance` ve `fallWhistleVolume` düşürülür.

## Sesli sohbet hissi: isim etiketi, kalabalık, toplu tepki, mikrofon rengi (2 Ara 2026)

Oyun, herkesin mikrofonunu açıp konuştuğu kalabalık bir online oyun gibi hissettiriyor (uzaklığa göre açılıp kısılan kiwi
sesleri, PLAYER 1, emoji balonları). Bu his dört küçük ekle büyütüldü. Hiçbiri sahneye, prefab'a ya da başkasının koduna
dokunmaz; hepsinin `FlightAudioSettings` > "Sesli sohbet hissi" altında ayrı anahtarı var. **Steam Audio kullanılmadı**
(aşağıda neden).

- **İsim etiketi** (`VoiceLobby`, `voiceTags`): konuşan kiwinin ayak ucunda "PLAYER 7" yazan siyah beyaz bir plaka ve ses
  sürdükçe oynayan üç çubuk çıkar; ses bitince 0,9 sn'de söner. 9 m içindeki kiwilerin adı konuşmasalar da soluk görünür
  (`voiceTagNearRange`, 0 = yalnız konuşanlar). Numara koloninin verdiği sıradan gelir (`Kiwi_5` > PLAYER 7), aynı kiwi hep
  aynı adı taşır; PLAYER 1 rakiptir. Baş üstü emoji balonlarına ait olduğu için plaka ayak ucundadır. Düşerken ıslık çalan
  kiwi de plakasıyla düşer. En çok `voiceTagMax` (10) plaka, 45 m'ye kadar; yalnızca oyun ve giriş düşüşü sırasında.
- **Kalabalıkta üst üste konuşma** (`GameVoices`, `voiceCrowd`): yakında en az 4 kiwi varsa, biri konuşunca 8 m içindeki bir
  ya da iki komşusu 0,14-0,3 sn sonra üstüne cevap verir (kayıtlar 0,2-0,34 sn, yani gerçekten üst üste biner).
- **Ses tavanı** (`FlightAudio.Talk`, `voiceMaxAtOnce` = 3, `voiceCrowdTrim` = 0,2): aynı anda en çok 3 kiwi konuşur; araya
  giren her ses bir öncekinden biraz kısık çalar. Emirhan'ın emoji sesleri de aynı kapıdan geçtiği için tavana dahildir.
- **Toplu tepki** (`GameVoices`, `voiceReactions`): oyuncu 55 m içinde sonic burst atınca en yakın 5 kiwi, 12 m/sn üstü
  çakılınca ya da kanadı kırılınca 27 m içindeki 3 kiwi sırayla (yakından uzağa, 0,13-0,24 sn arayla) daha tiz ve yüksek
  bağırır; en yakın üçü emoji de atar (şaşkın, ünlem, gülme, sersem; `EmoteSystem.Show`). İki tepki arası en az 4 sn.
- **Mikrofon rengi** (`VoiceLobby`, `voiceMic`, `voiceMicAmount` = 0,5): kiwi sesi 6 m'den sonra incelmeye başlar, 40 m'de
  tam olur: tizler ve baslar kırpılır (yarı güçte 8,4 kHz alçak geçiren ve 67 Hz yüksek geçiren; tam güçte 3,2 kHz ve
  450 Hz, telsiz gibi). Unity'nin kendi `AudioLowPassFilter` / `AudioHighPassFilter` bileşenleri; yalnızca o an çalan kiwi
  sesine takılır, ses bitince kapatılır.

**Steam Audio neden yok:** HRTF, engel arkasında boğulma ve yansıma verir; açık havada geçen, hoparlörden dinlenecek bir
jam oyununda kazancı küçük. Karşılığında yerel eklenti (her platform için ayrı ikili dosya), `ProjectSettings` değişikliği,
her ses kaynağına bileşen ve sahne geometrisinin işaretlenmesi gerekir; build'i ve beş kişinin projesini teslimden önce
riske atar. Aynı "uzaktan, mikrofondan gelen ses" hissi yukarıdaki iki filtreyle, sıfır bağımlılıkla veriliyor.

**Ölçüm (Play modu, `Main`, kolonide 31-45 kiwi):** kalabalığın içinde 30 sn'de 25-28 konuşma; bunların 8-9'u sohbet
(8-11 üstüne cevap). Aynı anda en çok 3 ses (tavan tuttu), çıkış tepesi -8,8 ile -13,4 dB arası (kırpma yok). Her ses bir
kiwiyle eşleşti (eşleşmeyen 0); plakalar ekran görüntüsünde doğru kiwilerin altında. Sonic burst'e 5, çakılmaya 3, kanat
kırılmasına 3-6 cevap; 4 sn dolmadan gelen ikinci tetik reddedildi. Filtre 40 m ve ötesinde 8390 Hz / 67 Hz'e indi, 10 m'de
19,6 kHz / 13 Hz (neredeyse kapalı). `VoiceLobby` karede en çok 2,0 ms (güncelleme) ve 3,4 ms (çizim) sürdü; yazı tipinin
ilk çizildiği tek karede 20 ms. Konsolda hata yok. macOS build'i bu kodla alındı ve açıldı (menü ve oyun sahnesi, log temiz).

**Açık kalanlar:** hiçbiri kulakla dinlenmedi; mikrofon rengi ve tepki sıklığı tahmin. Altı koşunun üçünde editörde
0,2-1 sn'lik kare takılmaları görüldü; yeni özellikler kapalıyken de oldu, 170 sn'lik son koşuda (hepsi açık) hiç olmadı,
kaynağı bulunamadı. Build'de oyun sahnesinde bu ekler elle denenmedi. Windows build'i hiç denenmedi.

## Açılış animasyonu (2 Ara 2026)

Oyun ana menü sahnesinde açıldığında, menü görünmeden önce bir kez oynar (`Scripts/UI/IntroCinematic.cs`).
Sahneye ve `MainMenu` koduna dokunulmadı: bileşen kendini çalışma anında kurar, menüyü o süre boyunca bekletir.

| Dosya | Ne |
|---|---|
| `Resources/Intro/intro_video.mp4` | 22,17 sn, 12 kare/sn. Kaynak 3840×2160; Unity içe aktarırken 1920×1080 H.264'e çevirir (videonun kendi ses izi alınmaz) |
| `Resources/Intro/intro_audio.wav` | 24,00 sn, ayrı ses dosyası |

- **Eşleme:** video kendi saatinde oynamaz; her kare sesin zamanına göre ilerletilir (`Follow`). Görüntü sesin 0. saniyesinde
  gelir ve sonuna kadar sese bağlı kalır, kayamaz.
- **Kararma:** video bitince (22,17 sn) son kare 0,5 sn'de siyaha iner, ses bitene kadar (24,0 sn) ekran siyah kalır,
  sonra menü 0,5 sn'de açılır. Menü sahnesi siyahın altında yeniden yüklenir, böylece logo inişi her zamanki gibi oynar.
- **Diğer sesler:** animasyon boyunca menünün sesleri kapalıdır (dinleyici 0), menüyle birlikte açılır. Animasyonun sesi
  ayarlardaki ana ses düzeyini izler.
- **Geçmek:** Space, Enter ya da Esc (ilk 1 sn hariç). Başka bir tuşa basılınca köşede kısa bir "Space: geç" ipucu çıkar.
- **Ne zaman oynamaz:** oyun sahnesinden Play'e basıldığında, oyundan menüye dönüldüğünde, video dosyası yoksa
  (`git lfs pull` yapılmamışsa uyarı yazar ve doğrudan menü açılır), video 5 sn içinde açılamazsa.
- **Dosyayı değiştirmek:** aynı adlarla üzerine yazmak yeterli; süreler koddan değil dosyalardan okunur.

Ölçüm (editörde, 2 Ara): ilk görüntü sesin 0,000. saniyesinde; görüntü − ses ortalama −51 ms (12 kare/sn'de bir kare 83 ms
ekranda kaldığı için beklenen ortalama −42 ms), en kötü −155 ms (141 ms'lik tek bir takılma karesinde); son kare 265/265;
tam siyah 22,67 sn, menüye geçiş 24,01 sn. Build'de ve Windows'ta denenmedi.
