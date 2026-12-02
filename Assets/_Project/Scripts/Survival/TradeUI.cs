using System;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// Kiwiyle takas penceresi (IMGUI). Enter: takas, Esc/E: kapat.
    /// Görünüm: karton üstüne yapıştırılmış krem kâğıt konuşma balonu; kuyruğu tüccar kiwiyi gösterir,
    /// sol üstte bantlı sarı "TAKAS" etiketi, malzemeler ikonla.
    /// </summary>
    public class TradeUI : MonoBehaviour
    {
        public bool IsOpen { get; private set; }

        KiwiTrader trader;
        Action onClose;
        string reply;
        bool lastOk;
        float openedAt, resultAt = -10f;

        // Palet: kraft karton + krem kâğıt + koyu mürekkep
        static readonly Color Ink = new Color(0.29f, 0.18f, 0.09f);
        static readonly Color InkSoft = new Color(0.29f, 0.18f, 0.09f, 0.65f);
        static readonly Color Kraft = new Color(0.96f, 0.78f, 0.42f);
        static readonly Color KraftDark = new Color(0.62f, 0.43f, 0.2f);
        static readonly Color Paper = new Color(1f, 0.97f, 0.88f);
        static readonly Color Yellow = new Color(1f, 0.83f, 0.3f);
        static readonly Color Tape = new Color(1f, 0.96f, 0.75f, 0.75f);
        static readonly Color Bad = new Color(0.82f, 0.16f, 0.1f);

        public void Open(KiwiTrader t, Action closed)
        {
            trader = t;
            onClose = closed;
            reply = null;
            IsOpen = true;
            openedFrame = Time.frameCount;
            openedAt = Time.unscaledTime;
            resultAt = -10f;
            trader.HoldStill(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (trader != null) trader.HoldStill(false);
            onClose?.Invoke();
        }

        int openedFrame;

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return; // açan E basışı hemen kapatmasın
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)) Close();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) DoTrade();
        }

        void DoTrade()
        {
            if (!trader.Available) return;
            lastOk = trader.TryTrade(out reply);
            resultAt = Time.unscaledTime;
        }

        // ------------------------------------------------------------ çizim
        void OnGUI()
        {
            if (!IsOpen || trader == null) return;
            UIKit.Begin();
            GUI.depth = -10;
            Styles();
            float now = Time.unscaledTime;
            float age = now - openedAt;

            var r = new Rect(UIKit.RefW * 0.5f - 430f, 560f, 860f, 350f);
            var m = GUI.matrix;
            var oldColor = GUI.color;

            // Açılış: aşağıdan zıplayarak gelir, hafif eğik durur
            float k = Mathf.Clamp01(age / 0.35f);
            float pop = 1f - Mathf.Pow(1f - k, 3f) + Mathf.Sin(k * Mathf.PI) * 0.08f;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(age / 0.15f));
            float shake = 0f;
            float since = now - resultAt;
            if (!lastOk && since < 0.4f) shake = Mathf.Sin(since * 60f) * 10f * (1f - since / 0.4f);
            r.x += shake;
            r.y += (1f - pop) * 120f;
            UIKit.RotateAround(-1.2f, r.center);
            GUIUtility.ScaleAroundPivot(Vector2.one * Mathf.Lerp(0.85f, 1f, pop), GUI.matrix.MultiplyPoint3x4(r.center));

            // 1) gölge + karton arka plan
            Card(new Rect(r.x + 8f, r.y + 14f, r.width, r.height), new Color(0.2f, 0.11f, 0.04f, 0.35f), 22f);
            Card(r, Kraft, 22f);
            UIKit.RoundFrame(r, KraftDark, 22f, 3f);
            // 2) konuşma kuyruğu: tüccar kiwiyi gösterir
            DrawTail(r);
            // 3) krem kâğıt yüz
            var p = new Rect(r.x + 12f, r.y + 12f, r.width - 24f, r.height - 24f);
            Card(p, Paper, 16f);
            UIKit.RoundFrame(p, new Color(0.85f, 0.7f, 0.45f, 0.8f), 16f, 2f);
            // köşe bantları
            TapeStrip(new Vector2(p.xMax - 30f, p.y + 2f), 34f);
            TapeStrip(new Vector2(p.x + 34f, p.yMax - 2f), 28f);

            // 4) etiket: sarı karton "TAKAS"
            DrawTag(new Rect(r.x + 28f, r.y - 30f, 210f, 60f));

            // 5) tüccarın sözü
            string quote = "“" + (reply ?? trader.Pitch) + "”";
            UIKit.Print(new Rect(p.x + 250f, p.y + 14f, p.width - 280f, 64f), quote, stQuote, Ink, false);
            // (Emir) sözle ilgili emojiler, konuşma baloncuğunun içinde: etiketin altında, sözün solunda
            EmojiStrip.Draw(new Rect(p.x + 36f, p.y + 30f, 190f, 48f),
                            reply != null ? trader.ReplyEmojis : trader.PitchEmojis, 38f, reply != null ? now - resultAt : age);

            // 6) teklif: [2 odun] → [2 kumaş]
            var offer = trader.Offer;
            int getAmt = Mathf.RoundToInt(offer.getAmount * KiwiTrader.PriceBonus);
            float okPop = lastOk && since < 0.5f ? 1f + 0.15f * Mathf.Sin(since / 0.5f * Mathf.PI) : 1f;
            float cy = p.y + 128f;
            OfferBlock(new Vector2(p.center.x - 170f, cy), offer.give, offer.giveAmount, 1f);
            DrawArrow(new Vector2(p.center.x - 48f, cy), new Vector2(p.center.x + 48f, cy));
            OfferBlock(new Vector2(p.center.x + 170f, cy), offer.get, getAmt, okPop);
            if (KiwiTrader.PriceBonus > 1f) Stamp(new Vector2(p.center.x + 290f, cy - 40f), "İKİ KAT!");

            // 7) envanter
            var inv = Inventory.Instance;
            bool can = inv != null && inv.Get(offer.give) >= offer.giveAmount;
            if (inv != null) DrawInventory(new Vector2(p.center.x, p.y + 218f), inv, offer, can);

            // 8) düğmeler
            bool avail = trader.Available;
            string label = !avail ? "TAKAS YAPILDI" : can ? "TAKAS ET" : "YETERSİZ MALZEME";
            if (CardButton(new Rect(p.x + 28f, p.yMax - 76f, 500f, 58f), label, can && avail ? "Enter" : null, can && avail ? Yellow : new Color(0.86f, 0.82f, 0.74f), can && avail))
                DoTrade();
            if (CardButton(new Rect(p.x + 548f, p.yMax - 76f, 260f, 58f), "Kapat", "Esc", Paper, true))
                Close();

            GUI.matrix = m;
            GUI.color = oldColor;
        }

        // ------------------------------------------------------------ parçalar
        static void Card(Rect r, Color c, float radius)
            => GUI.DrawTexture(r, Cardboard(), ScaleMode.StretchToFill, true, 0f, c * GUI.color, 0f, radius);

        void DrawTail(Rect r)
        {
            var cam = Camera.main;
            if (cam == null || !UIKit.WorldToGUI(cam, trader.transform.position + Vector3.up * 0.7f, out Vector2 g)) return;
            var b = new Vector2(Mathf.Clamp(g.x, r.x + 300f, r.xMax - 90f), r.y + 6f);
            Vector2 d = g - b;
            if (d.y > -30f) return;                                   // kiwi balonun altında kaldıysa kuyruk yok
            float len = Mathf.Clamp(d.magnitude * 0.45f, 40f, 90f);
            float ang = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
            ang = Mathf.Clamp(ang, -50f, 50f);
            var mm = GUI.matrix;
            UIKit.RotateAround(ang, b);
            var tri = Triangle();
            var old = GUI.color;
            GUI.color = old * KraftDark;
            GUI.DrawTexture(new Rect(b.x - 34f, b.y - len - 6f, 68f, len + 22f), tri);
            GUI.color = old * Kraft;
            GUI.DrawTexture(new Rect(b.x - 30f, b.y - len, 60f, len + 18f), tri);
            GUI.color = old * Paper;
            GUI.DrawTexture(new Rect(b.x - 20f, b.y - len + 18f, 40f, len + 4f), tri);
            GUI.color = old;
            GUI.matrix = mm;
        }

        void DrawTag(Rect t)
        {
            var mm = GUI.matrix;
            UIKit.RotateAround(-4f, t.center);
            Card(new Rect(t.x + 4f, t.y + 7f, t.width, t.height), new Color(0.2f, 0.11f, 0.04f, 0.3f), 10f);
            Card(t, Yellow, 10f);
            UIKit.RoundFrame(t, KraftDark, 10f, 2.5f);
            // etiket deliği + ip
            UIKit.Circle(new Vector2(t.x + 22f, t.center.y), 7f, new Color(0.45f, 0.3f, 0.14f));
            UIKit.Circle(new Vector2(t.x + 22f, t.center.y), 4f, Paper);
            // karton harfler: açık kabartma + koyu yüz
            var tr = new Rect(t.x + 40f, t.y, t.width - 46f, t.height);
            UIKit.Print(new Rect(tr.x + 2f, tr.y + 3f, tr.width, tr.height), "TAKAS", stTag, new Color(1f, 0.95f, 0.75f), false);
            UIKit.Print(tr, "TAKAS", stTag, Ink, false);
            GUI.matrix = mm;
        }

        static void TapeStrip(Vector2 c, float angle)
        {
            var mm = GUI.matrix;
            UIKit.RotateAround(angle, c);
            UIKit.Rect(new Rect(c.x - 44f, c.y - 13f, 88f, 26f), Tape);
            UIKit.Rect(new Rect(c.x - 44f, c.y - 13f, 88f, 3f), new Color(1f, 1f, 1f, 0.5f));
            GUI.matrix = mm;
        }

        void OfferBlock(Vector2 c, Resource res, int amount, float scale)
        {
            float s = 76f * scale;
            UIKit.Circle(c + new Vector2(28f, 2f), s * 0.62f, new Color(0.96f, 0.86f, 0.62f));
            UIKit.Ring(c + new Vector2(28f, 2f), s * 0.62f, new Color(0.85f, 0.7f, 0.45f), 2f);
            var icon = Icon(res);
            if (icon != null) GUI.DrawTexture(new Rect(c.x + 28f - s * 0.5f, c.y + 2f - s * 0.5f, s, s), icon, ScaleMode.ScaleToFit, true);
            stAmount.fontSize = Mathf.RoundToInt(46 * scale);
            UIKit.Print(new Rect(c.x - 110f, c.y - 32f, 80f, 64f), amount.ToString(), stAmount, Ink, false);
            UIKit.Print(new Rect(c.x - 32f, c.y + 52f, 120f, 26f), Inventory.Name(res), stNameC, InkSoft, false);
        }

        static void DrawArrow(Vector2 a, Vector2 b)
        {
            var c = new Color(0.62f, 0.43f, 0.2f);
            UIKit.Line(a, b, c, 7f);
            UIKit.Line(b + new Vector2(3f, 0f), b + new Vector2(-17f, -15f), c, 7f);
            UIKit.Line(b + new Vector2(3f, 0f), b + new Vector2(-17f, 15f), c, 7f);
        }

        void Stamp(Vector2 c, string text)
        {
            var mm = GUI.matrix;
            UIKit.RotateAround(12f, c);
            var rr = new Rect(c.x - 66f, c.y - 20f, 132f, 40f);
            UIKit.RoundFrame(rr, Bad, 8f, 3f);
            UIKit.Print(rr, text, stStamp, Bad, false);
            GUI.matrix = mm;
        }

        void DrawInventory(Vector2 c, Inventory inv, TradeOffer offer, bool can)
        {
            const float slot = 108f;
            float x = c.x - (90f + slot * 3f) * 0.5f;
            UIKit.Print(new Rect(x, c.y - 16f, 90f, 32f), "Sende:", stName, InkSoft, false);
            x += 90f;
            for (int i = 0; i < 3; i++)
            {
                var res = (Resource)i;
                var icon = Icon(res);
                if (icon != null) GUI.DrawTexture(new Rect(x, c.y - 17f, 34f, 34f), icon, ScaleMode.ScaleToFit, true);
                bool lacking = res == offer.give && !can;
                UIKit.Print(new Rect(x + 40f, c.y - 16f, 60f, 32f), inv.Get(res).ToString(), stCount, lacking ? Bad : Ink, false);
                x += slot;
            }
        }

        bool CardButton(Rect r, string label, string key, Color fill, bool enabled)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            float lift = hover ? 3f : 0f;
            var face = new Rect(r.x, r.y - lift, r.width, r.height);
            Card(new Rect(r.x, r.y + 6f, r.width, r.height), KraftDark * new Color(1f, 1f, 1f, enabled ? 1f : 0.5f), 14f);
            Card(face, hover ? Color.Lerp(fill, Color.white, 0.25f) : fill, 14f);
            UIKit.RoundFrame(face, enabled ? KraftDark : new Color(0.62f, 0.43f, 0.2f, 0.4f), 14f, 2.5f);
            var textRect = key != null ? new Rect(face.x, face.y, face.width - 70f, face.height) : face;
            UIKit.Print(textRect, label, stButton, enabled ? Ink : InkSoft, false);
            if (key != null)
            {
                stKey.fontSize = key.Length > 3 ? 15 : 17;
                var kr = new Rect(face.xMax - 82f, face.center.y - 16f, 64f, 32f);
                UIKit.Round(new Rect(kr.x, kr.y + 3f, kr.width, kr.height), new Color(0.2f, 0.11f, 0.04f, 0.35f), 8f);
                UIKit.Round(kr, new Color(1f, 0.98f, 0.92f), 8f);
                UIKit.RoundFrame(kr, KraftDark, 8f, 2f);
                UIKit.Print(kr, key, stKey, Ink, false);
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
        }

        // ------------------------------------------------------------ stiller + dokular
        GUIStyle stQuote, stTag, stAmount, stName, stNameC, stCount, stButton, stKey, stStamp;
        void Styles()
        {
            if (stQuote != null) return;
            var baseSt = new GUIStyle(GUI.skin.label) { wordWrap = false, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            stQuote = new GUIStyle(baseSt) { fontSize = 23, fontStyle = FontStyle.Italic, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            stTag = new GUIStyle(baseSt) { fontSize = 36 };
            stAmount = new GUIStyle(baseSt) { fontSize = 46, alignment = TextAnchor.MiddleRight };
            stName = new GUIStyle(baseSt) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
            stNameC = new GUIStyle(stName) { alignment = TextAnchor.MiddleCenter };
            stCount = new GUIStyle(baseSt) { fontSize = 24, alignment = TextAnchor.MiddleLeft };
            stButton = new GUIStyle(baseSt) { fontSize = 26 };
            stKey = new GUIStyle(baseSt) { fontSize = 17 };
            stStamp = new GUIStyle(baseSt) { fontSize = 20 };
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

        static Texture2D cardboard;
        /// <summary>Gri tonlu karton/kâğıt dokusu (lif çizgileri + benekler); renk çizimde verilir.</summary>
        static Texture2D Cardboard()
        {
            if (cardboard != null) return cardboard;
            const int W = 256, H = 128;
            cardboard = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[W * H];
            var rng = new System.Random(7);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float blot = Mathf.PerlinNoise(x * 0.035f, y * 0.06f) - 0.5f;
                    float fiber = Mathf.PerlinNoise(x * 0.9f + 31f, y * 0.07f) - 0.5f;   // yatay lifler
                    float grain = Mathf.PerlinNoise(x * 0.4f + 7f, y * 0.4f + 3f) - 0.5f;
                    float speck = rng.NextDouble() < 0.012 ? -0.12f : 0f;
                    float v = 0.95f + blot * 0.07f + fiber * 0.05f + grain * 0.04f + speck;
                    px[y * W + x] = new Color(v, v, v, 1f);
                }
            cardboard.SetPixels(px);
            cardboard.Apply(true);
            return cardboard;
        }

        static Texture2D tri;
        /// <summary>Yukarıyı gösteren yumuşak kenarlı beyaz üçgen.</summary>
        static Texture2D Triangle()
        {
            if (tri != null) return tri;
            const int s = 64;
            tri = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float v = 1f - (y + 0.5f) / s;           // GUI'de üst = y=s-1 → v=0 uç, alt v=1 taban
                    float half = v * 0.5f;
                    float u = Mathf.Abs((x + 0.5f) / s - 0.5f);
                    float a = Mathf.Clamp01((half - u) * s * 0.6f);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            tri.SetPixels(px);
            tri.Apply();
            return tri;
        }
    }
}
