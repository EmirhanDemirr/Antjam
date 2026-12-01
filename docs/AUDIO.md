# Ses sistemi (Fatih)

Oyunun sesi uçuş fiziğinden gelen değerlerle sürülür (GDD bölüm 9). Sahneye hiçbir şey koymanız gerekmez:
ses yöneticisi her sahnede kendiliğinden açılır. Sizden istenen tek şey, fizik değerlerini bildirmek.

## Geliştiriciler için: bağlamak 3 satır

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
| `Scripts/Audio/WindSynthCore.cs` | Sentezin kendisi (Unity'siz saf C#) |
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

Çalışıyor ve denendi (editörde, Play modunda): yönetici, sentezin 9 katmanı, sonda, kayalar, müzik katmanları
(deneme tonlarıyla), kayıt döngüsü, tezgâh modu. Henüz kulakla ayarlanmadı; seviyeler ölçümle dengelendi.
Projede henüz hiç ses dosyası yok: tek seferlik seslerin ve müziğin tamamı bekleniyor.
