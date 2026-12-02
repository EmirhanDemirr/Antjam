using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Wind
{
    /// <summary>
    /// Çukurun girdabı. Dünyadaki herhangi bir noktada rüzgâr vektörünü verir.
    /// Wind = Tangential (Rankine) + Vertical + Radial + Turbulence (Perlin) + yerel WindVolume'lar.
    /// Girdabın ekseni bu objenin pozisyonundan geçen dünya Y eksenidir.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class WindField : MonoBehaviour
    {
        public static WindField Instance { get; private set; }

        [Header("Rankine girdabı (teğetsel)")]
        [Tooltip("Çekirdek yarıçapı: rüzgâr hızının en yüksek olduğu mesafe (m).")]
        public float coreRadius = 20f;
        [Tooltip("Çekirdek yarıçapındaki en yüksek teğetsel hız (m/s).")]
        public float maxTangentialSpeed = 11f;
        [Tooltip("+1 saat yönünün tersi (yukarıdan bakınca), -1 saat yönü.")]
        public float spinDirection = 1f;

        [Header("Dikey akım")]
        [Tooltip("Yükselen hava halkasının merkezi = coreRadius * bu değer.")]
        public float updraftRingFactor = 1.35f;
        [Tooltip("Yükselen hava halkasının genişliği (m).")]
        public float updraftRingWidth = 12f;
        public float maxUpdraft = 4.8f;
        [Tooltip("Girdabın gözünde aşağı çeken akım (m/s, pozitif = aşağı).")]
        public float coreDowndraft = 7f;
        [Tooltip("Duvar kenarlarındaki hafif çöken hava (m/s).")]
        public float wallSink = 0.8f;

        [Header("Radyal akım")]
        [Tooltip("Dipte merkeze çeken, tepede dışarı iten akım (m/s).")]
        public float radialStrength = 1.5f;

        [Header("Türbülans (Perlin)")]
        public float turbulenceStrength = 2.2f;
        public float turbulenceScale = 0.06f;
        public float turbulenceSpeed = 0.35f;

        [Header("Yükseklik bölgeleri")]
        [Tooltip("Çukurun derinliği / çıkış yüksekliği (m).")]
        public float pitHeight = 220f;
        [Tooltip("x: 0..1 yükseklik, y: teğetsel çarpan")]
        public AnimationCurve tangentialByHeight = new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1, 1.5f));
        public AnimationCurve updraftByHeight = new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(1, 1.15f));
        public AnimationCurve turbulenceByHeight = new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.5f, 1.3f), new Keyframe(1, 2.6f));

        static readonly List<WindVolume> volumes = new List<WindVolume>();
        public static void Register(WindVolume v) { if (!volumes.Contains(v)) volumes.Add(v); }
        public static void Unregister(WindVolume v) { volumes.Remove(v); }

        public Vector3 Center => transform.position;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        /// <summary>Herhangi bir yerden güvenli çağrı: alan yoksa sıfır rüzgâr.</summary>
        public static Vector3 SampleGlobal(Vector3 worldPos)
        {
            return Instance != null ? Instance.Sample(worldPos) : Vector3.zero;
        }

        public Vector3 Sample(Vector3 worldPos)
        {
            return Sample(worldPos, out _);
        }

        /// <param name="turbulenceIntensity">0..~1, kamera sarsıntısı/ses için.</param>
        public Vector3 Sample(Vector3 worldPos, out float turbulenceIntensity)
        {
            Vector3 c = Center;
            Vector3 flat = new Vector3(worldPos.x - c.x, 0f, worldPos.z - c.z);
            float r = flat.magnitude;
            float h01 = Mathf.Clamp01((worldPos.y - c.y) / Mathf.Max(1f, pitHeight));

            Vector3 radialDir = r > 0.001f ? flat / r : Vector3.forward;
            Vector3 tangentDir = Vector3.Cross(Vector3.up, radialDir) * spinDirection;

            // --- Tangential: Rankine vortex ---
            float vt = r < coreRadius
                ? maxTangentialSpeed * (r / coreRadius)
                : maxTangentialSpeed * (coreRadius / Mathf.Max(r, 0.001f));
            vt *= tangentialByHeight.Evaluate(h01);

            // --- Vertical ---
            float ringR = coreRadius * updraftRingFactor;
            float ring = Gauss(r - ringR, updraftRingWidth);
            float eye = 1f - Mathf.Clamp01(r / (coreRadius * 0.55f)); // 1 merkezde, 0 gözün dışında
            float vy = maxUpdraft * ring * updraftByHeight.Evaluate(h01)
                       - coreDowndraft * eye * eye
                       - wallSink * Mathf.Clamp01((r - ringR - updraftRingWidth) / 25f);

            // --- Radial: dipte içeri, tepede dışarı ---
            float vr = radialStrength * Mathf.Lerp(-1f, 1f, h01);

            Vector3 wind = tangentDir * vt + Vector3.up * vy + radialDir * vr;

            // --- Turbulence ---
            float tH = turbulenceByHeight.Evaluate(h01) * (1f + eye * 2f);
            float t = Time.time * turbulenceSpeed;
            Vector3 p = worldPos * turbulenceScale;
            Vector3 turb = new Vector3(
                Mathf.PerlinNoise(p.x + t, p.y + 13.1f) - 0.5f,
                Mathf.PerlinNoise(p.y + 41.7f, p.z + t) - 0.5f,
                Mathf.PerlinNoise(p.z + t + 77.3f, p.x) - 0.5f) * 2f;
            wind += turb * (turbulenceStrength * tH);
            turbulenceIntensity = Mathf.Clamp01(tH * turbulenceStrength / 6f);

            for (int i = 0; i < volumes.Count; i++)
                wind += volumes[i].Evaluate(worldPos);

            return wind;
        }

        static float Gauss(float x, float width)
        {
            return Mathf.Exp(-(x * x) / (2f * width * width));
        }

#if UNITY_EDITOR
        [Header("Debug")]
        public bool drawGizmos = true;

        void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            for (int hi = 0; hi <= 6; hi++)
            {
                float y = pitHeight * hi / 6f;
                for (int ri = 1; ri <= 8; ri++)
                {
                    float r = ri * 10f;
                    for (int a = 0; a < 12; a++)
                    {
                        float ang = a * Mathf.PI * 2f / 12f;
                        Vector3 pos = Center + new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                        Vector3 w = Sample(pos);
                        Gizmos.color = w.y > 0 ? Color.green : Color.red;
                        Gizmos.DrawLine(pos, pos + w * 0.5f);
                    }
                }
            }
        }
#endif
    }
}
