using Antjam.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Wind
{
    /// <summary>
    /// Yükselen hava halkasını belirgin yapar (WindField'ın updraft halkası):
    /// - Halka boyunca, oyuncunun yüksekliği çevresinde yukarı akan turkuaz çizgiler (hava yükseliyor).
    /// - Oyuncunun yüksekliğinde, halkanın ortasından geçen ve rüzgâr yönünde dönen ok işaretli bir daire:
    ///   "burada, bu yönde daire çiz". Oyuncu halkanın dışındayken daha belirgin, içindeyken sakin.
    /// Saydam olduğu için siyah-beyaz filtreden etkilenmez. Çukur olan sahnelerde kendiliğinden kurulur.
    /// </summary>
    public class UpdraftGuide : MonoBehaviour
    {
        public Color color = new Color(0.45f, 1f, 0.85f);

        [Header("Yükselen çizgiler")]
        public float streaksPerSecond = 160f;
        public float riseSpeed = 12f;
        public float streakLifetime = 4f;
        [Tooltip("Çizgilerin oyuncunun ne kadar altından doğduğu (m)")]
        public float spawnBelow = 20f;

        [Header("Rehber daire")]
        public float lineWidth = 0.7f;
        [Range(0f, 1f)] public float lineAlphaOutside = 0.55f;
        [Range(0f, 1f)] public float lineAlphaInside = 0.2f;
        [Tooltip("Okların halka boyunca kayma hızı (derece/sn)")]
        public float arrowSpeed = 12f;

        WindField field;
        KiwiController kiwi;
        ParticleSystem ps;
        LineRenderer line;
        Material lineMat, streakMat;
        float ringR, ringW;
        static Texture2D arrowTex, streakTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Install();

        static void Install()
        {
            if (WindField.Instance == null || FindAnyObjectByType<UpdraftGuide>() != null) return;
            new GameObject("[FX] UpdraftGuide").AddComponent<UpdraftGuide>();
        }

        void Start()
        {
            field = WindField.Instance;
            kiwi = FindAnyObjectByType<KiwiController>();
            if (field == null) { enabled = false; return; }
            ringR = field.coreRadius * field.updraftRingFactor;
            ringW = field.updraftRingWidth;
            var shader = Shader.Find("Sprites/Default");

            // --- Yükselen çizgiler: halka çemberi boyunca doğan, yukarı akan partiküller ---
            var pgo = new GameObject("UpdraftStreaks");
            pgo.transform.SetParent(transform, false);
            pgo.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // çember yatay olsun
            ps = pgo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(streakLifetime * 0.7f, streakLifetime);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1200;
            var emission = ps.emission;
            emission.rateOverTime = streaksPerSecond;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = ringR;
            shape.radiusThickness = Mathf.Clamp01(ringW * 0.9f / Mathf.Max(1f, ringR));
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // Üç eksen de aynı modda olmalı (Unity: "Particle Velocity curves must all be in the same mode")
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.75f, riseSpeed * 1.25f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = pgo.GetComponent<ParticleSystemRenderer>();
            streakMat = new Material(shader) { name = "UpdraftStreak", mainTexture = StreakTexture() };
            rend.sharedMaterial = streakMat;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.35f;
            rend.lengthScale = 2f;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            main.startColor = new Color(color.r, color.g, color.b, 0.55f);
            ps.Play();

            // --- Rehber daire: oyuncunun yüksekliğinde, oklu ---
            var lgo = new GameObject("UpdraftGuideRing");
            lgo.transform.SetParent(transform, false);
            line = lgo.AddComponent<LineRenderer>();
            const int seg = 96;
            line.positionCount = seg;
            line.loop = true;
            line.useWorldSpace = false;
            float dir = Mathf.Sign(field.spinDirection == 0f ? 1f : field.spinDirection);
            for (int i = 0; i < seg; i++)
            {
                // Çizgi rüzgârın döndüğü yönde ilerlesin ki oklar o yönü göstersin
                float a = -dir * i * Mathf.PI * 2f / seg;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * ringR, 0f, Mathf.Sin(a) * ringR));
            }
            // Kameraya dönük şerit: daire oyuncunun yüksekliğinde olduğu için yatay şerit kenardan görünmez kalırdı
            line.alignment = LineAlignment.View;
            line.widthMultiplier = lineWidth;
            line.textureMode = LineTextureMode.Tile;
            lineMat = new Material(shader) { name = "UpdraftGuide", mainTexture = ArrowTexture() };
            line.sharedMaterial = lineMat;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (field == null || kiwi == null) return;
            Vector3 c = field.Center;
            Vector3 p = kiwi.transform.position;
            float top = c.y + field.pitHeight;

            // Çizgiler oyuncunun yüksekliği çevresinde doğsun
            float spawnY = Mathf.Clamp(p.y - spawnBelow, c.y + 2f, top);
            ps.transform.position = new Vector3(c.x, spawnY, c.z);

            // Rehber daire: oyuncu yüksekliğinde; oklar rüzgâr yönünde kaysın (halkayı döndürerek)
            var lt = line.transform;
            // Biraz aşağıda: kamera kiwinin üstünden baktığı için daire perspektifte halka gibi okunur
            lt.position = new Vector3(c.x, Mathf.Clamp(p.y - 1.5f, c.y + 2f, top), c.z);
            float dir = Mathf.Sign(field.spinDirection == 0f ? 1f : field.spinDirection);
            lt.rotation = Quaternion.Euler(0f, -dir * Time.time * arrowSpeed, 0f);

            // Oyuncu halkanın içindeyse sakin, dışındaysa belirgin; kanatsızken çok soluk
            float r = new Vector2(p.x - c.x, p.z - c.z).magnitude;
            float inside = 1f - Mathf.Clamp01(Mathf.Abs(r - ringR) / Mathf.Max(1f, ringW));
            float a = Mathf.Lerp(lineAlphaOutside, lineAlphaInside, inside);
            if (!kiwi.HasWings) a *= 0.35f;
            var lc = color;
            lc.a = a;
            line.startColor = lc;
            line.endColor = lc;
        }

        void OnDestroy()
        {
            if (lineMat != null) Destroy(lineMat);
            if (streakMat != null) Destroy(streakMat);
        }

        /// <summary>Şerit dokusu: ortada ileri bakan ok başları, aralarında boşluk (Tile ile tekrarlanır).</summary>
        static Texture2D ArrowTexture()
        {
            if (arrowTex != null) return arrowTex;
            const int w = 64, h = 32;
            arrowTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "UpdraftArrow",
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;            // şerit boyunca 0..1 (bir ok)
                    float v = (y + 0.5f) / h * 2f - 1f;  // enine -1..1
                    // ">" şekli: ucu u=0.7'de
                    float tip = 0.7f - Mathf.Abs(v) * 0.35f;
                    float chevron = 1f - Mathf.Clamp01(Mathf.Abs(u - tip) / 0.07f);
                    // ince taban çizgisi: dairenin kendisi de görünsün
                    float baseLine = 0.35f * Mathf.Exp(-v * v * 30f);
                    float edge = 1f - Mathf.SmoothStep(0.8f, 1f, Mathf.Abs(v));
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(chevron, baseLine) * edge));
                }
            arrowTex.SetPixels(px);
            arrowTex.Apply();
            return arrowTex;
        }

        static Texture2D StreakTexture()
        {
            if (streakTex != null) return streakTex;
            const int size = 32;
            streakTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "UpdraftStreak", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Exp(-r * r * 4f) * (1f - Mathf.SmoothStep(0.7f, 1f, r)));
                }
            streakTex.SetPixels(px);
            streakTex.Apply();
            return streakTex;
        }
    }
}
