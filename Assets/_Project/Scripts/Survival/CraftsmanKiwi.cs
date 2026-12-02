using Antjam.Core;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// Tezgâhın yanındaki Usta Kiwi: çekiçle çalışır, oyuncu gelince döner; tasarım ekranında laf atar.
    /// </summary>
    public class CraftsmanKiwi : MonoBehaviour
    {
        public static CraftsmanKiwi Current { get; private set; }

        // (Emir) Kısa, hafif mağara adamı ama tatlı; her sözün üstünde emojileri
        static readonly (string text, string[] emo)[] Greetings =
        {
            ("Malzeme getir. Usta kanat yapar.", new[] { "wing", "sparkle" }),
            ("Kumaş hafif. Metal güçlü. Sen seç.", new[] { "fabric", "metal" }),
            ("Uzun kanat iyi süzülür, evlat.", new[] { "wing", "wind" }),
            ("Odun iyi. Çok odun daha iyi.", new[] { "wood", "laugh" }),
            ("Biri hep metal yaptı. Göle düştü. Plop.", new[] { "metal", "drop" }),
        };
        static readonly (string text, string[] emo)[] NotEnough =
        {
            ("Malzeme az. Git topla!", new[] { "sad" }),
            ("Odun yok, kanat yok.", new[] { "wood", "sad" }),
            ("Kiwilerle takas et. Onlarda çok var.", new[] { "smile", "heart" }),
        };
        static readonly (string text, string[] emo)[] Built =
        {
            ("Kanat hazır! Koş, uç!", new[] { "party" }),
            ("Kırarsan getir. Usta onarır.", new[] { "wing", "heart" }),
            ("Beyaz rüzgâr bul. Yukarı uç!", new[] { "wind", "sparkle" }),
        };
        public string Line { get; private set; }
        /// <summary>(Emir) Sözün üstünde gösterilecek emojiler ve sözün başladığı an.</summary>
        public string[] LineEmojis { get; private set; }
        public float LineTime { get; private set; }

        Transform hammer, body;
        Transform player;
        float t;

        public static CraftsmanKiwi Spawn(GameObject kiwiVisualPrefab, Level.Workbench bench)
        {
            var root = new GameObject("UstaKiwi").transform;
            root.SetParent(bench.transform, false);
            root.localPosition = new Vector3(1.5f, 0.36f, 0.2f);
            root.localRotation = Quaternion.Euler(0f, -90f, 0f);

            var visual = Instantiate(kiwiVisualPrefab, root);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localScale *= 1.1f;
            KiwiLook.Apply(visual.transform);

            // Usta kıyafeti: önlük ve çekiç
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(apron.GetComponent<Collider>());
            apron.transform.SetParent(visual.transform, false);
            apron.transform.localPosition = new Vector3(0f, -0.05f, 0.27f);
            apron.transform.localScale = new Vector3(0.42f, 0.42f, 0.06f);
            apron.GetComponent<Renderer>().sharedMaterial = GrayMat(0.85f);

            var hammerRoot = new GameObject("Hammer").transform;
            hammerRoot.SetParent(visual.transform, false);
            hammerRoot.localPosition = new Vector3(0.3f, 0.05f, 0.15f);
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(handle.GetComponent<Collider>());
            handle.transform.SetParent(hammerRoot, false);
            handle.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            handle.transform.localScale = new Vector3(0.04f, 0.18f, 0.04f);
            handle.GetComponent<Renderer>().sharedMaterial = GrayMat(0.3f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(hammerRoot, false);
            head.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            head.transform.localScale = new Vector3(0.2f, 0.09f, 0.09f);
            head.GetComponent<Renderer>().sharedMaterial = GrayMat(0.6f, 0.8f);

            var ck = root.gameObject.AddComponent<CraftsmanKiwi>();
            ck.hammer = hammerRoot;
            ck.body = visual.transform;
            return ck;
        }

        void Start()
        {
            var pc = FindAnyObjectByType<Flight.KiwiController>();
            if (pc != null) player = pc.transform;
            Say(Greetings);
        }

        public void SayGreeting() { Say(Greetings); Current = this; }
        public void SayNotEnough() { Say(NotEnough); }
        public void SayBuilt() { Say(Built); }

        void Say((string text, string[] emo)[] a)
        {
            var l = a[Random.Range(0, a.Length)];
            Line = l.text; LineEmojis = l.emo; LineTime = Time.unscaledTime;
        }

        void Update()
        {
            t += Time.deltaTime;
            bool near = player != null && (player.position - transform.position).sqrMagnitude < 25f;
            if (near)
            {
                // Oyuncuya dön, çekici omzuna al
                Vector3 to = player.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 4f * Time.deltaTime);
                hammer.localRotation = Quaternion.Slerp(hammer.localRotation, Quaternion.Euler(-30f, 0f, 0f), 6f * Time.deltaTime);
                body.localRotation = Quaternion.identity;
            }
            else
            {
                // Tezgâhta çekiç sallar
                float swing = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 3.2f)), 3f);
                hammer.localRotation = Quaternion.Euler(-100f * swing + 20f, 0f, 0f);
                body.localRotation = Quaternion.Euler(10f + swing * 8f, 0f, 0f);
            }
        }

        static Material GrayMat(float g, float metallic = 0f)
        {
            var m = new Material(Shader.Find("Standard")) { color = new Color(g, g, g) };
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", 0.3f);
            return m;
        }
    }
}
