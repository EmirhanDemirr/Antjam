using Antjam.Wind;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Hortumun havaya kaldırdığı, girdapta dönerek süzülen kayalar (engel).
    /// Çarpınca:
    ///  - Yavaşsan: 1 sn sersemlersin (kontrol gider, kiwi yalpalar), sonra toparlanırsın.
    ///  - Hızlıysan: kayaya çarpıp sekersin, sersemlemezsin ama hızın düşer.
    /// Çarpma tepkisi RockObstacle'da. Çukur (WindField) olan sahnelerde kendiliğinden kurulur.
    /// </summary>
    public class FloatingRocks : MonoBehaviour
    {
        [Header("Dağılım")]
        public int count = 32; // (Emir) 26 → 32: biraz daha kalabalık
        [Tooltip("Kayaların bulunduğu yükseklik aralığı, çukur yüksekliğinin oranı olarak (çukur uzayınca kayalar da yayılır)")]
        [Range(0f, 1f)] public float minHeight01 = 0.16f, maxHeight01 = 0.93f;
        [Tooltip("Kaya sayısı 220 m yükseklik için; çukur uzadıkça aynı yoğunlukta artar")]
        public bool scaleCountWithHeight = true;
        [Tooltip("Girdap ekseninden en az uzaklık (m)")]
        public float minRadius = 14f;
        [Tooltip("Çukur duvarına bu oranın ötesine yaklaşmasın")]
        [Range(0.3f, 1f)] public float wallMargin = 0.78f;
        public Vector2 sizeRange = new Vector2(1.6f, 4.2f);
        public int seed = 11;

        [Header("Hareket")]
        [Tooltip("Rüzgârın teğetsel hızına göre dönüş hızı çarpanı")]
        public float orbitMultiplier = 0.55f;
        public float bobAmount = 2f;
        public float tumble = 18f;

        struct Rock { public Transform t; public float angle, radius, height, bobPhase, spin; public Vector3 spinAxis; }
        Rock[] rocks;
        Vector3 center;
        float pitBottomRadius = 48f, pitTopRadius = 95f, pitHeight = 220f;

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
            if (WindField.Instance == null || FindAnyObjectByType<FloatingRocks>() != null) return;
            new GameObject("[Obstacles] FloatingRocks").AddComponent<FloatingRocks>();
        }

        void Start()
        {
            var field = WindField.Instance;
            if (field == null) { enabled = false; return; }
            center = field.Center;
            pitHeight = field.pitHeight;
            var pit = FindAnyObjectByType<PitGenerator>();
            if (pit != null) { pitBottomRadius = pit.bottomRadius; pitTopRadius = pit.topRadius; pitHeight = pit.height; }

            var mat = FindRockMaterial();
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            var meshes = new Mesh[4];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = RockMesh(i * 17.3f + seed);

            int n = scaleCountWithHeight ? Mathf.RoundToInt(count * pitHeight / 220f) : count;
            rocks = new Rock[Mathf.Max(0, n)];
            for (int i = 0; i < rocks.Length; i++)
            {
                float h = R(minHeight01, maxHeight01) * pitHeight;
                float wall = Mathf.Lerp(pitBottomRadius, pitTopRadius, Mathf.Clamp01(h / Mathf.Max(1f, pitHeight))) * wallMargin;
                float size = R(sizeRange.x, sizeRange.y);

                var go = new GameObject("FloatingRock_" + i);
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(size * R(0.8f, 1.2f), size * R(0.6f, 0.95f), size * R(0.8f, 1.2f));
                go.transform.rotation = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360));
                go.AddComponent<MeshFilter>().sharedMesh = meshes[i % meshes.Length];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;

                // Tetikleyici: fiziksel itme yerine kendi tepkimizi veriyoruz (RockObstacle)
                var col = go.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.5f;
                var rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                go.AddComponent<RockObstacle>();

                rocks[i] = new Rock
                {
                    t = go.transform,
                    angle = R(0f, Mathf.PI * 2f),
                    radius = R(minRadius, Mathf.Max(minRadius + 1f, wall)),
                    height = h,
                    bobPhase = R(0f, 10f),
                    spin = R(0.5f, 1.5f) * tumble,
                    spinAxis = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized,
                };
                go.transform.position = PositionOf(rocks[i]);
            }
        }

        Vector3 PositionOf(in Rock r)
        {
            return center + new Vector3(Mathf.Cos(r.angle) * r.radius,
                                        r.height + Mathf.Sin(Time.time * 0.5f + r.bobPhase) * bobAmount,
                                        Mathf.Sin(r.angle) * r.radius);
        }

        void FixedUpdate()
        {
            if (rocks == null) return;
            var field = WindField.Instance;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < rocks.Length; i++)
            {
                ref var r = ref rocks[i];
                // Rüzgârın bu noktadaki teğetsel hızıyla dön (ağır kaya: rüzgârdan yavaş)
                float vt = 6f;
                if (field != null)
                {
                    Vector3 p = r.t.position;
                    Vector3 w = field.Sample(p);
                    Vector3 radial = new Vector3(p.x - center.x, 0f, p.z - center.z);
                    Vector3 tangent = Vector3.Cross(Vector3.up, radial.normalized);
                    vt = Vector3.Dot(w, tangent);
                }
                r.angle += vt * orbitMultiplier / Mathf.Max(1f, r.radius) * dt;
                var body = r.t.GetComponent<Rigidbody>();
                body.MovePosition(PositionOf(r));
                body.MoveRotation(Quaternion.AngleAxis(r.spin * dt, r.spinAxis) * body.rotation);
            }
        }

        static Material FindRockMaterial()
        {
            foreach (var mr in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var m = mr.sharedMaterial;
                if (m != null && m.name.StartsWith("M_Rock")) return m;
            }
            return new Material(Shader.Find("Standard")) { name = "FloatingRock", color = new Color(0.36f, 0.36f, 0.36f) };
        }

        /// <summary>Gürültüyle bozulmuş küre: her biri farklı, köşeli kaya.</summary>
        static Mesh RockMesh(float noiseSeed)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);
            var m = new Mesh { name = "FloatingRockMesh", hideFlags = HideFlags.DontSave };
            var verts = src.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                Vector3 n = v.normalized;
                // Aynı noktadaki (dikiş) köşeler aynı yer değiştirmeyi alsın diye konuma bağlı gürültü
                float a = Mathf.PerlinNoise(n.x * 2.1f + noiseSeed, n.y * 2.1f + n.z * 1.3f);
                float b = Mathf.PerlinNoise(n.z * 4.3f + noiseSeed * 0.7f, n.x * 4.3f - n.y);
                float d = 0.78f + a * 0.32f + b * 0.12f;
                // Altı biraz düz: kopmuş zemin parçası gibi
                if (n.y < -0.55f) d *= Mathf.Lerp(1f, 0.82f, Mathf.InverseLerp(-0.55f, -1f, n.y));
                verts[i] = n * 0.5f * d;
            }
            m.vertices = verts;
            m.triangles = src.triangles;
            m.uv = src.uv;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
