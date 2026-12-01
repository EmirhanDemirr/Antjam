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
