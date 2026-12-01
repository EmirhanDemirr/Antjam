# Game Audio Toolkit (Unity)

Ses tasarımcıları için küçük, sade bir Unity ses katmanı. Unity'nin kendi `AudioSource` / `AudioMixer` sistemi üzerinde çalışır; FMOD/Wwise gerekmez.

- Unity **2022.3 LTS** ve **Unity 6** (6000.0) ile test edildi.
- Namespace: `GameAudioToolkit` (kod başına `using GameAudioToolkit;` yazın).

## 1. Kurulum

1. Unity'de **Window > Package Manager** açın.
2. Sol üstteki **+** düğmesi > **Install package from disk…**
3. `com.gameaudio.toolkit/package.json` dosyasını seçin.

(Alternatif: projenizin `Packages/manifest.json` dosyasına `"com.gameaudio.toolkit": "file:../../com.gameaudio.toolkit"` gibi göreli bir yol ekleyin.)

## 2. İlk ses olayı (AudioEvent)

Bir **AudioEvent**, bir sesin tüm varyasyonlarını ve kurallarını tutan bir asset'tir.

**Hızlı yol:** Project penceresinde klipleri seçin (ör. `footstep_grass_01` … `_05`) → **Window > Game Audio Toolkit** → **Create AudioEvent(s) from selected clips…** → listeyi kontrol edin → **Create**. Aynı isim köküne sahip klipler tek bir event olur (`footstep_grass`). Asset oluşturma Ctrl+Z ile geri alınamaz; istemezseniz asset'i silin.

**Elle:** Project penceresinde sağ tık → **Create > Game Audio > Audio Event**.

| Alan | Anlamı |
|---|---|
| `clips` | Varyasyonlar; her çalışta biri rastgele seçilir |
| `volumeMin/Max` | Lineer ses seviyesi (0–1), aralıktan rastgele |
| `pitchMin/MaxSemitones` | **Yarım ton** cinsinden: 0 = orijinal, +12 = bir oktav yukarı, -1..+1 tipik |
| `spatialBlend` | 0 = 2D, 1 = 3D |
| `minDistance / maxDistance / rolloffMode` | 3D mesafe zayıflaması |
| `loop` | Döngü |
| `mixerGroup` | İsteğe bağlı Audio Mixer grubu (SFX, Music, UI…) |
| `cooldown` | Bu süre (sn) içinde tekrar çalma isteklerini yok sayar |
| `maxVoices` + `voiceStealMode` | Aynı anda en fazla kaç kopya (0 = sınırsız). `StealOldest` en eskiyi keser, `RejectNew` yeniyi çalmaz |
| `avoidRepeat` | Son N klibi tekrar seçme (1 = aynı klip art arda gelmez) |
| `priority` | Unity önceliği: 0 en önemli, 256 en önemsiz |

Inspector'daki **▶ Preview (random)** düğmesi sesi Edit modda rastgele dinletir (Game görünümündeki "Mute Audio" kapalı olmalı).

## 3. Koddan çalmak

```csharp
using GameAudioToolkit;
using UnityEngine;

public class Player : MonoBehaviour
{
    public AudioEvent jump;

    void Jump()
    {
        GameAudio.Play(jump);                          // 2D (UI, oyuncu sesi)
        GameAudio.Play(jump, transform.position);      // dünyada bir noktada (3D)
        GameAudio.Play(jump, transform);               // objeyi takip eder
    }
}
```

`AudioManager` ilk çağrıda kendiliğinden oluşur (sahneye bir şey eklemeniz gerekmez), sahne değişince yok olmaz ve `AudioSource`'ları havuzda tutar.

### Döngüler (motor, ambiyans)

```csharp
AudioHandle engine = GameAudio.PlayLoop(engineEvent, transform);
engine.SetVolume(0.5f);   // çarpan (1 = asset'teki değer)
engine.SetPitch(1.2f);    // oran (2 = bir oktav yukarı)
engine.Stop(0.5f);        // 0.5 sn'de sönerek dur
```

`AudioHandle` ses bittikten sonra da güvenle tutulabilir; `IsValid` false olur, çağrılar hiçbir şey yapmaz.

