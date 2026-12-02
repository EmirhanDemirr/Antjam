using System.Collections.Generic;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Yeni bir hub'a (tezgâh platformu) uçarak gelince kiwi kendiliğinden, yumuşakça tezgâhın önüne konar (Emir).
    /// Sorun: platformun çevresindeki rüzgâr kiwiyi taşımaya devam ediyor, konmak zorlaşıyordu.
    /// - Kiwi kanatlıyken, daha önce konmadığı bir hub'ın checkpoint alanına platform hizasında ya da biraz üstünde girerse
    ///   kontrol kısa bir süre alınır: o anki hızından başlayan pürüzsüz bir eğriyle tezgâhın önündeki zemine süzülür.
    /// - Rüzgâr bu sırada etkilemez (Scripted mod). Konunca normal yer moduna geçer; Space ile tekrar havalanılır.
    /// - Bir kez konulan (ya da üstünde yürünen) hub bir daha tetiklemez; kalkışta geri çekmez.
    /// </summary>
    [DefaultExecutionOrder(20)] // KiwiController'dan sonra: hızı son biz yazalım
    public class HubAutoLand : MonoBehaviour
    {
        [Tooltip("Platform tabanının en fazla bu kadar altındayken de tetiklenir (m)")]
        public float triggerBelow = 1f;
        [Tooltip("Konuşun en kısa / en uzun süresi (sn)")]
        public float minDuration = 0.7f, maxDuration = 1.8f;
        [Tooltip("Platform kenarına takılmamak için gerekirse yapılan yay (m)")]
        public float clearance = 1.5f;

        public bool Landing { get; private set; }

        KiwiController kiwi;
        Rigidbody rb;
        GameManager game;
        readonly HashSet<Workbench> visited = new HashSet<Workbench>();

        Workbench bench;
        Vector3 p0, m0, p1, m1;
        float duration, t, arc, startYaw, endYaw;
        bool flared;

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
            if (k != null && k.GetComponent<HubAutoLand>() == null) k.gameObject.AddComponent<HubAutoLand>();
        }

        void Start()
        {
            kiwi = GetComponent<KiwiController>();
            rb = GetComponent<Rigidbody>();
            game = FindAnyObjectByType<GameManager>();
        }

        void FixedUpdate()
        {
            if (kiwi == null || rb == null) return;
            if (Landing) { Step(Time.fixedDeltaTime); return; }

            Vector3 pos = rb.position;
            var mode = kiwi.CurrentMode;

            // Yerde/üstünde yürünen hub "ziyaret edildi": oradan kalkarken geri çekmesin
            if (mode == KiwiController.Mode.Ground)
            {
                var here = Workbench.CheckpointAt(pos);
                if (here != null) visited.Add(here);
                return;
            }

            if (mode != KiwiController.Mode.Air || !kiwi.HasWings) return;
            if (game != null && game.CurrentState != GameManager.State.Play) return;

            foreach (var w in Workbench.All)
            {
                if (visited.Contains(w)) continue;
                float dy = pos.y - w.transform.position.y;
                if (dy < -triggerBelow || dy > w.checkpointAbove) continue;
                Vector3 off = pos - w.transform.position; off.y = 0f;
                if (off.sqrMagnitude > w.checkpointRadius * w.checkpointRadius) continue;
                Begin(w);
                return;
            }
        }

        void Begin(Workbench w)
        {
            bench = w;
            visited.Add(w);

            // Hedef: tezgâhın önündeki gerçek zemin
            Vector3 spawn = w.SpawnPosition;
            p1 = spawn;
            if (Physics.Raycast(spawn + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                p1 = hit.point + Vector3.up * 0.05f;

            p0 = rb.position;
            Vector3 v0 = rb.linearVelocity;
            float dist = Vector3.Distance(p0, p1);
            float speed = Mathf.Max(6f, v0.magnitude * 0.8f);
            duration = Mathf.Clamp(dist / speed, minDuration, maxDuration);

            // Hermite teğetleri: başta mevcut hız (sarsıntısız geçiş), sonda yavaş, hafif ileri-aşağı süzülüş
            // (hızlı gelişte eğri hedefin çok ötesine savrulmasın diye sınırlı)
            m0 = Vector3.ClampMagnitude(v0 * duration, Mathf.Max(3f, dist * 1.2f));
            Vector3 flat = p1 - p0; flat.y = 0f;
            Vector3 dir = flat.sqrMagnitude > 0.01f ? flat.normalized : kiwi.transform.forward;
            m1 = (dir * 1.5f + Vector3.down * 1f) * duration;
            // Platformun altından/hizasından geliyorsa kenara takılmasın diye yukarı yay
            arc = Mathf.Max(0f, p1.y + clearance - p0.y);

            startYaw = kiwi.transform.eulerAngles.y;
            endYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            t = 0f;
            flared = false;

            kiwi.SetScripted(true);
            rb.useGravity = false;
            Landing = true;
        }

        void Step(float dt)
        {
            // Başka bir sistem kontrolü aldıysa (tasarım ekranı, ışınlanma, final) bırak
            if (kiwi.CurrentMode != KiwiController.Mode.Scripted) { Landing = false; rb.useGravity = true; return; }

            t += dt;
            float s = Mathf.Clamp01(t / duration);
            Vector3 target = Hermite(s) + Vector3.up * (arc * 4f * s * (1f - s));
            rb.linearVelocity = (target - rb.position) / dt;

            // Duruş: yöne dön, sona doğru burnu kaldırıp kanatla fren yap
            Vector3 vel = (Hermite(Mathf.Min(1f, s + 0.02f)) - Hermite(s));
            float yawNow = Mathf.LerpAngle(startYaw, endYaw, Mathf.SmoothStep(0f, 1f, s));
            float pitch = Mathf.Lerp(-10f, 25f, Mathf.SmoothStep(0.5f, 1f, s));
            if (vel.sqrMagnitude < 1e-6f) pitch = 0f;
            float roll = Mathf.Sin(s * Mathf.PI) * 8f;
            kiwi.SetScriptedRotation(Quaternion.Euler(-pitch, yawNow, -roll));

            if (!flared && s > 0.72f)
            {
                flared = true;
                if (kiwi.wingRig != null) kiwi.wingRig.TriggerFlap();
            }

            if (s >= 1f) Finish();
        }

        void Finish()
        {
            Landing = false;
            rb.linearVelocity = Vector3.zero;
            // Teleport yer moduna alır ve hızı sıfırlar; konum eğrinin sonuyla aynı olduğundan sıçrama olmaz
            kiwi.Teleport(p1, endYaw);
        }

        Vector3 Hermite(float s)
        {
            float s2 = s * s, s3 = s2 * s;
            return (2f * s3 - 3f * s2 + 1f) * p0 + (s3 - 2f * s2 + s) * m0
                 + (-2f * s3 + 3f * s2) * p1 + (s3 - s2) * m1;
        }
    }
}
