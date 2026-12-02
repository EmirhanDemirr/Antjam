using System.Collections.Generic;
using Antjam.Flight;
using Antjam.Level;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Core
{
    /// <summary>
    /// Oyuncu yüzerken etrafında halka halka genişleyip sönen dalgalar.
    /// Her yayılım iç içe 3 dalgadan oluşur (öndeki güçlü, arkadakiler zayıf); her dalga ince parlak bir tepe çizgisi +
    /// hemen içinde hafif koyu çukur bandı (gerçek su halkalarındaki ışık kırılması hissi). Geometri gerçek çember
    /// (doku yok, kenar yumuşaklığı köşe renginden); yarıçap açıya göre çok hafif dalgalanır.
    /// Yerinde dururken seyrek, yüzerken sık; halkalar dünyada kaldığı için yüzdükçe arkada iz bırakır.
    /// </summary>
    public class SwimRipples : MonoBehaviour
    {
        public float idleInterval = 0.6f, moveInterval = 0.26f;
        public float life = 2.2f;
        public float startSize = 1.0f, endSize = 5f;        // dış dalganın çapı (m)
        [Range(0f, 1f)] public float alpha = 0.55f;

        const int Pool = 16, Variants = 4;
        readonly Transform[] rings = new Transform[Pool];
        readonly MeshFilter[] filters = new MeshFilter[Pool];
        readonly Material[] mats = new Material[Pool];
        readonly float[] born = new float[Pool], size = new float[Pool];
        Mesh[] meshes;
        int next;
        KiwiController kiwi;
        float nextFind, nextEmit;
        Vector3 lastPos;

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
            if (FindAnyObjectByType<GameManager>() == null || FindAnyObjectByType<SwimRipples>() != null) return;
            new GameObject("[FX] SwimRipples").AddComponent<SwimRipples>();
        }

        void Awake()
        {
            meshes = new Mesh[Variants];
            for (int v = 0; v < Variants; v++) meshes[v] = RippleMesh(v * 17.3f + 3.1f);
            var shader = Shader.Find("Sprites/Default");   // köşe rengi × _Color, çift yüzlü, alfa karışımlı
            for (int i = 0; i < Pool; i++)
            {
                var go = new GameObject("SwimRipple") { layer = 2 };
                go.transform.SetParent(transform, false);
                filters[i] = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mats[i] = new Material(shader) { renderQueue = 3100, color = Color.clear };   // suyun üstünde çizilsin
                mr.sharedMaterial = mats[i];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                rings[i] = go.transform;
                born[i] = -100f;
            }
        }

        void OnDestroy()
        {
            foreach (var m in mats) if (m != null) Destroy(m);
            if (meshes != null) foreach (var m in meshes) if (m != null) Destroy(m);
        }

        void Update()
        {
            if (kiwi == null)
            {
                if (Time.unscaledTime < nextFind) return;
                nextFind = Time.unscaledTime + 1f;
                kiwi = FindAnyObjectByType<KiwiController>();
                if (kiwi == null) return;
                lastPos = kiwi.transform.position;
            }

            float now = Time.time;
            Vector3 p = kiwi.transform.position;
            float speed = Time.deltaTime > 0f ? Vector3.ProjectOnPlane(p - lastPos, Vector3.up).magnitude / Time.deltaTime : 0f;
            lastPos = p;

            if (kiwi.CurrentMode == KiwiController.Mode.Water && Lake.Instance != null && now >= nextEmit)
            {
                float k = Mathf.InverseLerp(0.3f, 3f, speed);
                nextEmit = now + Mathf.Lerp(idleInterval, moveInterval, k) * Random.Range(0.85f, 1.15f);
                Emit(new Vector3(p.x, Lake.SurfaceY + 0.025f, p.z), Mathf.Lerp(1f, 1.12f, k), Mathf.Lerp(0.8f, 1f, k));
            }

            for (int i = 0; i < Pool; i++)
            {
                if (!rings[i].gameObject.activeSelf) continue;
                float t = (now - born[i]) / life;
                if (t >= 1f) { rings[i].gameObject.SetActive(false); continue; }
                float grow = 1f - Mathf.Pow(1f - t, 2f);                         // hızlı açılır, yavaşlar
                float d = Mathf.Lerp(startSize, endSize, grow) * size[i];
                rings[i].localScale = new Vector3(d, 1f, d);
                float a = Mathf.Clamp01(t / 0.1f) * Mathf.Pow(1f - t, 1.6f) * alpha;
                mats[i].color = new Color(1f, 1f, 1f, a);
            }
        }

        void Emit(Vector3 at, float scale, float strength)
        {
            int i = next; next = (next + 1) % Pool;
            var r = rings[i];
            filters[i].sharedMesh = meshes[Random.Range(0, Variants)];
            r.gameObject.SetActive(true);
            r.position = at;
            r.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            r.localScale = new Vector3(startSize, 1f, startSize);
            born[i] = Time.time;
            size[i] = scale * Random.Range(0.94f, 1.06f) * strength;
            mats[i].color = Color.clear;
        }

        /// <summary>
        /// Birim çaplı (dış dalga r=0.48) iç içe 3 dalga. Radyal profil: [şeffaf] → koyu çukur → [şeffaf] → parlak tepe → [şeffaf].
        /// Tüm satırlar aynı açısal sapmayı paylaşır: dalgalar yuvarlak ve birbirine paralel kalır.
        /// </summary>
        static Mesh RippleMesh(float seed)
        {
            var prof = new List<(float r, Color c)>();
            float[] centers = { 0.33f, 0.405f, 0.48f };
            float[] strength = { 0.35f, 0.6f, 1f };
            for (int k = 0; k < centers.Length; k++)
            {
                float c = centers[k], s = strength[k], w = 0.008f + 0.004f * s;
                Color clear = new Color(1f, 1f, 1f, 0f), clearDark = new Color(0f, 0.08f, 0.1f, 0f);
                prof.Add((c - 3.4f * w, clearDark));
                prof.Add((c - 2.2f * w, new Color(0f, 0.08f, 0.1f, 0.22f * s)));     // çukur: hafif koyu
                prof.Add((c - 1.1f * w, clearDark));
                prof.Add((c - 1.0f * w, clear));
                prof.Add((c, new Color(1f, 1f, 1f, s)));                              // tepe: ince parlak çizgi
                prof.Add((c + 1.0f * w, clear));
            }

            const int seg = 128;
            var vs = new List<Vector3>(seg * prof.Count);
            var cs = new List<Color>(seg * prof.Count);
            var ts = new List<int>();
            for (int j = 0; j < seg; j++)
            {
                float a = j * Mathf.PI * 2f / seg;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                // çember üstünde periyodik gürültü: dikiş yok, çok hafif düzensizlik
                float wob = 1f + (Mathf.PerlinNoise(ca * 1.3f + seed, sa * 1.3f + seed * 0.7f) - 0.5f) * 0.035f;
                foreach (var (r, c) in prof)
                {
                    vs.Add(new Vector3(ca * r * wob, 0f, sa * r * wob));
                    cs.Add(c);
                }
            }
            int rows = prof.Count;
            for (int j = 0; j < seg; j++)
            {
                int j1 = (j + 1) % seg;
                for (int k = 0; k < rows - 1; k++)
                {
                    int a = j * rows + k, b = j1 * rows + k, c = j1 * rows + k + 1, d = j * rows + k + 1;
                    ts.Add(a); ts.Add(d); ts.Add(c);
                    ts.Add(a); ts.Add(c); ts.Add(b);
                }
            }
            var m = new Mesh { name = "SwimRipple" };
            m.SetVertices(vs);
            m.SetColors(cs);
            m.SetTriangles(ts, 0);
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            return m;
        }
    }
}
