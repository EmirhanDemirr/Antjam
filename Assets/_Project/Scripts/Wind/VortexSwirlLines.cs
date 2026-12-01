using UnityEngine;

namespace Antjam.Wind
{
    /// <summary>
    /// Girdabın etrafında sarmal çizen büyük yeşil çizgiler (konsept çizimindeki gibi).
    /// TrailRenderer'lı görünmez objeleri sarmal yörüngede döndürür.
    /// Menüde "düşüş" illüzyonu için riseSpeed pozitif verilir.
    /// </summary>
    public class VortexSwirlLines : MonoBehaviour
    {
        public int lineCount = 14;
        public float minRadius = 3f;
        public float maxRadius = 9f;
        public float height = 30f;
        [Tooltip("Derece/saniye")]
        public float angularSpeed = 140f;
        [Tooltip("Çizgilerin dikey hızı (m/s). Pozitif = yukarı akar, karakter düşüyormuş gibi görünür.")]
        public float riseSpeed = 12f;
        public float trailTime = 0.6f;
        public float width = 0.35f;
        public Color lineColor = new Color(0.92f, 0.92f, 0.92f, 0.75f);
        public Material material;

        struct Line { public Transform t; public float angle, radius, y, speedMul; public TrailRenderer trail; }
        Line[] lines;

        void Start()
        {
            lines = new Line[lineCount];
            for (int i = 0; i < lineCount; i++)
            {
                var go = new GameObject("SwirlLine_" + i);
                go.transform.SetParent(transform, false);
                var tr = go.AddComponent<TrailRenderer>();
                tr.time = trailTime * Random.Range(0.7f, 1.3f);
                tr.widthMultiplier = width * Random.Range(0.6f, 1.2f);
                tr.widthCurve = new AnimationCurve(new Keyframe(0, 0.2f), new Keyframe(0.3f, 1f), new Keyframe(1, 0f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(lineColor, 0), new GradientColorKey(lineColor * 0.7f, 1) },
                          new[] { new GradientAlphaKey(lineColor.a, 0), new GradientAlphaKey(0, 1) });
                tr.colorGradient = g;
                tr.numCapVertices = 4;
                tr.minVertexDistance = 0.15f;
                if (material != null) tr.sharedMaterial = material;

                lines[i] = new Line
                {
                    t = go.transform,
                    trail = tr,
                    angle = Random.Range(0f, 360f),
                    radius = Random.Range(minRadius, maxRadius),
                    y = Random.Range(-height * 0.5f, height * 0.5f),
                    speedMul = Random.Range(0.7f, 1.3f),
                };
                Place(ref lines[i]);
                tr.Clear();
            }
        }

        void Update()
        {
            if (lines == null) return; // play modda kod yeniden derlenince dizi boşalır
            float dt = Time.deltaTime;
            for (int i = 0; i < lines.Length; i++)
            {
                ref Line l = ref lines[i];
                l.angle += angularSpeed * l.speedMul * dt;
                l.y += riseSpeed * l.speedMul * dt;
                bool wrapped = false;
                if (l.y > height * 0.5f) { l.y -= height; wrapped = true; }
                if (l.y < -height * 0.5f) { l.y += height; wrapped = true; }
                if (wrapped)
                {
                    l.radius = Random.Range(minRadius, maxRadius);
                    l.angle = Random.Range(0f, 360f);
                }
                Place(ref l);
                if (wrapped) l.trail.Clear();
            }
        }

        static void Place(ref Line l)
        {
            float a = l.angle * Mathf.Deg2Rad;
            l.t.localPosition = new Vector3(Mathf.Cos(a) * l.radius, l.y, Mathf.Sin(a) * l.radius);
        }
    }
}
