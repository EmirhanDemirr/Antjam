using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Hub (tezgâhlı çıkıntı) noktalarını belirginleştirir:
    /// - Uzaktan görünen, yukarı doğru sönen sıcak sarı bir ışık sütunu (yaklaşınca söner).
    /// - Platformun kenarında, iniş alanını gösteren yavaşça nabız atan bir halka.
    /// Her tezgâha kendiliğinden eklenir. Saydam olduğu için siyah-beyaz filtreden etkilenmez.
    /// </summary>
    public class HubBeacon : MonoBehaviour
    {
        public Color color = new Color(1f, 0.8f, 0.32f);

        [Header("Işık sütunu")]
        public float pillarHeight = 70f;
        public float pillarWidth = 2.6f;
        [Range(0f, 1f)] public float pillarAlpha = 0.28f;
        [Tooltip("Bu mesafeden yakında sütun tamamen söner (m)")]
        public float pillarHideDistance = 12f;
        [Tooltip("Bu mesafeden uzakta sütun tam görünür (m)")]
        public float pillarShowDistance = 35f;

        [Header("Kenar halkası")]
        [Range(0f, 1f)] public float ringAlpha = 0.55f;
        public float pulseSpeed = 1.4f;

        [Header("Sıradaki hub: ekranda görününce nefes alır")]
        [Tooltip("Nefes döngüsü süresi (sn)")]
        public float breathPeriod = 2.6f;
        [Tooltip("Nefesin en parlak anında sütun/halka opaklığı bu kata çıkar")]
        public float breathBoost = 2.6f;
        [Tooltip("Sıradaki hub'ın sütunu bu mesafeye kadar sönmez (m)")]
        public float nextHideDistance = 6f;

        Transform pillar, ring;
        Material pillarMat, ringMat;
        float phase, highlight;
        Workbench bench;
        static Mesh pillarMesh;
        static Texture2D pillarTex, ringTex;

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
            foreach (var w in FindObjectsByType<Workbench>(FindObjectsInactive.Include))
                if (w.GetComponent<HubBeacon>() == null) w.gameObject.AddComponent<HubBeacon>();
        }

        void Start()
        {
            phase = Random.value * 10f;
            bench = GetComponent<Workbench>();
            var shader = Shader.Find("Sprites/Default");

            // Tezgâhın durduğu zemini bul: halka onun üst yüzeyine, platformun yarıçapında
            Vector3 groundPos = transform.position;
            float radius = 4f;
            Vector3? ringCenter = null;
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 2f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform) || hit.rigidbody != null) continue; // tezgâhın kendisi / kiwi değil
                groundPos = hit.point;
                var platform = FindPlatform(hit.collider.transform);
                if (platform != null)
                {
                    var r = platform.GetComponent<Renderer>();
                    if (r != null) radius = Mathf.Max(r.bounds.extents.x, r.bounds.extents.z);
                    ringCenter = new Vector3(platform.position.x, hit.point.y, platform.position.z);
                }
                break;
            }

            // Işık sütunu (tezgâha bağlı değil: tezgâhın ölçeği bozmasın)
            var p = new GameObject("HubPillar");
            p.transform.position = groundPos;
            p.AddComponent<MeshFilter>().sharedMesh = PillarMesh();
            var pr = p.AddComponent<MeshRenderer>();
            pillarMat = new Material(shader) { name = "HubPillar", mainTexture = PillarTexture() };
            pr.sharedMaterial = pillarMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            p.transform.localScale = new Vector3(pillarWidth, pillarHeight, 1f);
            pillar = p.transform;

            // Kenar halkası (çıkıntısı olmayan tezgâhta küçük bir halka olarak kalır)
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "HubRing";
            Destroy(q.GetComponent<Collider>());
            q.transform.position = (ringCenter ?? groundPos) + Vector3.up * 0.06f;
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = Vector3.one * radius * 2f;
            var qr = q.GetComponent<MeshRenderer>();
            ringMat = new Material(shader) { name = "HubRing", mainTexture = RingTexture() };
            qr.sharedMaterial = ringMat;
            qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            qr.receiveShadows = false;
            ring = q.transform;
        }

        static Transform FindPlatform(Transform t)
        {
            // Ledge prefab'ında üst yüzey "Rock" adlı silindir
            for (var cur = t; cur != null; cur = cur.parent)
            {
                if (cur.name.StartsWith("Ledge"))
                {
                    var rock = cur.Find("Rock");
                    return rock != null ? rock : t;
                }
            }
            return null;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || pillar == null) return;

            // Sütun: dikey eksende kameraya dön, yakında sön
            Vector3 to = cam.transform.position - pillar.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f) pillar.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
            float d = to.magnitude;

            // Sıradaki hub kameranın görüş alanındaysa nefes alır; değilse normal haline yumuşakça döner
            bool isNext = bench != null && HubWaypoint.Next == bench;
            bool inView = isNext && InView(cam, ring != null ? ring.position + Vector3.up * 1.5f : transform.position);
            highlight = Mathf.MoveTowards(highlight, inView ? 1f : 0f, Time.deltaTime * 1.5f);
            // Nefes: yavaş yükselir, yavaş iner (sinüsün yumuşatılmış hali)
            float breath = Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.2f, breathPeriod)));
            float boost = 1f + highlight * (breathBoost - 1f) * breath;
            float dim = Mathf.Lerp(1f, 0.55f + 0.45f * breath, highlight); // nefes verirken biraz da söner

            float hide = Mathf.Lerp(pillarHideDistance, nextHideDistance, highlight);
            float vis = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hide, Mathf.Max(hide + 1f, pillarShowDistance), d));
            float pulse = Mathf.Lerp(0.85f + 0.15f * Mathf.Sin(Time.time * pulseSpeed + phase), 1f, highlight);

            var c = color;
            c.a = Mathf.Clamp01(pillarAlpha * vis * pulse * boost * dim);
            pillarMat.color = c;

            c = color;
            float ringPulse = Mathf.Lerp(0.7f + 0.3f * Mathf.Sin(Time.time * pulseSpeed * 1.5f + phase), 1f, highlight);
            c.a = Mathf.Clamp01(ringAlpha * ringPulse * Mathf.Lerp(1f, 0.35f + 1.3f * breath, highlight));
            ringMat.color = c;
        }

        static bool InView(Camera cam, Vector3 world)
        {
            Vector3 v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
        }

        void OnDestroy()
        {
            if (pillarMat != null) Destroy(pillarMat);
            if (ringMat != null) Destroy(ringMat);
            if (pillar != null) Destroy(pillar.gameObject);
            if (ring != null) Destroy(ring.gameObject);
        }

        /// <summary>Tabanı pivotta, yukarı (+Y) uzanan birim şerit.</summary>
        static Mesh PillarMesh()
        {
            if (pillarMesh != null) return pillarMesh;
            pillarMesh = new Mesh { name = "HubPillar", hideFlags = HideFlags.DontSave };
            pillarMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f)
            };
            pillarMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            pillarMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            pillarMesh.RecalculateNormals();
            pillarMesh.RecalculateBounds();
            return pillarMesh;
        }

        static Texture2D PillarTexture()
        {
            if (pillarTex != null) return pillarTex;
            const int w = 32, h = 128;
            pillarTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "HubPillar", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 = taban, 1 = tepe
                float along = Mathf.SmoothStep(0f, 0.04f, v) * Mathf.Pow(1f - v, 1.6f); // tabanda parlak, yukarı söner
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f;
                    float across = Mathf.Exp(-u * u * 4f) * (1f - Mathf.SmoothStep(0.8f, 1f, Mathf.Abs(u)));
                    px[y * w + x] = new Color(1f, 1f, 1f, across * along);
                }
            }
            pillarTex.SetPixels(px);
            pillarTex.Apply();
            return pillarTex;
        }

        static Texture2D RingTexture()
        {
            if (ringTex != null) return ringTex;
            const int size = 128;
            ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HubRing", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Kenarda ince parlak çizgi + içeri doğru hafif dolgu
                    float edge = Mathf.Exp(-Mathf.Pow((r - 0.93f) / 0.035f, 2f));
                    float fill = 0.12f * Mathf.SmoothStep(0.5f, 0.93f, r) * (r < 0.95f ? 1f : 0f);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(edge + fill) * (r < 1f ? 1f : 0f));
                }
            ringTex.SetPixels(px);
            ringTex.Apply();
            return ringTex;
        }
    }
}
