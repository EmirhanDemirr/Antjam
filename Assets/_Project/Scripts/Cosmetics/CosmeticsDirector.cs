using System.Collections.Generic;
using Antjam.Flight;
using Antjam.Level;
using Antjam.Survival;
using Antjam.UI;
using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Cosmetics
{
    /// <summary>
    /// Aksesuar sistemi (her sahnede kendiliğinden kurulur, paylaşılan dosyalara dokunmaz):
    ///  - Oyuncu kiwisine (ve menüdeki kiwiye) gardıroptakileri takar.
    ///  - Usta Kiwi bıyıklı + kepli; diğer kiwilerin bir kısmı rastgele aksesuarlı.
    ///  - Çalışma tezgâhı açıkken sağ sütunda "AKSESUAR" paneli: canlı portre, dönen küçük resimler, yap / tak / çıkar.
    /// </summary>
    public class CosmeticsDirector : MonoBehaviour
    {
        const int ThumbLayer = 31;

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
            if (FindAnyObjectByType<CosmeticsDirector>() != null) return;
            new GameObject("[Cosmetics]").AddComponent<CosmeticsDirector>();
        }

        KiwiCosmetics player, menuKiwi;
        WingDesignerUI designer;
        float nextScan;
        readonly HashSet<Object> decorated = new HashSet<Object>();

        void OnEnable() => Wardrobe.Changed += Reapply;
        void OnDisable() => Wardrobe.Changed -= Reapply;

        void Reapply()
        {
            if (player != null) Wardrobe.ApplyTo(player);
            if (menuKiwi != null) Wardrobe.ApplyTo(menuKiwi);
        }

        void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                Scan();
            }
            if (designer != null && designer.IsOpen) { RenderThumbs(); RenderPortrait(); }
        }

        void Scan()
        {
            if (designer == null) designer = FindAnyObjectByType<WingDesignerUI>();
            if (player == null)
            {
                var k = FindAnyObjectByType<KiwiController>();
                if (k != null) { player = Attach(k.transform); Wardrobe.ApplyTo(player); }
            }
            if (menuKiwi == null)
            {
                var menu = FindAnyObjectByType<MainMenu>();
                if (menu != null && menu.kiwi != null) { menuKiwi = Attach(menu.kiwi); Wardrobe.ApplyTo(menuKiwi); }
            }
            foreach (var c in FindObjectsByType<CraftsmanKiwi>())
            {
                if (c == null || !decorated.Add(c)) continue;
                var kc = Attach(c.transform);
                kc.Wear(CosmeticCatalog.Get("mustache"));
                kc.Wear(CosmeticCatalog.Get("cap"));
            }
            foreach (var n in FindObjectsByType<KiwiNPC>())
            {
                if (n == null || !decorated.Add(n) || n.GetComponentInParent<CraftsmanKiwi>() != null || n.GetComponentInChildren<CraftsmanKiwi>() != null) continue;
                if (Random.value > 0.35f) continue;
                var kc = Attach(n.transform);
                var a = CosmeticCatalog.All[Random.Range(0, CosmeticCatalog.All.Count)];
                kc.Wear(a);
                if (Random.value < 0.3f)
                {
                    var b = CosmeticCatalog.All[Random.Range(0, CosmeticCatalog.All.Count)];
                    if (b.slot != a.slot) kc.Wear(b);
                }
            }
        }

        static KiwiCosmetics Attach(Transform t)
        {
            var k = t.GetComponent<KiwiCosmetics>();
            return k != null ? k : t.gameObject.AddComponent<KiwiCosmetics>();
        }

        // ------------------------------------------------------------ küçük resimler (ayrı katman, uzakta, elle render)
        class Thumb { public CosmeticItem item; public GameObject go; public RenderTexture rt; public Vector3 center; public float radius; }
        readonly List<Thumb> thumbs = new List<Thumb>();
        Camera thumbCam;
        Transform thumbRoot;
        string hoverId;

        void SetupThumbs()
        {
            thumbRoot = new GameObject("CosmeticThumbs").transform;
            thumbRoot.SetParent(transform, false);
            thumbRoot.position = new Vector3(0f, -5000f, 0f);
            thumbCam = new GameObject("ThumbCam").AddComponent<Camera>();
            thumbCam.transform.SetParent(thumbRoot, false);
            thumbCam.enabled = false;
            thumbCam.clearFlags = CameraClearFlags.SolidColor;
            thumbCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            thumbCam.cullingMask = 1 << ThumbLayer;
            thumbCam.fieldOfView = 24f;
            thumbCam.nearClipPlane = 0.01f; thumbCam.farClipPlane = 50f;
            var key = new GameObject("ThumbLight").AddComponent<Light>();
            key.transform.SetParent(thumbRoot, false);
            key.type = LightType.Directional;
            key.cullingMask = 1 << ThumbLayer;
            key.intensity = 0.75f;
            key.color = new Color(1f, 0.96f, 0.88f);
            key.transform.rotation = Quaternion.Euler(30f, 200f, 0f);
            key.shadows = LightShadows.None;

            foreach (var item in CosmeticCatalog.All)
            {
                var go = CosmeticCatalog.Spawn(item, thumbRoot, ThumbLayer);
                var b = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { b.Encapsulate(r.bounds); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                var rt = new RenderTexture(176, 176, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Thumb_" + item.id };
                thumbs.Add(new Thumb { item = item, go = go, rt = rt, center = go.transform.InverseTransformPoint(b.center), radius = b.extents.magnitude });
                go.SetActive(false);
            }
        }

        void RenderThumbs()
        {
            if (thumbCam == null) SetupThumbs();
            float t = Time.unscaledTime;
            for (int i = 0; i < thumbs.Count; i++)
            {
                var th = thumbs[i];
                bool hover = th.item.id == hoverId;
                th.go.SetActive(true);
                float yaw = hover ? t * 120f : 25f + Mathf.Sin(t * 0.9f + i * 1.3f) * 22f;
                th.go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Vector3 c = th.go.transform.TransformPoint(th.center);
                float dist = th.radius / Mathf.Tan(thumbCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                thumbCam.transform.position = c + new Vector3(0f, Mathf.Sin(16f * Mathf.Deg2Rad), Mathf.Cos(16f * Mathf.Deg2Rad)) * dist;
                thumbCam.transform.LookAt(c);
                thumbCam.targetTexture = th.rt;
                thumbCam.Render();
                th.go.SetActive(false);
            }
            thumbCam.targetTexture = null;
        }

        // ------------------------------------------------------------ canlı portre
        Camera portraitCam;
        RenderTexture portraitRT;

        void RenderPortrait()
        {
            if (player == null || player.Anchor == null)
            {
                if (player != null) Wardrobe.ApplyTo(player);   // çapa ilk takışta kurulur
                if (player == null || player.Anchor == null) return;
            }
            if (portraitCam == null)
            {
                portraitCam = new GameObject("PortraitCam").AddComponent<Camera>();
                portraitCam.transform.SetParent(transform, false);
                portraitCam.enabled = false;
                portraitCam.fieldOfView = 30f;
                portraitCam.nearClipPlane = 0.01f;
                portraitCam.farClipPlane = 300f;
                portraitCam.cullingMask = ~((1 << ThumbLayer) | (1 << 5));
                portraitRT = new RenderTexture(572, 356, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "KiwiPortrait" };
            }
            float L = player.L;
            Vector3 head = player.HeadCenter;
            Vector3 up = player.transform.up;
            Vector3 fwd = Vector3.ProjectOnPlane(player.Anchor.forward, up).normalized;
            float yaw = Mathf.Sin(Time.unscaledTime * 0.5f) * 38f;
            Vector3 dir = Quaternion.AngleAxis(yaw, up) * (fwd * Mathf.Cos(10f * Mathf.Deg2Rad) + up * Mathf.Sin(10f * Mathf.Deg2Rad));
            portraitCam.transform.position = head + dir * (L * 4.6f);
            portraitCam.transform.LookAt(head - up * (L * 0.15f), up);
            portraitCam.targetTexture = portraitRT;
            portraitCam.Render();
            portraitCam.targetTexture = null;
        }

        void OnDestroy()
        {
            foreach (var th in thumbs) if (th.rt != null) th.rt.Release();
            if (portraitRT != null) portraitRT.Release();
        }

        // ------------------------------------------------------------ panel
        static readonly Color Yellow = new Color(1f, 0.83f, 0.3f);
        static readonly Color Cream = new Color(0.97f, 0.93f, 0.84f);
        static readonly Color Ink = new Color(0.27f, 0.17f, 0.09f);
        string status; float statusAt = -10f;
        readonly Dictionary<string, float> popAt = new Dictionary<string, float>(), shakeAt = new Dictionary<string, float>();
        GUIStyle stTitle, stHint, stName, stTag, stCost, stStatus;

        void OnGUI()
        {
            if (designer == null || !designer.IsOpen) return;
            UIKit.Begin();
            GUI.depth = -5;
            Styles();
            float now = Time.unscaledTime;
            var r = new Rect(1580f, 290f, 310f, 756f);
            UIKit.PanelBox(r);
            UIKit.Rect(new Rect(r.x, r.y, 6f, r.height), Yellow);
            UIKit.Print(new Rect(r.x + 20f, r.y + 10f, r.width - 30f, 32f), "AKSESUAR", stTitle, Color.white);
            UIKit.Print(new Rect(r.x + 20f, r.y + 40f, r.width - 30f, 20f), "Usta yapar  ·  tıkla: tak / çıkar", stHint, new Color(1f, 1f, 1f, 0.6f), false);

            // portre
            var pr = new Rect(r.x + 16f, r.y + 66f, r.width - 30f, 178f);
            UIKit.Round(pr, new Color(0.55f, 0.72f, 0.85f), 12f);
            if (portraitRT != null) GUI.DrawTexture(pr, portraitRT, ScaleMode.ScaleAndCrop, false, 0f, GUI.color, 0f, 12f);
            UIKit.RoundFrame(pr, Yellow, 12f, 3f);
            if (now - statusAt < 2.6f && !string.IsNullOrEmpty(status))
            {
                float a = Mathf.Clamp01((2.6f - (now - statusAt)) / 0.4f);
                var sr = new Rect(pr.x + 8f, pr.yMax - 38f, pr.width - 16f, 30f);
                UIKit.Round(sr, new Color(0f, 0f, 0f, 0.7f * a), 15f);
                UIKit.Print(sr, status, stStatus, new Color(1f, 1f, 1f, a), false);
            }

            // ızgara: 2 sütun
            string hovered = null;
            var inv = Inventory.Instance;
            const float tw = 136f, th = 114f, gap = 8f;
            for (int i = 0; i < CosmeticCatalog.All.Count; i++)
            {
                var it = CosmeticCatalog.All[i];
                var tr = new Rect(r.x + 16f + (i % 2) * (tw + gap), r.y + 256f + (i / 2) * (th + gap), tw, th);
                if (shakeAt.TryGetValue(it.id, out float sh) && now - sh < 0.35f) tr.x += Mathf.Sin((now - sh) * 70f) * 6f * (1f - (now - sh) / 0.35f);
                bool hover = tr.Contains(Event.current.mousePosition);
                if (hover) hovered = it.id;
                if (DrawTile(tr, it, inv, hover, now)) Click(it, inv);
            }
            if (Event.current.type == EventType.Repaint) hoverId = hovered;
        }

        bool DrawTile(Rect tr, CosmeticItem it, Inventory inv, bool hover, float now)
        {
            bool owned = Wardrobe.Owns(it.id), wearing = Wardrobe.Wears(it.id);
            bool can = owned || Inventory.Unlimited || it.Affordable(inv);
            float pop = popAt.TryGetValue(it.id, out float p) && now - p < 0.45f ? 1f + 0.08f * Mathf.Sin((now - p) / 0.45f * Mathf.PI) : 1f;
            var c = tr.center; tr.width *= pop; tr.height *= pop; tr.center = c;
            float lift = hover ? 3f : 0f;
            var face = new Rect(tr.x, tr.y - lift, tr.width, tr.height);
            UIKit.Round(new Rect(tr.x, tr.y + 4f, tr.width, tr.height), new Color(0f, 0f, 0f, 0.45f), 12f);
            Color bg = owned ? Cream : new Color(0.2f, 0.19f, 0.17f, 0.95f);
            if (hover) bg = Color.Lerp(bg, Color.white, 0.15f);
            UIKit.Round(face, bg, 12f);
            if (wearing) UIKit.RoundFrame(face, Yellow, 12f, 4f);
            else if (hover) UIKit.RoundFrame(face, new Color(1f, 1f, 1f, 0.6f), 12f, 2f);

            var th = thumbs.Find(x => x.item == it);
            if (th != null && th.rt != null)
            {
                var old = GUI.color;
                if (!owned && !can) GUI.color = new Color(old.r * 0.55f, old.g * 0.55f, old.b * 0.55f, old.a);
                GUI.DrawTexture(new Rect(face.center.x - 40f, face.y + 2f, 80f, 80f), th.rt, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            UIKit.Print(new Rect(face.x + 4f, face.y + 76f, face.width - 8f, 18f), it.name, stName, owned ? Ink : Color.white, false);

            var row = new Rect(face.x + 6f, face.y + 94f, face.width - 12f, 18f);
            if (owned)
                UIKit.Print(row, wearing ? "TAKILI" : "tıkla: tak", stTag, wearing ? new Color(0.75f, 0.5f, 0.05f) : new Color(0.27f, 0.17f, 0.09f, 0.6f), false);
            else DrawCost(row, it, inv);

            if (wearing)
            {
                var b = new Vector2(face.xMax - 14f, face.y + 14f);
                UIKit.Circle(b, 10f, Yellow);
                UIKit.Line(b + new Vector2(-5f, 0f), b + new Vector2(-1f, 4f), Ink, 3f);
                UIKit.Line(b + new Vector2(-1f, 4f), b + new Vector2(5f, -4f), Ink, 3f);
            }
            return GUI.Button(face, GUIContent.none, GUIStyle.none);
        }

        void DrawCost(Rect row, CosmeticItem it, Inventory inv)
        {
            var parts = new List<(Resource r, int n)>();
            if (it.wood > 0) parts.Add((Resource.Wood, it.wood));
            if (it.metal > 0) parts.Add((Resource.Metal, it.metal));
            if (it.fabric > 0) parts.Add((Resource.Fabric, it.fabric));
            float w = parts.Count * 44f, x = row.center.x - w * 0.5f;
            foreach (var (res, n) in parts)
            {
                var icon = Icon(res);
                if (icon != null) GUI.DrawTexture(new Rect(x, row.y - 1f, 20f, 20f), icon, ScaleMode.ScaleToFit, true);
                bool enough = Inventory.Unlimited || (inv != null && inv.Get(res) >= n);
                UIKit.Print(new Rect(x + 21f, row.y, 22f, 18f), n.ToString(), stCost, enough ? Color.white : new Color(1f, 0.42f, 0.35f), false);
                x += 44f;
            }
        }

        void Click(CosmeticItem it, Inventory inv)
        {
            float now = Time.unscaledTime;
            if (Wardrobe.Owns(it.id))
            {
                bool on = Wardrobe.Toggle(it.id);
                Say(on ? it.name + " takıldı" : it.name + " çıkarıldı");
                popAt[it.id] = now;
                return;
            }
            if (!(Inventory.Unlimited || it.Affordable(inv)))
            {
                shakeAt[it.id] = now;
                Say("Malzeme yetmiyor");
                return;
            }
            it.Pay(inv);
            Wardrobe.Unlock(it.id);
            if (!Wardrobe.Wears(it.id)) Wardrobe.Toggle(it.id);
            popAt[it.id] = now;
            Say("Usta yaptı: " + it.name + "!");
            var usta = CraftsmanKiwi.Current;
            if (usta != null)
            {
                EmoteSystem.Instance?.Show(usta.transform, 1.25f, "sparkle", "heart");
                Audio.FlightAudio.Talk(usta.transform.position, 0.8f, 0.1f);
            }
        }

        void Say(string s) { status = s; statusAt = Time.unscaledTime; }

        void Styles()
        {
            if (stTitle != null) return;
            stTitle = new GUIStyle(UIKit.Label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = false };
            stHint = new GUIStyle(UIKit.Small) { fontSize = 15, wordWrap = false };
            stName = new GUIStyle(UIKit.Label) { fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            stTag = new GUIStyle(stName) { fontSize = 13 };
            stCost = new GUIStyle(stName) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
            stStatus = new GUIStyle(stName) { fontSize = 16 };
        }

        static Texture2D[] icons;
        static Texture2D Icon(Resource r)
        {
            if (icons == null)
                icons = new[]
                {
                    Resources.Load<Texture2D>("Antjam/UI/icon_wood"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_metal"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_fabric"),
                };
            return icons[(int)r];
        }
    }
}
