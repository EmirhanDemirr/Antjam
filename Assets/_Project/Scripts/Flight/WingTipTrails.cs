using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Flight
{
    /// <summary>
    /// Uçarken kanat uçlarından iz (trail) bırakır. İzin parlaklığı, genişliği ve uzunluğu
    /// kiwinin havaya göre hızıyla (Airspeed) artar.
    /// Oyun açılınca kiwiye kendiliğinden eklenir; sahneye/prefab'e elle koymaya gerek yok.
    /// İz saydam olduğu için StylePostFX'in siyah-beyaz filtresinden geçmez, rengini korur.
    /// </summary>
    [DisallowMultipleComponent]
    public class WingTipTrails : MonoBehaviour
    {
        [Header("Hız → yoğunluk")]
        [Tooltip("Bu hızın altında iz en zayıf haliyle (Base Intensity) kalır (m/s)")]
        public float minSpeed = 9f;
        [Tooltip("Yavaş uçarken bile görünen en düşük yoğunluk (0 = yavaşta iz yok)")]
        [Range(0f, 1f)] public float baseIntensity = 0.18f;
        [Tooltip("Bu hızda iz en yoğun (m/s). Sonic burst 40 m/s'de.")]
        public float maxSpeed = 40f;
        [Tooltip("Yoğunluk eğrisi: 1 doğrusal, büyüdükçe iz ancak yüksek hızda belirginleşir")]
        public float curve = 1.4f;

        [Header("Görünüm")]
        public Color color = new Color(0.92f, 0.94f, 1f);
        [Range(0f, 1f)] public float maxAlpha = 0.7f;
        public float minWidth = 0.01875f, maxWidth = 0.1f;
        [Tooltip("İzin ömrü (sn): yavaşta kısa, hızlıda uzun")]
        public float minTime = 0.12f, maxTime = 0.55f;
        [Tooltip("Kanat kapalıyken (Shift) iz bu oranda kalır")]
        [Range(0f, 1f)] public float foldedFactor = 0.6f;

        KiwiController kiwi;
        WingRig rig;
        Tip right, left;
        Material mat;
        Vector3 lastPos;

        class Tip
        {
            public Transform host;      // WingMesh_R / WingMesh_L
            public Transform point;     // uçtaki boş obje
            public TrailRenderer trail;
            public Mesh lastMesh;
            public Bounds lastBounds;
        }

        // ------------------------------------------------------------ Otomatik kurulum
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
            var k = FindAnyObjectByType<KiwiController>();
            if (k != null && k.GetComponent<WingTipTrails>() == null) k.gameObject.AddComponent<WingTipTrails>();
        }

        void Start()
        {
            kiwi = GetComponent<KiwiController>();
            rig = kiwi != null && kiwi.wingRig != null ? kiwi.wingRig : GetComponentInChildren<WingRig>(true);
            // Sprites/Default: rüzgâr partikülleriyle aynı shader, build'e her zaman dahil.
            mat = new Material(Shader.Find("Sprites/Default")) { name = "WingTipTrail" };
            right = new Tip();
            left = new Tip();
            lastPos = transform.position;
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }

        void LateUpdate()
        {
            if (kiwi == null || rig == null) return;

            bool flying = kiwi.HasWings && kiwi.CurrentMode == KiwiController.Mode.Air;
            float t = Mathf.Clamp01(Mathf.InverseLerp(minSpeed, maxSpeed, kiwi.Airspeed));
            t = Mathf.Lerp(baseIntensity, 1f, Mathf.Pow(t, Mathf.Max(0.01f, curve)));
            t *= Mathf.Lerp(1f, foldedFactor, kiwi.Tuck);
            if (!flying) t = 0f;

            // Tezgâha dönme (R) gibi ışınlanmalarda eski yerden yeniye uzun çizgi çekilmesin
            Vector3 pos = transform.position;
            if ((pos - lastPos).sqrMagnitude > 8f * 8f)
            {
                if (right.trail != null) right.trail.Clear();
                if (left.trail != null) left.trail.Clear();
            }
            lastPos = pos;

            UpdateTip(right, rig.rightPivot, "WingMesh_R", false, t);
            UpdateTip(left, rig.leftPivot, "WingMesh_L", true, t);
        }

        void UpdateTip(Tip tip, Transform pivot, string meshName, bool isLeft, float t)
        {
            if (tip.host == null)
            {
                if (pivot == null) return;
                tip.host = pivot.Find(meshName);   // WingRig kanadı ilk Build'de oluşturur
                if (tip.host == null) return;
                CreateTrail(tip, isLeft ? "TipTrail_L" : "TipTrail_R");
            }

            var mf = tip.host.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            var hostRenderer = tip.host.GetComponent<MeshRenderer>();
            bool visible = mesh != null && hostRenderer != null && hostRenderer.enabled;

            // Kanat yeniden tasarlanınca uç noktası değişir
            if (mesh != null && (mesh != tip.lastMesh || mesh.bounds != tip.lastBounds))
            {
                tip.point.localPosition = FindTip(mesh, isLeft);
                tip.lastMesh = mesh;
                tip.lastBounds = mesh.bounds;
            }

            float k = visible ? t : 0f;
            var tr = tip.trail;
            tr.emitting = k > 0.01f;
            tr.time = Mathf.Lerp(minTime, maxTime, k);
            tr.widthMultiplier = Mathf.Lerp(minWidth, maxWidth, k);

            var c0 = color; c0.a = maxAlpha * k;
            var c1 = color; c1.a = 0f;
            tr.startColor = c0;
            tr.endColor = c1;
        }

        void CreateTrail(Tip tip, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(tip.host, false);
            tip.point = go.transform;

            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = mat;
            tr.emitting = false;
            tr.minVertexDistance = 0.08f;
            tr.numCapVertices = 2;
            tr.alignment = LineAlignment.View;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            // Uçta ince, kuyrukta sivrilen iz
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            tip.trail = tr;
        }

        /// <summary>Gövdeden en uzak köşe(ler)in ortası: kanadın ucu.</summary>
        static Vector3 FindTip(Mesh mesh, bool isLeft)
        {
            var verts = mesh.vertices;
            if (verts.Length == 0) return Vector3.zero;
            float best = float.MinValue;
            foreach (var v in verts)
            {
                float x = isLeft ? -v.x : v.x;
                if (x > best) best = x;
            }
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var v in verts)
            {
                float x = isLeft ? -v.x : v.x;
                if (x >= best - 0.02f) { sum += v; n++; }
            }
            var p = sum / Mathf.Max(1, n);
            p.y = 0f; // kalınlığın ortası
            return p;
        }
    }
}
