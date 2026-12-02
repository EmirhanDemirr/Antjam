using Antjam.UI;
using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Oyun içinde denenecek 8 görünüm (Numpad 1-8). Her görünüm boyalı filtreyi (PainterlyPostFX),
    /// god rays'i ve sahne ışığını (güneş rengi/gücü, ortam ışığı, sis) birlikte ayarlar.
    /// Seçim kaydedilir (menüden oyuna geçince korunur). Ekranda kısa süre görünümün adı yazar.
    /// </summary>
    [RequireComponent(typeof(PainterlyPostFX))]
    public class LookPresets : MonoBehaviour
    {
        const string PrefKey = "antjam.look";

        public struct Look
        {
            public string name, note;
            /// <summary>Filtrenin genel gücü (0 = belirtilmedi → %100)</summary>
            public float amount;
            // filtre
            public float brush, wobble, levels, posterize, saturation, exposure, contrast;
            public Color shadow, highlight, tint;
            public float outline, outlineWidth;
            public Color haze; public float hazeStart, hazeDensity, hazeMax;
            public float paper;
            // god rays
            public float rays; public Color rayColor; public float rayLength, rayThreshold;
            // sahne ışığı (orijinale göre çarpan/renk)
            public Color sunColor; public float sunIntensity;
            public Color ambient; public float ambientMul;
            public Color fog; public float fogMul;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly Look[] Looks =
        {
            new Look { name = "1 · GUAJ MASAL", note = "yumuşak fırça, mavi uzaklar, sıcak ışık",
                brush = 1.6f, wobble = 1.2f, levels = 5f, posterize = 0.45f, saturation = 1.18f, exposure = 1.02f, contrast = 1f,
                shadow = C(0.55f, 0.6f, 0.85f), highlight = C(1f, 0.97f, 0.88f), tint = Color.white,
                outline = 0.7f, outlineWidth = 1.3f, haze = C(0.72f, 0.84f, 0.95f), hazeStart = 25f, hazeDensity = 0.012f, hazeMax = 0.6f, paper = 0.06f,
                rays = 0.8f, rayColor = C(1f, 0.93f, 0.75f), rayLength = 0.9f, rayThreshold = 0.55f,
                sunColor = C(1f, 0.96f, 0.86f), sunIntensity = 1f, ambient = C(1f, 1f, 1f), ambientMul = 1f, fog = C(0.72f, 0.84f, 0.95f), fogMul = 1f },

            new Look { name = "2 · ÇİZGİ FİLM", note = "keskin ışık kademeleri, kalın kontur, canlı renk",
                brush = 0.8f, wobble = 0.3f, levels = 3f, posterize = 0.85f, saturation = 1.35f, exposure = 1.05f, contrast = 1.1f,
                shadow = C(0.45f, 0.5f, 0.8f), highlight = C(1f, 1f, 0.95f), tint = Color.white,
                outline = 1f, outlineWidth = 2.2f, haze = C(0.7f, 0.85f, 1f), hazeStart = 40f, hazeDensity = 0.008f, hazeMax = 0.4f, paper = 0f,
                rays = 0.5f, rayColor = C(1f, 1f, 0.9f), rayLength = 0.7f, rayThreshold = 0.6f,
                sunColor = C(1f, 1f, 0.95f), sunIntensity = 1.15f, ambient = C(1f, 1f, 1f), ambientMul = 1.1f, fog = C(0.7f, 0.85f, 1f), fogMul = 0.6f },

            new Look { name = "3 · SULUBOYA", note = "ince fırça, açık soluk renkler, kâğıt dokusu (%80)", amount = 0.8f,
                brush = 1.2f, wobble = 0.9f, levels = 6f, posterize = 0.2f, saturation = 0.85f, exposure = 1f, contrast = 0.88f,
                shadow = C(0.7f, 0.72f, 0.9f), highlight = C(1f, 0.98f, 0.94f), tint = C(1f, 0.99f, 0.96f),
                outline = 0.25f, outlineWidth = 1f, haze = C(0.88f, 0.9f, 0.94f), hazeStart = 15f, hazeDensity = 0.02f, hazeMax = 0.75f, paper = 0.16f,
                rays = 0.6f, rayColor = C(1f, 0.97f, 0.9f), rayLength = 1.1f, rayThreshold = 0.5f,
                sunColor = C(1f, 0.98f, 0.92f), sunIntensity = 0.95f, ambient = C(1f, 1f, 1f), ambientMul = 1f, fog = C(0.88f, 0.9f, 0.94f), fogMul = 1.4f },

            new Look { name = "4 · GÜN BATIMI", note = "turuncu güneş, mor gölgeler, pembe ufuk",
                brush = 1.6f, wobble = 1.2f, levels = 5f, posterize = 0.5f, saturation = 1.25f, exposure = 1f, contrast = 1.05f,
                shadow = C(0.62f, 0.45f, 0.8f), highlight = C(1f, 0.85f, 0.6f), tint = C(1f, 0.93f, 0.86f),
                outline = 0.7f, outlineWidth = 1.3f, haze = C(0.98f, 0.72f, 0.62f), hazeStart = 20f, hazeDensity = 0.014f, hazeMax = 0.65f, paper = 0.05f,
                rays = 1.4f, rayColor = C(1f, 0.7f, 0.4f), rayLength = 1.2f, rayThreshold = 0.45f,
                sunColor = C(1f, 0.68f, 0.42f), sunIntensity = 1.1f, ambient = C(0.95f, 0.78f, 0.85f), ambientMul = 0.9f, fog = C(0.98f, 0.72f, 0.62f), fogMul = 1.2f },

            new Look { name = "5 · SİSLİ ORMAN", note = "yoğun yeşil-mavi sis, kalın ışık huzmeleri",
                brush = 2f, wobble = 1.6f, levels = 5f, posterize = 0.35f, saturation = 0.9f, exposure = 0.95f, contrast = 0.92f,
                shadow = C(0.45f, 0.6f, 0.62f), highlight = C(0.95f, 1f, 0.92f), tint = C(0.94f, 1f, 0.97f),
                outline = 0.45f, outlineWidth = 1.2f, haze = C(0.62f, 0.76f, 0.74f), hazeStart = 8f, hazeDensity = 0.035f, hazeMax = 0.85f, paper = 0.05f,
                rays = 1.8f, rayColor = C(0.92f, 1f, 0.88f), rayLength = 1.4f, rayThreshold = 0.4f,
                sunColor = C(0.92f, 1f, 0.9f), sunIntensity = 0.85f, ambient = C(0.85f, 1f, 0.95f), ambientMul = 0.9f, fog = C(0.62f, 0.76f, 0.74f), fogMul = 2.5f },

            new Look { name = "6 · PASTEL RÜYA", note = "açık, yumuşak pastel tonlar, ince kontur",
                brush = 1.8f, wobble = 1.4f, levels = 6f, posterize = 0.3f, saturation = 0.95f, exposure = 1.18f, contrast = 0.85f,
                shadow = C(0.8f, 0.7f, 0.92f), highlight = C(1f, 0.95f, 0.95f), tint = C(1f, 0.97f, 1f),
                outline = 0.4f, outlineWidth = 1f, haze = C(0.95f, 0.86f, 0.95f), hazeStart = 20f, hazeDensity = 0.014f, hazeMax = 0.6f, paper = 0.08f,
                rays = 0.7f, rayColor = C(1f, 0.9f, 0.95f), rayLength = 0.9f, rayThreshold = 0.5f,
                sunColor = C(1f, 0.95f, 0.95f), sunIntensity = 1f, ambient = C(1f, 0.95f, 1f), ambientMul = 1.25f, fog = C(0.95f, 0.86f, 0.95f), fogMul = 1f },

            new Look { name = "7 · GECE MAVİSİ", note = "ay ışığı, soğuk mavi, koyu gölgeler",
                brush = 1.6f, wobble = 1f, levels = 4f, posterize = 0.55f, saturation = 0.85f, exposure = 0.85f, contrast = 1.12f,
                shadow = C(0.35f, 0.42f, 0.8f), highlight = C(0.85f, 0.92f, 1f), tint = C(0.78f, 0.85f, 1f),
                outline = 0.8f, outlineWidth = 1.4f, haze = C(0.25f, 0.32f, 0.5f), hazeStart = 15f, hazeDensity = 0.02f, hazeMax = 0.7f, paper = 0.04f,
                rays = 0.9f, rayColor = C(0.7f, 0.82f, 1f), rayLength = 1.1f, rayThreshold = 0.45f,
                sunColor = C(0.6f, 0.72f, 1f), sunIntensity = 0.55f, ambient = C(0.55f, 0.62f, 0.9f), ambientMul = 0.7f, fog = C(0.25f, 0.32f, 0.5f), fogMul = 1.4f },

            new Look { name = "8 · CANLI OYUNCAK", note = "parlak doygun renkler, temiz yüzeyler, az sis",
                brush = 0.7f, wobble = 0.2f, levels = 4f, posterize = 0.6f, saturation = 1.5f, exposure = 1.08f, contrast = 1.12f,
                shadow = C(0.5f, 0.55f, 0.85f), highlight = C(1f, 1f, 0.92f), tint = Color.white,
                outline = 0.55f, outlineWidth = 1.5f, haze = C(0.75f, 0.88f, 1f), hazeStart = 50f, hazeDensity = 0.006f, hazeMax = 0.35f, paper = 0f,
                rays = 0.6f, rayColor = C(1f, 0.97f, 0.85f), rayLength = 0.8f, rayThreshold = 0.6f,
                sunColor = C(1f, 0.98f, 0.9f), sunIntensity = 1.2f, ambient = C(1f, 1f, 1f), ambientMul = 1.15f, fog = C(0.75f, 0.88f, 1f), fogMul = 0.5f },
        };

        public int Current { get; private set; } = -1;
        /// <summary>Hiç seçim yapılmamışsa açılış görünümü (0 tabanlı): 3 · Suluboya</summary>
        public const int DefaultLook = 2;

        [Tooltip("Bütün görünümlerde güneş gücü çarpanı (ışık yumuşasın)")]
        [Range(0.3f, 1.3f)] public float softLight = 0.59f;
        [Tooltip("Gölge koyuluğu (1 = tam siyah)")]
        [Range(0f, 1f)] public float shadowStrength = 0.63f;
        [Tooltip("Ortam ışığı çarpanı (gölgede kalan yerler kararmasın)")]
        [Range(0.5f, 2f)] public float ambientBoost = 0.76f;

        [Header("Büyük güneş (yumuşak gölge kenarı)")]
        [Tooltip("Güneş bu kadar ışığa bölünür, birbirinden biraz farklı açılarla: gölge kenarları kademeli yumuşar. 1 = kapalı")]
        [Range(1, 3)] public int sunSamples = 2;
        [Tooltip("Işıklar arası açı (derece): büyüdükçe güneş 'büyür', gölge kenarı genişler")]
        [Range(0.5f, 8f)] public float sunSize = 2.1f;

        [Header("Işık ayarı (F8 paneli, LightTuner)")]
        [Tooltip("Açıksa güneşin yönü aşağıdaki değerlerle belirlenir")]
        public bool overrideSunRotation = true;
        [Range(0f, 360f)] public float sunYaw = 316f;
        [Range(5f, 89f)] public float sunElevation = 49f;
        [Tooltip("-1 soğuk mavi, 0 görünümün rengi, 1 sıcak turuncu")]
        [Range(-1f, 1f)] public float warmth = 0.24f;
        [Tooltip("God rays ve çukur huzmelerinin genel çarpanı")]
        [Range(0f, 2f)] public float rayMul = 0.55f;

        Light[] areaLights = new Light[0];

        /// <summary>
        /// Built-in RP'de ışık kaynağı boyutu yok: güneşi birkaç ışığa böler (aynı renk, gücün eşit payı,
        /// sunSize derece farklı açılar). Gölgeler üst üste düşünce kenarlar kademeli yumuşar (büyük güneş etkisi).
        /// </summary>
        void AreaSun(Light sun, float totalIntensity)
        {
            int extra = Mathf.Clamp(sunSamples, 1, 3) - 1;
            if (areaLights.Length != extra)
            {
                foreach (var l in areaLights) if (l != null) Destroy(l.gameObject);
                areaLights = new Light[extra];
                for (int i = 0; i < extra; i++)
                {
                    var go = new GameObject("SunArea_" + (i + 1));
                    go.transform.SetParent(sun.transform, false);
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Directional;
                    areaLights[i] = l;
                }
            }
            sun.intensity = totalIntensity / (extra + 1);
            for (int i = 0; i < extra; i++)
            {
                var l = areaLights[i];
                if (l == null) continue;
                // Üçgen dizilim: ana güneş + iki ofset
                l.transform.localRotation = i == 0 ? Quaternion.Euler(sunSize, 0f, 0f) : Quaternion.Euler(-sunSize * 0.5f, sunSize * 0.87f, 0f);
                l.color = sun.color;
                l.intensity = sun.intensity;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = sun.shadowStrength;
                l.shadowBias = sun.shadowBias;
                l.shadowNormalBias = sun.shadowNormalBias;
                l.cullingMask = sun.cullingMask;
                l.renderMode = LightRenderMode.ForcePixel;
                l.shadowResolution = UnityEngine.Rendering.LightShadowResolution.Low; // bulanık kenar zaten amaç: ucuz gölge yeter
            }
        }

        PainterlyPostFX fx;
        // sahnenin özgün ışığı (çarpanlar buna göre)
        bool captured;
        float sunI0; Color sunC0;
        Color amb0, ambSky0, ambEq0, ambGr0;
        float fogD0; Color fogC0;
        float shownAt = -10f;

        void Start()
        {
            fx = GetComponent<PainterlyPostFX>();
            int saved = 0;
            try { saved = PlayerPrefs.GetInt(PrefKey, DefaultLook); } catch { }
            Apply(Mathf.Clamp(saved, 0, Looks.Length - 1), false);
        }

        void Update()
        {
            for (int i = 0; i < Looks.Length; i++)
                if (Input.GetKeyDown(KeyCode.Keypad1 + i)) { Apply(i, true); break; }
        }

        void Capture()
        {
            if (captured) return;
            captured = true;
            var sun = PainterlyPostFX.Sun();
            if (sun != null)
            {
                sunI0 = sun.intensity; sunC0 = sun.color;
                if (!overrideSunRotation)
                {
                    var e = sun.transform.eulerAngles;
                    sunYaw = e.y; sunElevation = Mathf.Clamp(e.x > 180f ? e.x - 360f : e.x, 5f, 89f);
                }
            }
            amb0 = RenderSettings.ambientLight;
            ambSky0 = RenderSettings.ambientSkyColor; ambEq0 = RenderSettings.ambientEquatorColor; ambGr0 = RenderSettings.ambientGroundColor;
            fogD0 = RenderSettings.fogDensity; fogC0 = RenderSettings.fogColor;
        }

        public void Apply(int index, bool announce)
        {
            if (fx == null) fx = GetComponent<PainterlyPostFX>();
            Capture();
            var l = Looks[index];
            Current = index;

            fx.amount = l.amount > 0f ? l.amount : 1f;
            fx.brushSize = l.brush; fx.wobble = l.wobble; fx.levels = l.levels; fx.posterize = l.posterize;
            fx.saturation = l.saturation; fx.exposure = l.exposure; fx.contrast = l.contrast;
            fx.shadowTint = l.shadow; fx.highlightTint = l.highlight; fx.tint = l.tint;
            fx.outlineStrength = l.outline; fx.outlineWidth = l.outlineWidth;
            fx.hazeColor = l.haze; fx.hazeStart = l.hazeStart; fx.hazeDensity = l.hazeDensity; fx.hazeMax = l.hazeMax;
            fx.paper = l.paper;
            fx.godRays = l.rays * rayMul; fx.godRayColor = l.rayColor; fx.godRayLength = l.rayLength; fx.godRayThreshold = l.rayThreshold;
            // Çukurdaki çapraz güneş huzmeleri de görünüme uysun
            var shafts = Level.PitSunShafts.Instance;
            if (shafts != null) { shafts.color = l.rayColor; shafts.intensity = Mathf.Max(0.85f, Mathf.Clamp(l.rays, 0.7f, 1.3f) * Mathf.Clamp(rayMul / 0.7f, 0f, 2.5f)); }

            var sun = PainterlyPostFX.Sun();
            if (sun != null)
            {
                if (overrideSunRotation)
                {
                    sun.transform.rotation = Quaternion.Euler(sunElevation, sunYaw, 0f);
                    if (shafts != null) shafts.SetSun(sun.transform.forward);
                }
                Color warm = warmth >= 0f ? Color.Lerp(Color.white, new Color(1f, 0.8f, 0.58f), warmth) : Color.Lerp(Color.white, new Color(0.68f, 0.8f, 1f), -warmth);
                sun.color = l.sunColor * warm;
                // Yumuşak ışık: güç biraz düşük, gölgeler yumuşak ve açık (sert kontrast olmasın)
                float total = sunI0 * l.sunIntensity * softLight;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = shadowStrength;
                AreaSun(sun, total);
            }
            float amb = l.ambientMul * ambientBoost;
            RenderSettings.ambientLight = amb0 * l.ambient * amb;
            RenderSettings.ambientSkyColor = ambSky0 * l.ambient * amb;
            RenderSettings.ambientEquatorColor = ambEq0 * l.ambient * amb;
            RenderSettings.ambientGroundColor = ambGr0 * l.ambient * amb;
            // Sis: oyunun kendi sisi varsa rengini ve yoğunluğunu görünüme göre değiştir
            if (RenderSettings.fog)
            {
                RenderSettings.fogColor = Color.Lerp(fogC0, l.fog, 0.7f);
                RenderSettings.fogDensity = fogD0 * l.fogMul;
            }

            if (announce)
            {
                shownAt = Time.unscaledTime;
                try { PlayerPrefs.SetInt(PrefKey, index); PlayerPrefs.Save(); } catch { }
            }
        }

        void OnGUI()
        {
            float age = Time.unscaledTime - shownAt;
            if (age > 2.8f || Current < 0) return;
            UIKit.Begin();
            float a = Mathf.Clamp01(age / 0.15f) * (1f - Mathf.Clamp01((age - 2.2f) / 0.6f));
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, a);
            var l = Looks[Current];
            var r = new Rect(UIKit.RefW * 0.5f - 330, UIKit.RefH - 210, 660, 96);
            UIKit.Round(r, new Color(0.03f, 0.03f, 0.03f, 0.85f), 20);
            UIKit.Print(new Rect(r.x, r.y + 10, r.width, 44), "GÖRÜNÜM " + l.name, new GUIStyle(UIKit.Label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }, Color.white, false);
            UIKit.Print(new Rect(r.x, r.y + 54, r.width, 30), l.note + "   ·   Numpad 1-8", new GUIStyle(UIKit.Small) { alignment = TextAnchor.MiddleCenter }, new Color(1, 1, 1, 0.75f), false);
            GUI.color = old;
        }
    }
}
