using Antjam.Wind;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Çukurun ağzından içeri süzülen hafif ışık huzmeleri (god ray).
    /// Güneş (sahnedeki directional light) yönünde uzanan, kenarları ve uçları yumuşak saydam şeritler.
    /// Her huzme kendi ekseni etrafında kameraya döner; yavaşça nefes alır ve kayar.
    /// Kamera bir huzmenin içine girince o huzme söner (yüze yapışan beyaz leke olmasın).
    /// Saydam olduğu için siyah-beyaz filtreden etkilenmez. Çukur (WindField) olan sahnelerde kendiliğinden kurulur.
    /// </summary>
    public class PitGodRays : MonoBehaviour
    {
        [Header("Huzmeler")]
        public int count = 9;
        public float minWidth = 7f, maxWidth = 18f;
        [Tooltip("Huzmelerin başladığı nokta, çukur ağzı yarıçapının bu oranı içinde")]
        [Range(0f, 1f)] public float spread = 0.65f;
        [Tooltip("Çukur yüksekliğinin ne kadarı boyunca uzanacakları")]
        [Range(0.2f, 1.2f)] public float lengthFactor = 0.9f;

        [Header("Görünüm (ufak / hafif)")]
        public Color color = new Color(1f, 0.97f, 0.9f);
        [Range(0f, 1f)] public float alpha = 0.09f;
        [Tooltip("Parlaklığın yavaş dalgalanma oranı")]
        [Range(0f, 1f)] public float breathe = 0.35f;
        public float driftSpeed = 0.6f;

        [Header("Kaynak")]
        [Tooltip("Boşsa sahnedeki ilk directional light kullanılır")]
        public Light sun;
        public float topRadius = 95f;

        class Shaft
        {
            public Transform t;
            public Material m;
            public Vector3 top;
            public float width, length, phase, speed;
        }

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
            if (WindField.Instance == null || FindAnyObjectByType<PitGodRays>() != null) return;
            new GameObject("[FX] PitGodRays").AddComponent<PitGodRays>();
        }

        void Start()
        {
            var field = WindField.Instance;
            if (field == null) { enabled = false; return; }

            var pit = FindAnyObjectByType<PitGenerator>();
            if (pit != null) topRadius = pit.topRadius;

            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                    if (l.type == LightType.Directional) { sun = l; break; }

            dir = sun != null ? sun.transform.forward : new Vector3(0.3f, -1f, 0.2f);
            // Çukura bakabilmesi için en az bu kadar aşağı yönelsin
            if (dir.y > -0.75f) dir = Vector3.Lerp(dir.normalized, Vector3.down, 0.5f);
            dir.Normalize();

            Vector3 c = field.Center;
            float h = field.pitHeight;
            var shader = Shader.Find("Sprites/Default");

            shafts = new Shaft[Mathf.Max(0, count)];
            for (int i = 0; i < shafts.Length; i++)
            {
                // Ağzın içinde rastgele nokta; huzme güneşin geldiği tarafa kaydırılır ki çukura doğru insin
                Vector2 r = Random.insideUnitCircle * topRadius * spread;
                Vector3 back = new Vector3(-dir.x, 0f, -dir.z) * topRadius * 0.25f;
                var s = new Shaft
                {
                    top = new Vector3(c.x + r.x, c.y + h * Random.Range(0.92f, 1.02f), c.z + r.y) + back,
                    width = Random.Range(minWidth, maxWidth),
                    length = h * lengthFactor * Random.Range(0.7f, 1f) / Mathf.Max(0.3f, -dir.y),
                    phase = Random.value * 100f,
                    speed = Random.Range(0.6f, 1.4f)
                };

                var go = new GameObject("GodRay_" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = Quad();
                var mr = go.AddComponent<MeshRenderer>();
                s.m = new Material(shader) { name = "GodRay", mainTexture = Texture() };
                mr.sharedMaterial = s.m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                s.t = go.transform;
                shafts[i] = s;
            }
        }

        void LateUpdate()
        {
            if (shafts == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 camPos = cam.transform.position;
            float time = Time.time;

            foreach (var s in shafts)
            {
                // Yavaş yanal kayma: ışık bulutların arasından geçiyormuş gibi
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized;
                Vector3 top = s.top + side * Mathf.Sin(time * 0.05f * driftSpeed * s.speed + s.phase) * s.width * 0.6f;

                // Silindirik billboard: huzme ekseni sabit, yüzü kameraya döner
                Vector3 mid = top + dir * s.length * 0.5f;
                Vector3 toCam = camPos - mid;
                Vector3 right = Vector3.Cross(dir, toCam);
                if (right.sqrMagnitude < 0.0001f) right = side;
                right.Normalize();
                Vector3 fwd = Vector3.Cross(right, dir);
                s.t.SetPositionAndRotation(top, Quaternion.LookRotation(fwd, -dir));
                s.t.localScale = new Vector3(s.width, s.length, 1f);

                // Kamera huzmeye çok yakınsa sönsün
                float dist = DistanceToSegment(camPos, top, top + dir * s.length);
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.width * 0.3f, s.width * 1.4f, dist));

                float b = 1f - breathe * 0.5f * (1f + Mathf.Sin(time * 0.35f * s.speed + s.phase));
                var c = color;
                c.a = alpha * b * near;
                s.m.color = c;
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        void OnDestroy()
        {
            if (shafts == null) return;
            foreach (var s in shafts) if (s != null && s.m != null) Destroy(s.m);
        }

        /// <summary>Üst kenarı pivotta, aşağı (local -Y) uzanan birim şerit.</summary>
        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "GodRayQuad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, -1f, 0f), new Vector3(0.5f, -1f, 0f)
            };
            quad.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
            quad.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            quad.RecalculateNormals();
            quad.bounds = new Bounds(new Vector3(0f, -0.5f, 0f), new Vector3(1f, 1f, 1f));
            return quad;
        }

        /// <summary>Enine yumuşak, boyuna iki uçta sönen, içinde hafif çizgiler olan doku.</summary>
        static Texture2D Texture()
        {
            if (tex != null) return tex;
            const int w = 64, h = 256;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "GodRay",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 1 = üst (çukur ağzı), 0 = alt
                float along = Mathf.SmoothStep(0f, 0.45f, v) * (1f - Mathf.SmoothStep(0.88f, 1f, v));
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f;
                    float across = Mathf.Exp(-u * u * 3f) * (1f - Mathf.SmoothStep(0.75f, 1f, Mathf.Abs(u)));
                    // Huzmenin içinde boyuna ince çizgiler
                    float streak = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.35f, 3.7f);
                    px[y * w + x] = new Color(1f, 1f, 1f, across * along * streak);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
