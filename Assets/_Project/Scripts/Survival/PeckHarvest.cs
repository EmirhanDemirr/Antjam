using System.Collections.Generic;
using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using Antjam.Moves;
using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Survival
{
    /// <summary>
    /// (Emir) Yerde ya da suda sol tık: kiwi gagasını vurur. Yakındaki kaynağa her vuruş biraz ilerleme ekler; yeterince vurunca
    /// o kaynağın malzemesi envantere girer (ağaç → odun, hurda → metal, saz → kumaş). E ile toplama da aynen çalışır.
    /// Görsel olarak sadece "Visual" kökünü öne eğer: kiwi modeli değişse de çalışır.
    /// </summary>
    public class PeckHarvest : MonoBehaviour
    {
        [Tooltip("İki gaga arası en kısa süre (sn)")]
        public float cooldown = 0.32f;
        [Tooltip("Bir gaga hareketinin süresi (sn) ve vuruş anı (0..1)")]
        public float peckDuration = 0.3f, hitMoment = 0.42f;
        [Tooltip("Öne eğilme açısı (derece) ve öne uzanma (m)")]
        public float bowAngle = 38f, lunge = 0.08f;
        [Tooltip("Kaynağın etkileşim yarıçapına eklenen erişim (m)")]
        public float extraReach = 0.6f;
        [Header("Kaç gagada toplanır")]
        public int treePecks = 4, reedPecks = 2, scrapPecks = 2;
        [Tooltip("Bu kadar süre vurulmayan kaynağın ilerlemesi sıfırlanır (sn)")]
        public float progressTimeout = 6f;

        KiwiController kiwi;
        GameManager game;
        Transform visual;
        Vector3 visualPos;
        Quaternion visualRot;
        float peckT = -1f, nextPeck;
        bool hitDone;
        Harvestable target;

        readonly Dictionary<Harvestable, float> progress = new Dictionary<Harvestable, float>();
        readonly Dictionary<Harvestable, float> lastHit = new Dictionary<Harvestable, float>();
        Harvestable shaking; float shakeT;
        Harvestable shown; float shownUntil;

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
            if (k != null && k.GetComponent<PeckHarvest>() == null) k.gameObject.AddComponent<PeckHarvest>();
        }

        void Start()
        {
            kiwi = GetComponent<KiwiController>();
            game = FindAnyObjectByType<GameManager>();
            visual = transform.Find("Visual");
            if (visual != null) { visualPos = visual.localPosition; visualRot = visual.localRotation; }
        }

        void Update()
        {
            if (kiwi == null) return;
            // Suda da gagalanır: sazlar göl kıyısında, toplama ipucu suda da görünüyor
            bool surface = kiwi.CurrentMode == KiwiController.Mode.Ground || kiwi.CurrentMode == KiwiController.Mode.Water;
            bool canPeck = surface && kiwi.InputEnabled
                           && (game == null || game.CurrentState == GameManager.State.Play)
                           && Cursor.lockState == CursorLockMode.Locked;

            if (canPeck && peckT < 0f && Time.time >= nextPeck && Input.GetMouseButtonDown(0)) StartPeck();

            if (peckT >= 0f) TickPeck();
            TickShake();
        }

        void LateUpdate()
        {
            // HUD'daki tutma halkası gaga ilerlemesini de göstersin (GameManager her kare sıfırlar, biz sonra yazarız)
            if (game != null && game.hud != null && shown != null && Time.time < shownUntil && progress.TryGetValue(shown, out float p))
                game.hud.HoldProgress = Mathf.Max(game.hud.HoldProgress, p);
        }

        void StartPeck()
        {
            peckT = 0f;
            hitDone = false;
            nextPeck = Time.time + cooldown;
            target = FindTarget();
            if (target != null)
            {
                // Kaynağa dön
                Vector3 to = target.Point - transform.position;
                if (to.sqrMagnitude > 0.01f) kiwi.SetYaw(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            }
        }

        void TickPeck()
        {
            peckT += Time.deltaTime / Mathf.Max(0.05f, peckDuration);
            float k = Mathf.Clamp01(peckT);
            // Hızlı iniş, vuruşta kısa duraksama, yumuşak kalkış
            float bow = k < hitMoment ? Mathf.SmoothStep(0f, 1f, k / hitMoment)
                                      : 1f - Mathf.SmoothStep(0f, 1f, (k - hitMoment) / (1f - hitMoment));
            if (visual != null)
            {
                visual.localRotation = visualRot * Quaternion.Euler(bowAngle * bow, 0f, 0f);
                visual.localPosition = visualPos + Vector3.forward * (lunge * bow);
            }

            if (!hitDone && k >= hitMoment) { hitDone = true; Hit(); }

            if (peckT >= 1f)
            {
                peckT = -1f;
                if (visual != null) { visual.localRotation = visualRot; visual.localPosition = visualPos; }
            }
        }

        Harvestable FindTarget()
        {
            Harvestable best = null;
            float bestD = float.MaxValue;
            Vector3 pos = transform.position;
            foreach (var it in Interactable.All)
            {
                if (!(it is Harvestable h) || !h.Available) continue;
                float reach = h.radius + extraReach;
                float d = (h.Point - pos).sqrMagnitude;
                if (d < reach * reach && d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        void Hit()
        {
            Vector3 beak = transform.position + transform.forward * 0.45f + Vector3.up * 0.2f;
            if (target == null || !target.Available || (target.Point - transform.position).magnitude > target.radius + extraReach + 0.5f)
            {
                // Boşa gagaladı: küçük toz
                MovesFx.PeckBits(beak, Vector3.up * 0.5f - transform.forward, new Color(0.75f, 0.75f, 0.75f, 0.8f), true);
                return;
            }

            int need = target.pickup ? scrapPecks : target.kind == Harvestable.Kind.Tree ? treePecks : target.kind == Harvestable.Kind.Reed ? reedPecks : scrapPecks;
            if (lastHit.TryGetValue(target, out float lt) && Time.time - lt > progressTimeout) progress.Remove(target);
            progress.TryGetValue(target, out float p);
            p = Mathf.Min(1f, p + 1f / Mathf.Max(1, need));
            progress[target] = p;
            lastHit[target] = Time.time;
            shown = target; shownUntil = Time.time + 1.2f;

            Color c = MaterialColor(target.ResourceType);
            Vector3 contact = Vector3.Lerp(beak, target.Point + Vector3.up * 0.4f, 0.5f);
            MovesFx.PeckBits(contact, -transform.forward + Vector3.up * 0.6f, c);
            PlaySound(target.ResourceType, contact);
            if (game != null && game.cameraRig != null) game.cameraRig.Shake(0.03f);

            if (p >= 1f)
            {
                progress.Remove(target);
                lastHit.Remove(target);
                if (shaking == target) shaking = null;
                if (game != null) target.Interact(game); // malzeme envantere, kaynak devrilir/kaybolur
                return;
            }
            shaking = target; shakeT = 0.22f;
        }

        void TickShake()
        {
            if (shaking == null) return;
            shakeT -= Time.deltaTime;
            if (shakeT > 0f && shaking.Available) shaking.OnHold(Mathf.Clamp01(shakeT / 0.22f) * 0.8f);
            else { if (shaking.Available) shaking.OnHold(0f); shaking = null; }
        }

        static Color MaterialColor(Resource r)
        {
            Color c = r == Resource.Wood ? WingMaterials.Wood : r == Resource.Metal ? WingMaterials.Metal : WingMaterials.Fabric;
            c.a = 0.95f;
            return c;
        }

        static void PlaySound(Resource r, Vector3 at)
        {
            string id = r == Resource.Wood ? Sfx.PickupWood : r == Resource.Metal ? Sfx.PickupMetal : Sfx.PickupFabric;
            if (FlightAudio.Has(id)) FlightAudio.Play(id, at, 0.55f);
            else FlightAudio.Land(0.2f); // kayıt yoksa kısa tık sesi
        }

        void OnDisable()
        {
            if (visual != null) { visual.localRotation = visualRot; visual.localPosition = visualPos; }
        }
    }
}
