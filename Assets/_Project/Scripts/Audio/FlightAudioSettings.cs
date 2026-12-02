using System;
using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>What a music layer listens to.</summary>
    public enum MusicDrive { Always, Altitude, Speed, Turbulence, Crafting, Combo, SonicCharge }

    /// <summary>A recorded loop that plays for one wind layer, driven by the same value as the synth layer.</summary>
    [Serializable]
    public sealed class LoopLayer
    {
        public WindLayer layer = WindLayer.Airflow;
        public AudioClip clip;
        [Range(0f, 2f)] public float gain = 1f;
        [Tooltip("Pitch (rate) of the loop at speed 0 and at full speed.")]
        public float pitchAtRest = 0.85f, pitchAtFull = 1.25f;
        [Tooltip("On: the synth is silent for this layer. Off: the loop plays on top of the synth.")]
        public bool replaceSynth = true;
    }

    /// <summary>
    /// One stem of the adaptive music. All stems start together and loop; each is faded by a game value.
    /// The stems must have the same length and tempo.
    /// </summary>
    [Serializable]
    public sealed class MusicLayer
    {
        public string name = "layer";
        public AudioClip clip;
        public MusicDrive drive = MusicDrive.Altitude;
        [Tooltip("The layer fades in between these two values of the drive (0..1).")]
        public float inFrom = 0f, inTo = 0.1f;
        [Tooltip("The layer fades out again between these two values. Leave above 1 to keep it.")]
        public float outFrom = 2f, outTo = 2f;
        [Range(0f, 1.5f)] public float gain = 1f;
    }

    /// <summary>One stem of a music set. With from/to at 0 it always plays; otherwise it fades in with the kiwi's activity.</summary>
    [Serializable]
    public sealed class MusicStem
    {
        public string name = "stem";
        public AudioClip clip;
        [Range(0f, 1.5f)] public float gain = 1f;
        [Tooltip("Seviye 0 setinde hareketlilik, uçuş setlerinde uçuşun 'kuruluşu' (0..1) bu iki değer arasında katmanı açar. İkisi de 0: her zaman çalar.")]
        public float from = 0f, to = 0f;
        [Tooltip("0: her turda çalar. 1: yalnızca tek turlarda (1., 3. ...). 2: yalnızca çift turlarda. Tur: sete her giriş ve setin her başa dönüşü.")]
        [Range(0, 2)] public int pass = 0;
    }

    /// <summary>
    /// A set of stems cut from the same bars of the music: they start on the same sample and loop together.
    /// tier 0 = calm (ground, hub, workbench), 1 = flight, 2 = peak (sonic, combo). Two sets with tier 1 take turns.
    /// </summary>
    [Serializable]
    public sealed class MusicSet
    {
        public string name = "set";
        [Range(0, 2)] public int tier;
        [Tooltip("İlk stem'in uzunluğu kaç ölçü. Geçişler ölçü çizgisinde yapılır.")]
        [Min(1)] public int bars = 16;
        [Range(0f, 1.5f)] public float gain = 1f;
        public MusicStem[] stems = new MusicStem[0];
    }

    /// <summary>
    /// The audio settings of the game: how the flight physics is turned into sound, the wind synth's tuning,
    /// recorded loops that replace synth layers, the music stems.
    /// One asset, Resources/FlightAudioSettings (made by Tools > Fatih > Ses Kurulumu). Without it the defaults apply.
    /// </summary>
    public sealed class FlightAudioSettings : ScriptableObject
    {
        public const string ResourcesName = "FlightAudioSettings";

        [Header("Fizik > ses (hangi fizik değeri sesi tam açar)")]
        [Tooltip("Havaya göre bağıl hız (m/s): bu hızda 'speed' 1 olur.")]
        public float airspeedForFull = 36f;
        [Tooltip("Oyuncunun bulunduğu yerdeki rüzgâr hızı (m/s): bu hızda girdap gövdesi tam açılır.")]
        public float windForFull = 30f;
        [Tooltip("Dikey rüzgâr (m/s): bu hızda yükselen hava sesi tam açılır.")]
        public float updraftForFull = 15f;
        [Tooltip("İvme (m/s²): bu ivmede kanat tam yük altında sayılır (odun gıcırtıları, metal tınlamaları).")]
        public float loadForFull = 30f;
        [Tooltip("Rapor gelmediğinde (menü, sinematik) girdabın duyulma oranı 0..1.")]
        [Range(0f, 1f)] public float idleVortex = 0f;

        [Header("Seviyeler")]
        [Range(0f, 1.5f)] public float windVolume = 0.8f;
        [Range(0f, 1.5f)] public float musicVolume = 0.8f;
        [Min(0.05f)] public float musicFadeSeconds = 2.5f;

        [Header("Atmosfer (orman döngüsü, çukurun uğultusu) ve giriş düşüşü")]
        [Tooltip("Oyun sahnesinde arkada dönen orman kaydı. Yerde tam, uçarken ve yükseldikçe geri çekilir.")]
        public AudioClip forestLoop;
        [Range(0f, 1.5f)] public float forestGain = 1f;
        [Tooltip("Orman kaydının tam hızda uçarken ve çukurun en tepesinde kalan oranı (0..1).")]
        [Range(0f, 1f)] public float forestAtFullSpeed = 0.3f, forestAtTop = 0.55f;
        [Tooltip("Giriş düşüşünde (GameManager.State.Intro) rüzgârın kaldığı oran ve sahne açılınca rüzgârın gelme süresi (sn).")]
        [Range(0f, 1f)] public float introWindGain = 0.45f;
        public float windEaseSeconds = 2.5f;

        [Header("Rüzgâr sentezi")]
        public WindSynthTuning synth = new WindSynthTuning();

        [Header("Anlık sesler (sonic burst, strike, çarpma, combo...)")]
        public MomentTuning moments = new MomentTuning();
        [Tooltip("Bir anlık sesin kaydı (Audio/SFX) varsa sentez sürümü çalmasın.")]
        public bool recordingsReplaceSynth = true;
        [Tooltip("Sonic burst'ten sonra rüzgârın çekildiği oran (0..1) ve geri gelme süresi (sn).")]
        [Range(0f, 1f)] public float sonicDuck = 0.85f;
        public float sonicDuckSeconds = 1.4f;
        [Tooltip("Combo bu adıma ulaşınca müzikteki Combo değeri 1 olur.")]
        public int comboFullSteps = 8;

        [Header("Oyun henüz çağırmıyorsa hızdan kendiliğinden (köprü)")]
        [Tooltip("Açık: sonic gerilimi ve patlaması hava hızından kendiliğinden tetiklenir. Oyun FlightAudio.SonicBurst çağırmaya başlayınca kendiliğinden kapanır.")]
        public bool autoSonic = true;
        [Tooltip("Gerilimin başladığı ve patlamanın olduğu bağıl hava hızı (m/s); yeniden kurulması için düşülmesi gereken hız.")]
        public float sonicChargeFromSpeed = 24f, sonicSpeed = 31f, sonicRearmSpeed = 22f;
        [Tooltip("Açık: yüksek hızda bir engelin yakınından geçince vınlama (near miss) kendiliğinden çalar.")]
        public bool autoNearMiss = true;
        public float nearMissMinSpeed = 18f, nearMissDistance = 3.2f;

        [Header("Kayıt döngüleri (sentez katmanının yerine ya da üstüne)")]
        public LoopLayer[] loops = new LoopLayer[0];

        [Header("Adaptif müzik katmanları")]
        public MusicLayer[] music = new MusicLayer[0];

        [Header("Müzik setleri (enerji seviyeleri) ve menü müziği")]
        [Tooltip("Seviye 0: yerde / atölyede. Seviye 1: uçuşta (iki set sırayla çalar). Seviye 2: sonic ve combo doruğu.")]
        public MusicSet[] musicSets = new MusicSet[0];
        public AudioClip menuMusic;
        [Range(0f, 1.5f)] public float menuMusicGain = 0.8f;
        [Tooltip("Düşüşte ve yerde, uçmaya başlamadan önce arkada çalan sakin parça. Boşsa yerde seviye 0 seti çalar.")]
        public AudioClip groundMusic;
        [Tooltip("0: zemin parçası çalmaz (yerde yalnızca atmosfer).")]
        [Range(0f, 1.5f)] public float groundMusicGain = 0f;
        [Tooltip("Açık: zemin parçası yokken yerde seviye 0 seti çalar. Kapalı: yerde müzik yok, set yalnızca inişten sonra kısa süre çalar.")]
        public bool calmSetOnGround = false;
        [Tooltip("Oyun sahnesi açılınca menü müziği düşüş boyunca bu sürede söner (sn, 1'den 0'a); suya düşünce kalanı şu sürede biter.")]
        public float menuFallFadeSeconds = 4.5f, menuEndFadeSeconds = 0.8f;
        [Tooltip("Uçuştan yere inince seviye 0 seti bu kadar saniye çalar, sonra sakin parçaya dönülür (0: doğrudan sakin parça).")]
        public float musicCooldownSeconds = 20f;
        [Tooltip("Bu adlı sahnede menü müziği çalar, setler susar.")]
        public string menuScene = "MainMenu";
        [Tooltip("Kanatla bu kadar saniye havada kalınca uçuş müziğine geçilir; yerde bu kadar saniye kalınca sakin müziğe dönülür.")]
        public float musicFlightAfter = 0.8f, musicCalmAfter = 3f;
        [Tooltip("Heyecan (0..1) bu değeri geçince doruk müziği girer; altına düşünce (ve en az 'hold' saniye çaldıysa) çıkar.")]
        [Range(0f, 1f)] public float musicPeakOn = 0.8f, musicPeakOff = 0.45f;
        public float musicPeakHold = 12.8f;
        [Tooltip("Heyecanın sönme süresi (sn, 1'den 0'a).")]
        public float musicPeakRelease = 10f;
        [Tooltip("Doruk seti en çok bu kadar saniye çalar, sonra en az şu kadar saniye uçuş setine dönülür (art arda dalışlarda değişiklik olsun diye).")]
        public float musicPeakMaxSeconds = 25.6f, musicPeakRestSeconds = 6.4f;
        [Tooltip("Uçuş müziğinin kuruluş süresi (sn): katmanlar bu süre içinde sırayla girer (hızlı uçuş ve sonic dolumu hızlandırır). Sessizlikten giren setin açılma süresi (sn).")]
        public float musicBuildSeconds = 16f, musicEntryFade = 3f;
        [Header("Düşen kiwilerin ıslığı (kiwi_viu: koloni kiwileri düşerken ve meteor kiwiler)")]
        public bool fallWhistle = true;
        [Range(0f, 1f)] public float fallWhistleVolume = 0.65f;
        [Tooltip("Islığın duyulduğu uzaklık (m): kiwi dinleyenin bu kadar yakınından geçecekse (ya da yakınına inecekse) çalar.")]
        public float fallWhistleRange = 70f;
        [Tooltip("Islık, en yakın geçişten (ya da inişten) bu kadar saniye önce başlar. Kayıt 1,6 sn.")]
        public float fallWhistleLead = 0.9f;
        [Tooltip("Doppler abartısı: 1 = gerçek hava, 0 = perde kaymaz. Yaklaşırken tizleşir, geçince pesleşir.")]
        [Range(0f, 5f)] public float fallWhistleDoppler = 2.5f;
        [Tooltip("Meteor kiwilerin ıslık çalma olasılığı (çok sık düşüyorlar) ve iki ıslık arasındaki en kısa süre (sn).")]
        [Range(0f, 1f)] public float fallWhistleMeteorChance = 0.5f;
        public float fallWhistleMinGap = 1.5f;

        [Header("Sesli sohbet hissi (isim etiketi, kalabalık konuşma, toplu tepki, mikrofon rengi)")]
        [Tooltip("Konuşan kiwinin üstünde isim etiketi (PLAYER 7) ve ses çubukları.")]
        public bool voiceTags = true;
        [Tooltip("Konuşan kiwinin etiketi bu uzaklığa kadar görünür (m). Yakındaki kiwilerin isimleri konuşmasalar da soluk görünür: şu uzaklığa kadar (0: yalnız konuşanlar).")]
        public float voiceTagRange = 45f, voiceTagNearRange = 9f;
        [Tooltip("Aynı anda en çok bu kadar etiket çizilir.")]
        [Range(1, 24)] public int voiceTagMax = 10;
        [Tooltip("Kalabalıkta kiwiler birbirinin sözünü keser: biri konuşunca yanındakiler üstüne cevap verir.")]
        public bool voiceCrowd = true;
        [Tooltip("Yakında en az bu kadar kiwi varsa kalabalık sayılır.")]
        public int voiceCrowdFrom = 4;
        [Tooltip("Aynı anda en çok bu kadar kiwi konuşur (kiwi_talk olayının maxVoices değerini geçmesin). Her ek ses öncekileri şu oranda kısar: çıkış kırpmasın.")]
        [Range(1, 6)] public int voiceMaxAtOnce = 3;
        [Range(0f, 1f)] public float voiceCrowdTrim = 0.2f;
        [Tooltip("Olaylara toplu tepki: yakında sonic burst, sert çakılma, kanat kırılması.")]
        public bool voiceReactions = true;
        [Tooltip("Sonic burst'e bu uzaklıktaki kiwiler tepki verir (m); çakılmaya bunun yarısındakiler. En çok şu kadar kiwi, iki tepki arası en az şu kadar saniye.")]
        public float voiceReactRange = 55f;
        [Range(1, 8)] public int voiceReactMax = 5;
        public float voiceReactGap = 4f;
        [Tooltip("Uzaktaki kiwi sesleri mikrofondan geliyormuş gibi incelir (tizler ve baslar kırpılır). Unity'nin kendi filtreleriyle; Steam Audio yok.")]
        public bool voiceMic = true;
        [Tooltip("İncelmenin gücü: 0 = yok, 1 = telsiz gibi. Şu uzaklıkta başlar, şu uzaklıkta tam olur (m).")]
        [Range(0f, 1f)] public float voiceMicAmount = 0.5f;
        public float voiceMicNear = 6f, voiceMicFar = 40f;

        [Tooltip("Uçuş seti bu kadar tur çaldıktan sonra öbür uçuş setine geçilir (0: geçilmez).")]
        public int musicSwapAfterLoops = 2;
        [Tooltip("Set değişirken eskisinin sönme süresi (sn) ve katmanların açılıp kapanma süresi (sn).")]
        public float musicSetFade = 0.4f, musicStemFade = 1.5f;
        [Tooltip("Sonic burst anında müziğin çekildiği oran (0..1) ve geri gelme süresi (sn). Vuruşta bunun %60'ı.")]
        [Range(0f, 1f)] public float musicDuck = 0.45f;
        public float musicDuckSeconds = 1.2f;

        [Header("Delikli kayalar (ıslık notaları)")]
        [Tooltip("Kayaların 0. derecesinin frekansı. Müziğin tonuna göre ayarla (220 = La).")]
        public float rockRootHz = 220f;
        [Tooltip("Kaya dereceleri bu dizinin yarım ton değerlerine oturur (varsayılan: minör pentatonik).")]
        public int[] rockScale = { 0, 3, 5, 7, 10 };

        static FlightAudioSettings s_instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; }

        public static FlightAudioSettings Get()
        {
            if (s_instance != null) return s_instance;
            s_instance = Resources.Load<FlightAudioSettings>(ResourcesName);
            if (s_instance == null)
            {
                s_instance = CreateInstance<FlightAudioSettings>();
                s_instance.name = ResourcesName + " (defaults)";
            }
            return s_instance;
        }

        /// <summary>Semitones of a degree above the root.</summary>
        public float RockSemitones(int degree)
        {
            if (rockScale == null || rockScale.Length == 0) return 0f;
            int n = rockScale.Length;
            int octave = Mathf.FloorToInt(degree / (float)n);
            return octave * 12f + rockScale[degree - octave * n];
        }

        /// <summary>Frequency of a rock's note: a degree of the scale above the root (degree 5 = the root an octave up).</summary>
        public float RockHz(int degree)
        {
            if (rockScale == null || rockScale.Length == 0) return rockRootHz;
            int n = rockScale.Length;
            int octave = Mathf.FloorToInt(degree / (float)n);
            int step = degree - octave * n;
            return rockRootHz * Mathf.Pow(2f, octave + rockScale[step] / 12f);
        }
    }
}
