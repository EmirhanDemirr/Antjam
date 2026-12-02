using Antjam.Wind;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Çukurun ağzından dibe kadar çapraz inen belirgin güneş huzmeleri (god rays).
    /// Güneş yönünde ~38° eğik, zemine kadar uzanır; tek tek ya da paralel ince demetler halinde.
    /// Her huzme kendi ekseni etrafında kameraya döner (silindirik billboard), yavaşça nefes alır ve kayar,
    /// kamera içine girince söner. Görünüm ön ayarları (LookPresets) renk ve gücünü değiştirir.
    /// Varken Emir'in hafif PitGodRays huzmeleri kapatılır (üst üste binmesin).
    /// </summary>
    public class PitSunShafts : MonoBehaviour
    {
        public static PitSunShafts Instance { get; private set; }

        [Header("Huzmeler")]
        public int groups = 12;
        [Tooltip("Dikeyden eğim (derece)")]
        [Range(10f, 60f)] public float tilt = 38f;
        public Vector2 width = new Vector2(1f, 3.5f);

        [Header("Görünüm")]
        public Color color = new Color(1f, 0.9f, 0.66f);
        [Range(0f, 2f)] public float intensity = 1f;
        [Range(0f, 1f)] public float alpha = 0.55f;
        [Range(0f, 1f)] public float breathe = 0.3f;

        class Shaft { public Transform t; public Material m; public Vector3 top, ground; public float w, len, phase, speed, a, lenMul; }
        float topY, maxTilt;
        PitGenerator pitRef;
        Shaft[] shafts;
        Vector3 dir;
        static Mesh quad;
        static Texture2D tex;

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
            if (WindField.Instance == null || FindAnyObjectByType<PitSunShafts>() != null) return;
            new GameObject("[FX] PitSunShafts").AddComponent<PitSunShafts>();
        }

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (shafts != null) foreach (var s in shafts) if (s != null && s.m != null) Destroy(s.m);
        }

        void Start()
        {
            var pit = FindAnyObjectByType<PitGenerator>();
            var field = WindField.Instance;
            if (pit == null || field == null) { enabled = false; return; }

            // Emir'in hafif huzmeleri bunlarla üst üste binmesin
            foreach (var old in FindObjectsByType<PitGodRays>(FindObjectsSortMode.None)) old.gameObject.SetActive(false);

            Light sun = RenderSettings.sun;
            if (sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
            Vector3 h = sun != null ? Vector3.ProjectOnPlane(sun.transform.forward, Vector3.up) : new Vector3(0.6f, 0f, 0.4f);
            if (h.sqrMagnitude < 0.01f) h = new Vector3(0.6f, 0f, 0.4f);
            h.Normalize();
            // Eğim çukurun derinliğine göre sınırlı: huzme ağızdan girip tabana insin (yoksa duvarın arkasında kalır)
            pitRef = pit;
            maxTilt = Mathf.Atan((pit.topRadius * 0.75f + pit.bottomRadius * 0.55f) / Mathf.Max(1f, pit.height)) * Mathf.Rad2Deg;
            dir = (h * Mathf.Tan(Mathf.Min(tilt, maxTilt) * Mathf.Deg2Rad) + Vector3.down).normalized;

            Vector3 c = pit.transform.position;
            topY = c.y + pit.height;
            var shader = Resources.Load<Shader>("Antjam/SunShaft");
            if (shader == null || !shader.isSupported) shader = Shader.Find("Sprites/Default");
            var list = new System.Collections.Generic.List<Shaft>();
            var rnd = new System.Random(pit.seed * 31 + 5);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            for (int g = 0; g < groups; g++)
            {
                // Huzme çukur ağzındaki bir noktadan girer ve tabana iner (taban dışına düşerse başka nokta dene)
                Vector3 ground = Vector3.zero; bool ok = false;
                for (int tries = 0; tries < 30 && !ok; tries++)
                {
                    float ang = R(0f, Mathf.PI * 2f), rr = Mathf.Sqrt(R(0f, 1f)) * pit.topRadius * 0.75f;
                    Vector3 top0 = new Vector3(c.x + Mathf.Cos(ang) * rr, topY, c.z + Mathf.Sin(ang) * rr);
                    Vector3 gp = top0 + dir * ((topY - c.y) / Mathf.Max(0.2f, -dir.y));
                    float rad = new Vector2(gp.x - c.x, gp.z - c.z).magnitude;
                    if (rad > pit.bottomRadius * 0.88f) continue;
                    float gy = c.y + pit.FloorHeight(rad);
                    ground = top0 + dir * ((topY - gy) / Mathf.Max(0.2f, -dir.y));
                    ok = true;
                }
                if (!ok) continue;
                int beams = rnd.NextDouble() < 0.35 ? 1 : rnd.Next(2, 5);           // tek ya da paralel demet
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized;
                float baseW = R(width.x, width.y);
                for (int b = 0; b < beams; b++)
                {
                    float w = beams == 1 ? baseW : baseW * R(0.35f, 0.7f);
                    Vector3 g2 = ground + side * (b - (beams - 1) * 0.5f) * baseW * R(1.4f, 2.2f);
                    float len = (topY - g2.y) / Mathf.Max(0.2f, -dir.y);
                    var s = new Shaft
                    {
                        ground = g2, lenMul = 1f,
                        top = g2 - dir * len,
                        w = w, len = len * R(1f, 1.05f),
                        phase = R(0f, 100f), speed = R(0.5f, 1.4f), a = R(0.6f, 1f)
                    };
                    var go = new GameObject("SunShaft");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = Quad();
                    var mr = go.AddComponent<MeshRenderer>();
                    s.m = new Material(shader) { name = "SunShaft", mainTexture = Texture() };
                    mr.sharedMaterial = s.m;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    s.t = go.transform;
                    list.Add(s);
                }
            }
            shafts = list.ToArray();
        }

        /// <summary>Güneş yönü değişince (ışık ayar paneli) huzmeleri aynı zemin noktalarından yeni açıyla yeniden kurar.</summary>
        public void SetSun(Vector3 sunForward)
        {
            Vector3 h = Vector3.ProjectOnPlane(sunForward, Vector3.up);
            if (h.sqrMagnitude < 0.01f) h = new Vector3(0.6f, 0f, 0.4f);
            h.Normalize();
            // Eğim güneşin yüksekliğinden: tepedeyken dik, alçaldıkça yatık (çukura girebilsin diye sınırlı)
            float elev = Mathf.Asin(Mathf.Clamp(-sunForward.y, -1f, 1f)) * Mathf.Rad2Deg;
            tilt = Mathf.Clamp(90f - elev, 10f, 55f);
            dir = (h * Mathf.Tan(Mathf.Min(tilt, maxTilt > 0f ? maxTilt : tilt) * Mathf.Deg2Rad) + Vector3.down).normalized;
            if (shafts == null) return;
            foreach (var s in shafts)
            {
                if (s.ground == Vector3.zero) continue;
                s.len = (topY - s.ground.y) / Mathf.Max(0.2f, -dir.y);
                s.top = s.ground - dir * s.len;
            }
        }

        void LateUpdate()
        {
            if (shafts == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 camPos = cam.transform.position;
            float time = Time.time;
            Vector3 side = Vector3.Cross(dir, Vector3.up).normalized;

            foreach (var s in shafts)
            {
                Vector3 top = s.top + side * Mathf.Sin(time * 0.04f * s.speed + s.phase) * s.w * 0.5f;
                Vector3 mid = top + dir * s.len * 0.5f;
                Vector3 right = Vector3.Cross(dir, camPos - mid);
                if (right.sqrMagnitude < 0.0001f) right = side;
                right.Normalize();
                Vector3 fwd = Vector3.Cross(right, dir);
                s.t.SetPositionAndRotation(top, Quaternion.LookRotation(fwd, -dir));
                s.t.localScale = new Vector3(s.w, s.len, 1f);

                float dist = DistanceToSegment(camPos, top, top + dir * s.len);
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Max(1.5f, s.w), Mathf.Max(5f, s.w * 3f), dist));
                float b = 1f - breathe * 0.5f * (1f + Mathf.Sin(time * 0.3f * s.speed + s.phase));
                var c = color;
                c.a = Mathf.Clamp01(alpha * intensity * s.a * b * near);
                s.m.color = c;
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>Üst kenarı pivotta, aşağı (local -Y) uzanan birim şerit.</summary>
        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "SunShaftQuad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, -1f, 0f), new Vector3(0.5f, -1f, 0f) };
            quad.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
            quad.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            quad.RecalculateNormals();
            quad.bounds = new Bounds(new Vector3(0f, -0.5f, 0f), Vector3.one);
            return quad;
        }

        /// <summary>Kenarları belirgin ama yumuşak, üstte ve zemine yakın sönen, içinde toz çizgileri olan doku.</summary>
        static Texture2D Texture()
        {
            if (tex != null) return tex;
            const int w = 64, h = 512;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "SunShaft", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;                       // 1 = üst (çukur ağzı), 0 = zemin
                float along = Mathf.SmoothStep(0f, 0.035f, v) * (1f - Mathf.SmoothStep(0.94f, 1f, v)) * Mathf.Lerp(0.8f, 1f, v);   // dibe kadar görünür, sadece zemine değdiği son metrelerde söner
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float across = 1f - Mathf.SmoothStep(0.45f, 0.9f, u);          // belirgin gövde, kısa yumuşak kenar
                    float dust = 0.8f + 0.2f * Mathf.PerlinNoise(x * 0.4f, y * 0.02f);
                    px[y * w + x] = new Color(1f, 1f, 1f, across * along * dust);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
