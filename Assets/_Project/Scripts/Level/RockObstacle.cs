using Antjam.Core;
using Antjam.Flight;
using Antjam.Moves;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Süzülen kayanın çarpma tepkisi (FloatingRocks ekler).
    /// Yavaş çarpma: kiwi kayadan geri itilir ve 1 sn sersemler, sonra oyuncu toparlar.
    /// Hızlı çarpma: sersemleme yok; kiwi kayanın yüzeyinden seker ama hızının bir kısmını kaybeder.
    /// </summary>
    public class RockObstacle : MonoBehaviour
    {
        [Tooltip("Bu hız ve üstü 'hızlı' çarpma sayılır (kayaya göre bağıl hız, m/s)")]
        public float fastSpeed = 20f;
        [Tooltip("Yavaş çarpmada sersemleme süresi (sn)")]
        public float stunSeconds = 1f;
        [Tooltip("Yavaş çarpmada kayadan geri itilme hızı (m/s)")]
        public float knockback = 5f;
        [Tooltip("Hızlı çarpmada korunan hız oranı (yüzey boyunca)")]
        [Range(0f, 1f)] public float fastKeep = 0.55f;

        [Header("Kırılma")]
        [Tooltip("Bu hız ve üstünde kaya parçalanır, kiwi içinden geçer (m/s)")]
        public float breakSpeed = 32f;
        [Tooltip("Kırarken korunan hız oranı")]
        [Range(0f, 1f)] public float breakKeep = 0.8f;
        [Tooltip("Kırılan kayanın yeniden belirmesi (sn)")]
        public float respawnDelay = 14f;
        public int chunkCount = 7;

        bool broken;
        float brokenTimer, growT = 1f;
        Vector3 baseScale;
        MeshRenderer rend;

        static float lastHitTime = -10f; // aynı çarpışma birden çok collider'dan gelmesin
        const float HitCooldown = 0.6f;

        Vector3 lastPos, velocity;
        SphereCollider col;
        static CameraRig rig;

        void Awake()
        {
            col = GetComponent<SphereCollider>();
            rend = GetComponent<MeshRenderer>();
            lastPos = transform.position;
        }

        void Start() => baseScale = transform.localScale;

        void Update()
        {
            if (broken)
            {
                brokenTimer -= Time.deltaTime;
                if (brokenTimer <= 0f)
                {
                    // Yeniden belir: hortum yeni bir kaya kaldırmış gibi küçükten büyüsün
                    broken = false;
                    growT = 0f;
                    if (rend != null) rend.enabled = true;
                    if (col != null) col.enabled = true;
                }
            }
            else if (growT < 1f)
            {
                growT = Mathf.Min(1f, growT + Time.deltaTime / 1.2f);
                transform.localScale = baseScale * Mathf.SmoothStep(0.05f, 1f, growT);
            }
        }

        void FixedUpdate()
        {
            // Kayanın kendi hızı (bağıl çarpma hızı için)
            velocity = (transform.position - lastPos) / Mathf.Max(0.0001f, Time.fixedDeltaTime);
            lastPos = transform.position;
        }

        void OnTriggerEnter(Collider other)
        {
            var body = other.attachedRigidbody;
            if (body == null) return;
            var kiwi = body.GetComponent<KiwiController>();
            if (kiwi == null || kiwi.CurrentMode != KiwiController.Mode.Air || broken) return;
            if (Time.time - lastHitTime < HitCooldown) return;
            lastHitTime = Time.time;

            Vector3 c = transform.position;
            float radius = (col != null ? col.radius : 0.5f) * MaxScale(transform.lossyScale);
            Vector3 n = body.position - c;
            if (n.sqrMagnitude < 0.0001f) n = Vector3.up;
            n.Normalize();

            Vector3 relV = body.linearVelocity - velocity;
            float speed = relV.magnitude;
            Vector3 contact = c + n * radius;

            // Malzeme: metal kanat kayayı daha düşük hızda kırar ve daha az sersemler, kumaş tersi (Emir)
            float breakAt = breakSpeed * (kiwi.HasWings ? Antjam.Wings.WingStats.M(kiwi.Stats.breakMul) : 1f);
            float stunFor = stunSeconds * (kiwi.HasWings ? Antjam.Wings.WingStats.M(kiwi.Stats.stunMul) : 1f);

            if (speed >= breakAt)
            {
                // Çok hızlı: kaya parçalanır, kiwi içinden geçer, hızının küçük bir kısmını kaybeder
                body.linearVelocity = velocity + relV * breakKeep;
                Break(contact, relV / Mathf.Max(0.01f, speed), radius);
                return;
            }

            // Kiwiyi kayanın dışına çıkar
            body.position = c + n * (radius + 0.6f);

            if (speed >= fastSpeed)
            {
                // Hızlı: yüzeyden sek, kayaya doğru olan hız silinir, kalan hızın bir kısmı kaybolur
                Vector3 slide = Vector3.ProjectOnPlane(relV, n) * fastKeep;
                body.linearVelocity = velocity + slide + n * 3f;
                MovesFx.Impact(contact, n, Mathf.InverseLerp(fastSpeed, fastSpeed * 2f, speed) * 0.5f + 0.35f, Rig(), true);
            }
            else
            {
                // Yavaş: geri itil, sersemle
                body.linearVelocity = velocity + n * knockback + Vector3.down * 1.5f;
                kiwi.Stun(stunFor);
                MovesFx.Impact(contact, n, 0.25f, Rig(), false);
            }
        }

        void Break(Vector3 contact, Vector3 dir, float radius)
        {
            broken = true;
            brokenTimer = respawnDelay;
            if (rend != null) rend.enabled = false;
            if (col != null) col.enabled = false;

            Vector3 c = transform.position;
            MovesFx.Impact(contact, -dir, 0.85f, Rig(), true);
            MovesFx.Fragments(c, dir, new Color(0.55f, 0.55f, 0.55f), radius * 2f);

            // Kayanın kendi şeklinden gerçek parçalar: kiwinin gidiş yönüne savrulur, döner, küçülerek kaybolur
            var mf = GetComponent<MeshFilter>();
            if (mf == null || rend == null) return;

            // (Emirhan) Kiwinin geçtiği çizgiden ikiye kesilir: düzlem uçuş yönünü içerir, yarılar iki yana ayrılır, anlık beyaz yanar
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.right);
            side = Quaternion.AngleAxis(Random.Range(-35f, 35f), dir) * side.normalized;
            bool sliced = MeshSlicer.Slice(mf, rend.sharedMaterial, c, side, velocity, dir * 6f, 4f + radius);
            int chunks = sliced ? Mathf.Max(2, chunkCount / 3) : chunkCount; // ikiye bölününce birkaç küçük kırıntı yeter
            for (int i = 0; i < chunks; i++)
            {
                var go = new GameObject("RockChunk");
                go.transform.position = c + Random.insideUnitSphere * radius * 0.6f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = baseScale * Random.Range(0.18f, 0.34f);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = rend.sharedMaterial;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.5f;
                Vector3 outward = (go.transform.position - c).normalized;
                rb.linearVelocity = velocity + dir * Random.Range(6f, 14f) + outward * Random.Range(4f, 10f);
                rb.angularVelocity = Random.insideUnitSphere * 10f;
                go.AddComponent<RockChunk>();
            }
        }

        static float MaxScale(Vector3 s) => Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));

        static CameraRig Rig()
        {
            if (rig == null) rig = FindAnyObjectByType<CameraRig>();
            return rig;
        }
    }
}