### Müzik (crossfade)

```csharp
GameAudio.PlayMusic(levelMusic, 2f);  // 2 sn crossfade (event'te loop'u açın)
GameAudio.StopMusic(1f);
```

## 4. Asset referansı olmadan: string id'ler

1. **Window > Game Audio Toolkit** → **Create GameAudioLibrary (in a Resources folder)…** → adı `GameAudioLibrary` kalsın, `Resources` adlı herhangi bir klasöre kaydet (örn. `Assets/Resources` ya da `Assets/<KendiKlasörün>/Resources`) (projedeki tüm event'leri, id = asset adı olarak ekler). Sonradan eklenenler için **Add all AudioEvents to library**.
2. Kodda:

```csharp
GameAudio.Play("footstep_grass", transform.position);
GameAudio.PlayMusic("music_level1", 2f);
```

Kütüphane şu sırayla bulunur: `GameAudio.Library = ...` ile atadığınız → sahnedeki `AudioManager.library` alanı → **`Resources/GameAudioLibrary`**. Dosya adı ve klasör tam olarak böyle olmalı. Bilinmeyen id için Console'da bir kez uyarı çıkar.

## 5. Kodsuz bileşenler

### AudioEventTrigger
Objeye ekleyin, `audioEvent` (veya `eventId`) seçin, `playOn` ayarlayın:
`Manual`, `Start`, `OnEnable`, `CollisionEnter`, `TriggerEnter`, `CollisionEnter2D`, `TriggerEnter2D`.
- Çarpma seslerinde `minImpactSpeed` hafif temasları yok sayar, `fullVolumeImpactSpeed` hıza göre ses seviyesi verir.
- `Manual` modda **Button.onClick** veya **Animation Event** üzerinden `Play()` çağırın.

### FootstepPlayer (ayak sesleri)
1. **Create > Game Audio > Footstep Surface Set** oluşturun: `defaultEvent` + yüzey listesi (Physics Material adı veya Tag → AudioEvent).
2. Karaktere `FootstepPlayer` ekleyin, set'i atayın.
3. Yürüme animasyonunda ayak yere bastığı karelere **Animation Event** ekleyip fonksiyon olarak `PlayFootstep` seçin (veya koddan `PlayFootstep()` çağırın).
Aşağı doğru ışın atar; zemin collider'ının Physics Material adı önce, sonra Tag kontrol edilir, eşleşme yoksa `defaultEvent` çalar. Pivot ayakta değilse `rayStartHeight` / `rayLength` değerlerini ayarlayın (Scene'de seçiliyken mavi çizgi görünür). 2D oyunlarda `use2DPhysics` açın.

### AudioParameterDriver (motor / servo / robot)
Bir loop'u 0..1 arası tek bir parametreyle sürer; ses seviyesi ve pitch eğrilerle (AnimationCurve) belirlenir.

```csharp
GetComponent<AudioParameterDriver>().SetParameter(speed / maxSpeed);
```

## 6. Window > Game Audio Toolkit

- Projedeki tüm AudioEvent'leri listeler ve sorunları gösterir: klip yok, boş klip yuvası, başka event'ler mixer kullanırken mixer grubu yok, adında "loop" geçtiği halde loop kapalı, ses seviyesi 0 vb.
- ▶ ile önizleme, tek tıkla seçme.
- Seçili kliplerden toplu event oluşturma (önce plan gösterir, onay ister).
- Araç sahnelerinizi veya prefab'larınızı **hiçbir zaman** otomatik değiştirmez.

## 7. Jam için ipuçları

- Sık çalan seslere (ayak sesi, mermi) `maxVoices` 3–6 ve `avoidRepeat` 1–2 verin.
- Pitch için ±1 yarım ton çoğu zaman yeterli; ±3 üstü "çizgi film" gibi gelir.
- Tüm SFX event'lerini bir `SFX` mixer grubuna bağlayın; ayarları tek yerden yaparsınız.
- Havuz varsayılan 16 kaynakla başlar, gerekirse 64'e kadar büyür (`AudioManager.maxPoolSize`).
