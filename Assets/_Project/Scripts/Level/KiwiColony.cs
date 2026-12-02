using System;
using System.Collections.Generic;
using Antjam.Core;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Kiwi çukuru: başlangıçta tabana, göle ve çıkıntılara kiwiler yerleştirir,
    /// arada bir tepeden yeni kiwiler düşürür. Nüfus sınırını aşınca oyuncudan en uzaktakini kaldırır.
    /// </summary>
    public class KiwiColony : MonoBehaviour
    {
        public GameObject kiwiVisualPrefab;
        public PitGenerator pit;

        [Header("Nüfus")]
        public int initialCount = 28;
        [Tooltip("Bu sayıya ulaşınca yeni kiwi düşmez (kimse kaybolmaz)")]
        public int maxCount = 150;
        [Range(0f, 1f)] public float lakeShare = 0.15f;
        [Range(0f, 1f)] public float ledgeShare = 0.15f;
        public Vector2 sizeRange = new Vector2(0.8f, 1.15f);

        [Header("Tepeden düşenler")]
        [Tooltip("Her dakikanın başında bu kadar yeni kiwi düşer")]
        public int perMinute = 1;
        public float spawnAboveRim = 15f;
        [Tooltip("Başlangıçta havada olanlar (sahne açılınca hemen kiwi yağmuru görünsün)")]
        public int initialFalling = 3;
        [Tooltip("(Emir) Düşenlerin göle iniş noktası: göl yarıçapının bu aralığında rastgele. 0-0 = hepsi tam ortaya (eski davranış)")]
        public Vector2 fallSpread = new Vector2(0.15f, 0.8f);

        [Header("Uçan kiwiler")]
        [Tooltip("Aynı anda girdapta uçmaya çalışan kiwi sayısı")]
        public int flyerCount = 6;   // aynı anda havada olmaya çalışan kiwi sayısı
        public Material wingMaterial;

        [Header("Optimizasyon")]
        [Tooltip("Bu sayıyı aşınca ekranda görünmeyen ve uzaktaki kiwiler kaldırılır")]
        public int softCap = 70;
        public float cullMinDistance = 30f;

        public Transform Player { get; private set; }
        public Vector3 Center => pit != null ? pit.transform.position : Vector3.zero;
        public float LakeRadius => pit != null ? pit.lakeRadius : 20f;
        public int Count => npcs.Count;

        /// <summary>Oyuncu ilk kez bir kiwinin yanına geldiğinde (hikâye altyazısı için)</summary>
        public event Action FirstMeet;
        /// <summary>Bir kiwi indi: konum, suya mı, çukurdaki kiwi sayısı (oyuncu dahil), oyuncu mu</summary>
        public event Action<Vector3, bool, int, bool> Landed;
        /// <summary>İki kiwi havada çarpıştı</summary>
        public event Action<Vector3> AirBonk;
        /// <summary>Dakika başı yeni kiwi(ler) bırakıldı</summary>
        public event Action<int> MinuteArrival;

        /// <summary>Şu ana kadar çukura düşen kiwi sayısı (başlangıç nüfusu dahil)</summary>
        public int TotalArrived { get; private set; }

        readonly List<KiwiNPC> npcs = new List<KiwiNPC>();
        readonly List<KiwiNPC> airborne = new List<KiwiNPC>();
        float nextSpawn, nextFlyerCheck, nextCull;
        bool met;
        Material ringMat, waterDropMat, dustMat;

        public static KiwiColony Create(GameObject kiwiVisualPrefab, PitGenerator pit)
        {
            var existing = FindAnyObjectByType<KiwiColony>();
            if (existing != null) return existing;
            var c = new GameObject("KiwiColony").AddComponent<KiwiColony>();
            c.kiwiVisualPrefab = kiwiVisualPrefab;
            c.pit = pit;
            return c;
        }

        void Start()
        {
            var pc = FindAnyObjectByType<Flight.KiwiController>();
            if (pc != null) Player = pc.transform;
            if (kiwiVisualPrefab == null || pit == null) { enabled = false; return; }

            ringMat = new Material(Shader.Find("Sprites/Default")) { name = "RippleRing", color = Color.white };
            waterDropMat = new Material(Shader.Find("Sprites/Default")) { name = "WaterDrop", color = new Color(0.92f, 0.92f, 0.92f, 0.85f) };
            dustMat = new Material(Shader.Find("Sprites/Default")) { name = "Dust", color = new Color(0.55f, 0.55f, 0.55f, 0.7f) };

            var ledges = new List<Transform>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name.StartsWith("Ledge_")) ledges.Add(t);

            for (int i = 0; i < initialCount; i++)
            {
                float roll = UnityEngine.Random.value;
                if (roll < lakeShare) SpawnSwimming();
                else if (roll < lakeShare + ledgeShare && ledges.Count > 0) SpawnOnLedge(ledges[UnityEngine.Random.Range(0, ledges.Count)]);
                else SpawnOnFloor();
            }
            for (int i = 0; i < initialFalling; i++) SpawnFalling(UnityEngine.Random.Range(40f, pit.height));
            nextSpawn = (Mathf.Floor(Time.timeSinceLevelLoad / 60f) + 1f) * 60f;
            nextFlyerCheck = Time.time + 4f;
        }

        void Update()
        {
            // Her dakikanın başında yeni kiwi(ler)
            if (Time.timeSinceLevelLoad >= nextSpawn)
            {
                nextSpawn += 60f;
                int n = 0;
                for (int i = 0; i < perMinute && npcs.Count < maxCount; i++) { SpawnFalling(pit.height + spawnAboveRim); n++; }
                if (n > 0) MinuteArrival?.Invoke(n);
            }

            // Uçmaya çalışan kiwiler: eksilince yerdeki biri kanat takıp havalanır
            if (Time.time >= nextFlyerCheck)
            {
                int flying = 0;
                foreach (var k in npcs) if (k.CurrentState == KiwiNPC.State.Flying) flying++;
                if (flying < flyerCount) TakeOffSomeone();
                // eksik varsa çabuk tamamla, gökyüzü doluysa seyrek bak
                nextFlyerCheck = Time.time + (flying + 1 < flyerCount ? UnityEngine.Random.Range(2.5f, 4.5f) : UnityEngine.Random.Range(8f, 16f));
            }

            AirCollisions();
            if (Time.time >= nextCull) { nextCull = Time.time + 1f; CullInvisible(); }

            if (!met && Player != null)
            {
                foreach (var n in npcs)
                {
                    if (n.CurrentState == KiwiNPC.State.Falling) continue;
                    if ((n.transform.position - Player.position).sqrMagnitude < 9f) { met = true; FirstMeet?.Invoke(); break; }
                }
            }
        }

        // ---------------------------------------------------------------- Uçanlar ve çarpışma
        void TakeOffSomeone()
        {
            if (wingMaterial == null) return;
            for (int tries = 0; tries < 6; tries++)
            {
                var k = npcs[UnityEngine.Random.Range(0, npcs.Count)];
                if (!k.IsOnGround) continue;
                if (Player != null && (k.Position - Player.position).sqrMagnitude < 36f) continue; // gözümüzün önünde olmasın
                k.StartFlying(wingMaterial);
                return;
            }
        }

        /// <summary>Havadaki kiwiler birbirine çarparsa sekerler (uçan varsa kanadı kırılır).</summary>
        void AirCollisions()
        {
            airborne.Clear();
            foreach (var k in npcs) if (k.IsAirborne) airborne.Add(k);
            for (int i = 0; i < airborne.Count; i++)
            {
                var a = airborne[i];
                for (int j = i + 1; j < airborne.Count; j++)
                {
                    var b = airborne[j];
                    Vector3 d = a.Position - b.Position;
                    float dist = d.magnitude;
                    if (dist > 0.75f || dist < 0.0001f) continue;
                    Vector3 n = d / dist;
                    float closing = Vector3.Dot(b.Velocity - a.Velocity, n);
                    if (closing <= 0f) continue; // zaten ayrılıyorlar
                    // Eşit kütle, esnek çarpışma: normal bileşenleri değiş + biraz yukarı fırlat
                    Vector3 va = a.Velocity + n * closing + Vector3.up * 2.5f;
                    Vector3 vb = b.Velocity - n * closing + Vector3.up * 2.5f;
                    a.Bonk(va);
                    b.Bonk(vb);
                    AirBonk?.Invoke((a.Position + b.Position) * 0.5f);
                }
            }
        }

        /// <summary>Kalabalıkta, ekranda görünmeyen ve uzaktaki kiwileri kaldır (en eski önce).</summary>
        void CullInvisible()
        {
            if (npcs.Count <= softCap) return;
            KiwiNPC victim = null;
            float oldest = float.MaxValue;
            Vector3 pp = Player != null ? Player.position : Center;
            foreach (var k in npcs)
            {
                if (!k.IsOnGround && k.CurrentState != KiwiNPC.State.Swimming) continue;
                if ((k.Position - pp).sqrMagnitude < cullMinDistance * cullMinDistance) continue;
                if (k.IsVisible) continue;
                if (k.SpawnTime < oldest) { oldest = k.SpawnTime; victim = k; }
            }
            if (victim == null) return;
            npcs.Remove(victim);
            Destroy(victim.gameObject);
        }

        // ---------------------------------------------------------------- Rastgele olay kancaları
        /// <summary>Kiwi yağmuru: kısa aralıklarla birden çok kiwi düşer.</summary>
        public void Burst(int count, float interval) => StartCoroutine(BurstRoutine(count, interval));

        System.Collections.IEnumerator BurstRoutine(int count, float interval)
        {
            for (int i = 0; i < count && npcs.Count < maxCount; i++)
            {
                SpawnFalling(pit.height + spawnAboveRim + UnityEngine.Random.Range(0f, 20f));
                yield return new WaitForSeconds(interval);
            }
        }

        /// <summary>Yerdeki bütün kiwiler dans eder.</summary>
        public void DanceParty(float seconds)
        {
            foreach (var k in npcs) k.StartDance(seconds);
        }

        // ---------------------------------------------------------------- Yerleştirme
        void SpawnOnFloor()
        {
            for (int tries = 0; tries < 6; tries++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float r = UnityEngine.Random.Range(LakeRadius + 3f, pit.bottomRadius - 6f);
                Vector3 p = Center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (!Ground(p + Vector3.up * 8f, out Vector3 g)) continue;
                Make(KiwiNPC.State.Idle, g, 10f);
                return;
            }
        }

        void SpawnSwimming()
        {
            Vector2 c = UnityEngine.Random.insideUnitCircle * (LakeRadius - 3f);
            Make(KiwiNPC.State.Swimming, Center + new Vector3(c.x, Lake.SurfaceY - 0.08f, c.y), 10f);
        }

        void SpawnOnLedge(Transform ledge)
        {
            Vector2 c = UnityEngine.Random.insideUnitCircle * 2.5f;
            Vector3 p = ledge.position + new Vector3(c.x, 3f, c.y);
            if (Ground(p, out Vector3 g)) Make(KiwiNPC.State.Idle, g, 1.5f);
        }

        /// <summary>Girdabın gözünden düşerler ama her biri gölün farklı bir yerine iner (Emir: hepsi tam ortaya yığılıyordu).</summary>
        void SpawnFalling(float height)
        {
            Vector3 target = RandomLakeLanding();
            Vector2 c = UnityEngine.Random.insideUnitCircle * 3f;
            Make(KiwiNPC.State.Falling, target + new Vector3(c.x, height, c.y), 10f).SetFallTarget(target);
        }

        /// <summary>Göl yüzeyinde rastgele bir iniş noktası (fallSpread aralığında, merkezden uzaklık göl yarıçapına oranla).</summary>
        public Vector3 RandomLakeLanding()
        {
            float lakeR = Lake.Instance != null ? Lake.Instance.radius : LakeRadius;
            float lo = Mathf.Clamp01(Mathf.Min(fallSpread.x, fallSpread.y)), hi = Mathf.Clamp01(Mathf.Max(fallSpread.x, fallSpread.y));
            // Alan eşit dağılsın diye karekök: kenara yakın halkalar da yeterince dolsun
            float r = lakeR * Mathf.Sqrt(UnityEngine.Random.Range(lo * lo, hi * hi));
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            return LakeCenter + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        /// <summary>Düşen kiwilerin hedefi: gölün tam ortası (su yüzeyinde)</summary>
        public Vector3 LakeCenter => new Vector3(Center.x, Lake.Instance != null ? Lake.SurfaceY : Center.y, Center.z);

        KiwiNPC Make(KiwiNPC.State state, Vector3 pos, float wanderRadius)
        {
            var go = Instantiate(kiwiVisualPrefab, pos, Quaternion.identity, transform);
            go.name = "Kiwi_" + npcs.Count;
            go.transform.localScale *= UnityEngine.Random.Range(sizeRange.x, sizeRange.y);

            // Mekanik koşum takımı sadece bizim kiwimizde: oyuncu kendini ayırt edebilsin
            var harness = go.transform.Find("Harness");
            if (harness != null) harness.gameObject.SetActive(false);
            KiwiLook.Apply(go.transform);

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.36f;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            SetLayer(go.transform, 2);

            var npc = go.AddComponent<KiwiNPC>();
            npc.Init(this, state, pos, wanderRadius);
            go.AddComponent<Survival.KiwiTrader>();
            npcs.Add(npc);
            if (state != KiwiNPC.State.Falling) TotalArrived++;
            return npc;
        }

        // ---------------------------------------------------------------- Yardımcılar
        public bool IsWalkable(Vector3 p)
        {
            Vector3 flat = new Vector3(p.x - Center.x, 0, p.z - Center.z);
            float r = flat.magnitude;
            // Göl kenarına girmesin; tabandaysa duvara dayanmasın
            if (p.y < 4f) return r > LakeRadius + 1.5f && r < pit.bottomRadius - 3f;
            return true;
        }

        /// <summary>Düşen kiwi indi: dalga efekti + tüm kiwilere haber (dalga onlara ulaşınca tepki verirler).
        /// who == null → oyuncunun kendisi düştü.</summary>
        public void OnLanded(KiwiNPC who, Vector3 at, bool water)
        {
            if (ringMat == null) return; // koloni henüz başlamadı
            RippleEffect.Spawn(at, water, pit, ringMat, water ? waterDropMat : dustMat);
            foreach (var n in npcs)
            {
                if (n == who) continue;
                float dist = Vector3.Distance(n.transform.position, at);
                n.Alert(at, dist / RippleEffect.WaveSpeed);
            }
            if (who != null) TotalArrived++;
            Landed?.Invoke(at, water, npcs.Count + 1, who == null);
        }

        static bool Ground(Vector3 from, out Vector3 point)
        {
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 20f, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f)
            {
                point = hit.point + Vector3.up * 0.36f;
                return true;
            }
            point = from;
            return false;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }
    }
}
