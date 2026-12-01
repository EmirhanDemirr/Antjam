using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Kuşun hızını belli eden kızıl rüzgâr çizgileri (çizgi roman hız çizgisi gibi):
    /// gövdenin ekrandaki üst/alt kenarından doğar, uçuş yönünün TERSİNE hızla geriye akıp
    /// kuyruğun epey gerisine uzanır, uçta küçük bir kıvrımla söner.
    /// Akış ekseni gövde (Bone_Spine) → gaga ucu (Bone_HeadTop2); kök dönüşü/poz ne olursa olsun doğru yöne akar.
    /// Saydam çizildiği için StylePostFX'in siyah-beyaz filtresinden geçmez: kırmızı kalır.
    /// </summary>
    public class SpeedStreaks : MonoBehaviour
    {
        public Transform target;
        [Tooltip("Aynı anda en fazla çizgi")]
        public int count = 9;
        [Range(0f, 1f)] public float intensity = 1f;
        public Color color = new Color(0.9f, 0.1f, 0.08f, 0.85f);
        [Tooltip("Gövde ekseninden uzaklık (m): gövdenin kenarı ≈ 0.33")]
        public Vector2 radius = new Vector2(0.3f, 0.6f);
        [Tooltip("Çizgilerin kuyruğun ne kadar gerisine uzandığı (m)")]
        public Vector2 travel = new Vector2(2.4f, 3.6f);
        [Tooltip("Geriye akış hızı (m/sn) — hız hissi")]
        public Vector2 speed = new Vector2(5.5f, 8f);
        [Tooltip("İz uzunluğu (sn)")]
        public float trailTime = 0.2f;
        public float width = 0.022f;
        [Tooltip("Uçtaki kıvrımın yarıçapı")]
        public float curl = 0.12f;
        [Tooltip("Çizgilerin ekranda gövdenin üst/alt kenarına toplanma açısı (derece). 90 = her yöne")]
        [Range(10f, 90f)] public float silhouetteSpread = 40f;
        public float size = 1f;
        [Tooltip("Kemik yoksa: gövde merkezinin kökten yüksekliği")]
        public float bodyCenterY = 0.03f;

        struct Streak
        {
            public Transform t; public TrailRenderer trail;
            public float dist, travel, speed, wait, ang, r, front, curlDir;
        }
        Streak[] streaks;
        Material mat;

        Transform beakTip, body;
        Vector3 frameOrigin; Quaternion frameRot = Quaternion.identity;

        public static SpeedStreaks Attach(Transform target, float size = 1f)
        {
            var go = new GameObject("[FX] SpeedStreaks");
            var s = go.AddComponent<SpeedStreaks>();
            s.target = target;
            s.size = size;
            return s;
        }

        static Transform Deep(Transform r, string n) { if (r.name == n) return r; foreach (Transform c in r) { var f = Deep(c, n); if (f != null) return f; } return null; }

        /// <summary>Çerçeve: z = uçuş yönü (gagaya), y = ekranın yukarısı (kameraya göre) → çizgiler gövdenin önünü kapatmaz.</summary>
        void UpdateFrame()
        {
            Vector3 axis;
            if (beakTip != null && body != null && (beakTip.position - body.position).sqrMagnitude > 1e-6f)
            {
                axis = (beakTip.position - body.position).normalized;
                frameOrigin = body.position;
            }
            else
            {
                axis = target.forward;
                frameOrigin = target.position + target.up * bodyCenterY * size;
            }
            var cam = Camera.main;
            Vector3 upRef = cam != null ? cam.transform.up : Vector3.up;
            Vector3 up = Vector3.ProjectOnPlane(upRef, axis);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.forward, axis);
            frameRot = Quaternion.LookRotation(axis, up);
        }

        Vector3 ToWorld(Vector3 p) => frameOrigin + frameRot * p;

        void Start()
        {
            if (target != null) { beakTip = Deep(target, "Bone_HeadTop2"); body = Deep(target, "Bone_Spine"); }
            mat = new Material(Shader.Find("Sprites/Default")) { name = "SpeedStreak" };
            streaks = new Streak[Mathf.Max(1, count)];
            for (int i = 0; i < streaks.Length; i++)
            {
                var go = new GameObject("Streak" + i);
                go.transform.SetParent(transform, false);
                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = mat;
                tr.minVertexDistance = 0.02f;
                tr.numCapVertices = 2;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.6f), new Keyframe(1f, 0f));
                tr.emitting = false;
                streaks[i] = new Streak { t = go.transform, trail = tr, wait = Random.Range(0f, 0.8f) };
            }
        }

        void Respawn(ref Streak s)
        {
            s.dist = 0f;
            s.travel = Random.Range(travel.x, travel.y) * size;
            s.speed = Random.Range(speed.x, speed.y) * size;
            // Ekranda gövdenin üst ya da alt kenarı (0 = üst, π = alt), biraz yanlara yayılmış
            float spread = silhouetteSpread * Mathf.Deg2Rad;
            s.ang = (Random.value < 0.6f ? 0f : Mathf.PI) + Random.Range(-spread, spread);
            s.r = Random.Range(radius.x, radius.y) * size;
            s.front = Random.Range(-0.05f, 0.25f) * size; // gövdenin önü/ortasından başlar
            s.curlDir = Random.value < 0.5f ? -1f : 1f;
            s.trail.Clear();
        }

        /// <summary>Çerçeve uzayında nokta: dist kadar geriye akmış, uçta kıvrılan yol.</summary>
        Vector3 PathPoint(in Streak s, float dist)
        {
            // radial: ang=0 → ekranın üstü (frame y), ang=π → altı
            Vector3 radial = new Vector3(Mathf.Sin(s.ang), Mathf.Cos(s.ang), 0f);
            float k = Mathf.Clamp01(dist / s.travel);
            float curlStart = 0.78f;
            // Gövdenin arkasında hafifçe içe toplanır (hava kuyruğun arkasında birleşir), sonra dışa açılır
            float r = s.r * (1f - 0.25f * Mathf.Sin(Mathf.Clamp01(k / curlStart) * Mathf.PI * 0.8f));
            Vector3 p = radial * r + Vector3.forward * (s.front - dist);
            if (k > curlStart)
            {
                float c = (k - curlStart) / (1f - curlStart);
                float th = c * Mathf.PI * 1.7f;
                float cr = curl * size * (1f - c * 0.4f);
                Vector3 endBase = radial * r + Vector3.forward * (s.front - s.travel * curlStart);
                Vector3 center = endBase + radial * cr * s.curlDir;
                Vector3 a = -radial * s.curlDir, b = -Vector3.forward;
                p = center + (a * Mathf.Cos(th) + b * Mathf.Sin(th)) * cr;
            }
            return p;
        }

        void LateUpdate()
        {
            if (streaks == null || target == null) return;
            UpdateFrame();
            float dt = Time.deltaTime;
            for (int i = 0; i < streaks.Length; i++)
            {
                ref var s = ref streaks[i];
                s.trail.time = trailTime;
                s.trail.widthMultiplier = width * size * intensity;
                var c0 = color; c0.a *= intensity;
                var c1 = c0; c1.a = 0f;
                s.trail.startColor = c0; s.trail.endColor = c1;

                if (s.wait > 0f)
                {
                    s.wait -= dt;
                    if (s.wait <= 0f && intensity > 0.01f)
                    {
                        Respawn(ref s);
                        s.t.position = ToWorld(PathPoint(s, 0f));
                        s.trail.Clear();
                        s.trail.emitting = true;
                    }
                    continue;
                }
                // Kıvrımda yavaşlar: hava girdabı gibi
                float k = s.dist / s.travel;
                s.dist += dt * s.speed * (k > 0.78f ? 0.45f : 1f);
                if (s.dist >= s.travel || intensity <= 0.01f)
                {
                    s.trail.emitting = false;
                    s.wait = Random.Range(0.05f, 0.45f) / Mathf.Max(0.3f, intensity);
                    continue;
                }
                s.t.position = ToWorld(PathPoint(s, s.dist));
            }
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }
    }
}
