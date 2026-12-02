using System;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Wings
{
    /// <summary>
    /// Çalışma tezgâhı ekranı: kanat kontrol noktalarını sürükle, materyal oranını ayarla, statları gör.
    /// Kanat aynalanır, kök noktaları sabittir. Değişiklikler kiwinin üstünde canlı önizlenir.
    /// </summary>
    public class WingDesignerUI : MonoBehaviour
    {
        // Çizim alanının dünya karşılığı (metre)
        const float XMin = -0.3f, XMax = 1.75f, YMin = -0.68f, YMax = 0.68f;
        const int TexW = 300, TexH = 200;
        static readonly Rect CanvasRect = new Rect(70, 150, 900, 600);

        public float bodyMass = 2.2f;

        public bool IsOpen { get; private set; }

        WingDesign design;
        WingDesign openedWith; // SIFIRLA bu hale döndürür (Emir)
        WingStats stats;
        bool valid;
        string invalidReason;
        Action<WingDesign> onEquip, onPreview;
        Action onCancel;

        Texture2D canvasTex;
        Color32[] pixels;
        int dragIndex = -1;
        bool dirty;

        public void Open(WingDesign start, Action<WingDesign> equip, Action cancel, Action<WingDesign> preview)
        {
            design = (start ?? WingDesign.Default()).Clone();
            openedWith = design.Clone();
            onEquip = equip; onCancel = cancel; onPreview = preview;
            IsOpen = true;
            dirty = true;
            tool = Tool.Shape; painting = false; textFocused = false; // her açılışta ilk adımdan başla
            Recompute();
        }

        public void Close() { IsOpen = false; dragIndex = -1; }

        void Recompute()
        {
            design.NormalizeMaterials();
            valid = design.IsValid(out invalidReason);
            stats = design.Compute(bodyMass);
            if (valid) onPreview?.Invoke(design);
            dirty = true;
        }

        void Update()
        {
            if (!IsOpen) return;
            // Yazı kutusundayken Esc/Enter sadece kutudan çıkar (Emir)
            if (textFocused && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            { textFocused = false; return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); onCancel?.Invoke(); }
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && valid) Advance();
        }

        bool Affordable(out int w, out int m, out int f)
        {
            design.Cost(out w, out m, out f);
            var inv = Survival.Inventory.Instance;
            return inv == null || inv.Has(w, m, f);
        }

        void Equip()
        {
            // Malzeme harcanır; yetmezse Usta söylenir
            design.Cost(out int w, out int m, out int f);
            var inv = Survival.Inventory.Instance;
            var usta = Survival.CraftsmanKiwi.Current;
            if (inv != null && !inv.TrySpend(w, m, f))
            {
                if (usta != null) usta.SayNotEnough();
                return;
            }
            if (usta != null) usta.SayBuilt();
            Close();
            onEquip?.Invoke(design.Clone());
        }

        // ------------------------------------------------------------------ GUI
        void OnGUI()
        {
            if (!IsOpen) return;
            UIKit.Begin();
            GUI.depth = -10;

            UIKit.PanelBox(new Rect(40, 40, 960, 1000));
            UIKit.Shadowed(new Rect(70, 55, 900, 60), "ÇALIŞMA TEZGÂHI — Kanadını çiz", UIKit.Title);
            string hint = tool == Tool.Shape ? "Noktaları sürükle · kenara tıkla: yeni nokta · sağ tık: noktayı sil. Diğer kanat aynalanır."
                        : tool == Tool.Paint ? "Sol tık: boya · Sağ tık: sil. Diğer kanat aynalanır."
                        : "Yazını yaz, tuvalde tıklayarak yerini seç.";
            GUI.Label(new Rect(70, 108, 560, 40), hint, UIKit.Small);
            DrawToolTabs(new Rect(640, 102, 330, 40));

            HandleCanvasInput();
            if (dirty) { RasterizeCanvas(); dirty = false; }
            GUI.DrawTexture(CanvasRect, canvasTex);
            DrawOutline();
            DrawInsertPreview();

            if (tool == Tool.Paint) DrawPaintTools(new Rect(70, 766, 900, 100));
            else if (tool == Tool.Text) DrawTextTools(new Rect(70, 766, 900, 100));
            else
            {
                // Hazır şablonlar
                float bx = 70, by = 770;
                GUI.Label(new Rect(bx, by, 300, 34), "Şablonlar", UIKit.Label);
                by += 38;
                if (GUI.Button(new Rect(bx, by, 168, 50), "Dengeli", UIKit.Button)) Apply(WingDesign.Default());
                if (GUI.Button(new Rect(bx + 178, by, 168, 50), "Süzülücü", UIKit.Button)) Apply(WingDesign.Glider());
                if (GUI.Button(new Rect(bx + 356, by, 168, 50), "Geniş", UIKit.Button)) Apply(WingDesign.Broad());
                if (GUI.Button(new Rect(bx + 534, by, 168, 50), "Zırhlı", UIKit.Button)) Apply(WingDesign.Armored());
                // (Emir) Sıfırla: tezgâh açıldığındaki kanada döner (şekil, malzeme, boya, yazı)
                if (GUI.Button(new Rect(bx + 722, by, 168, 50), "SIFIRLA", UIKit.Button) && openedWith != null)
                {
                    design = openedWith.Clone();
                    Recompute();
                }
            }

            DrawMaterials(new Rect(70, 880, 900, 150));
            DrawStatsPanel(new Rect(1030, 40, 520, 1000));
            DrawCraftsman(new Rect(1580, 40, 310, 230));
        }

        static void DrawCraftsman(Rect r)
        {
            var usta = Survival.CraftsmanKiwi.Current;
            if (usta == null) return;
            UIKit.PanelBox(r);
            UIKit.Rect(new Rect(r.x, r.y, 6, r.height), new Color(0.78f, 0.07f, 0.06f));
            GUI.Label(new Rect(r.x + 20, r.y + 12, r.width - 30, 34), "USTA KIWI", UIKit.Label);
            var st = new GUIStyle(UIKit.Small) { fontStyle = FontStyle.Italic };
            st.normal.textColor = UIKit.Text;
            GUI.Label(new Rect(r.x + 20, r.y + 112, r.width - 34, r.height - 120), "“" + usta.Line + "”", st);
            // (Emir) sözle ilgili emojiler, sözün üstünde
            Survival.EmojiStrip.Draw(new Rect(r.x + 24, r.y + 52, r.width - 48, 48), usta.LineEmojis, 40f, Time.unscaledTime - usta.LineTime);
        }

        void Apply(WingDesign d)
        {
            // Şablon sadece şekli ve malzemeyi değiştirir; boya ve yazı kalır (Emir)
            d.paint = design.paint; d.text = design.text; d.textColor = design.textColor;
            d.textPos = design.textPos; d.textSize = design.textSize; d.textOutline = design.textOutline;
            design = d;
            Recompute();
        }

        // ------------------------------------------------------------------ Boya / yazı araçları (Emir)
        enum Tool { Shape, Paint, Text }
        Tool tool = Tool.Shape;
        int paletteIndex;
        byte paintCode = 1;
        int brushSize = 1;
        bool painting;
        bool textFocused;
        static GUIStyle s_tab, s_tabOn, s_field;

        void DrawToolTabs(Rect r)
        {
            if (s_tab == null)
            {
                s_tab = new GUIStyle(UIKit.Button) { fontSize = 20 };
                s_tabOn = new GUIStyle(s_tab);
                s_tabOn.normal.textColor = new Color(0.78f, 0.07f, 0.06f);
                s_tabOn.hover.textColor = s_tabOn.normal.textColor;
                s_field = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
            }
            float w = (r.width - 12f) / 3f;
            if (GUI.Button(new Rect(r.x, r.y, w, r.height), "ŞEKİL", tool == Tool.Shape ? s_tabOn : s_tab)) SetTool(Tool.Shape);
            if (GUI.Button(new Rect(r.x + w + 6, r.y, w, r.height), "BOYA", tool == Tool.Paint ? s_tabOn : s_tab)) SetTool(Tool.Paint);
            if (GUI.Button(new Rect(r.x + 2 * (w + 6), r.y, w, r.height), "YAZI", tool == Tool.Text ? s_tabOn : s_tab)) SetTool(Tool.Text);
        }

        /// <summary>Bir sonraki adıma geçer; son adımda (Yazı) kanadı yapar ve takar.</summary>
        void Advance()
        {
            if (tool == Tool.Shape) SetTool(Tool.Paint);
            else if (tool == Tool.Paint) SetTool(Tool.Text);
            else Equip();
        }

        void SetTool(Tool t) { tool = t; dragIndex = -1; painting = false; textFocused = false; GUI.FocusControl(null); }

        /// <summary>Kalıp seçici + renk kutucukları. Seçilen kodu döner.</summary>
        byte PaletteRow(float x, float y, byte selected, bool withEraser)
        {
            var pals = WingPaint.Palettes;
            paletteIndex = Mathf.Clamp(paletteIndex, 0, pals.Count - 1);
            if (GUI.Button(new Rect(x, y, 36, 40), "<", s_tab)) paletteIndex = (paletteIndex + pals.Count - 1) % pals.Count;
            GUI.Label(new Rect(x + 40, y, 170, 40), pals[paletteIndex].name, UIKit.Center);
            if (GUI.Button(new Rect(x + 214, y, 36, 40), ">", s_tab)) paletteIndex = (paletteIndex + 1) % pals.Count;

            var p = pals[paletteIndex];
            float cx = x + 270;
            for (int i = 0; i < p.count; i++)
            {
                byte code = (byte)(p.start + i + 1);
                var cr = new Rect(cx + i * 52, y, 44, 40);
                UIKit.Rect(new Rect(cr.x - 3, cr.y - 3, cr.width + 6, cr.height + 6), selected == code ? Color.white : new Color(0, 0, 0, 0.6f));
                UIKit.Rect(cr, WingPaint.ColorOf(code));
                if (GUI.Button(cr, GUIContent.none, GUIStyle.none)) selected = code;
            }
            if (withEraser)
            {
                var er = new Rect(cx + p.count * 52 + 8, y, 90, 40);
                if (GUI.Button(er, "SİLGİ", selected == 0 ? s_tabOn : s_tab)) selected = 0;
            }
            return selected;
        }

        void DrawPaintTools(Rect r)
        {
            paintCode = PaletteRow(r.x, r.y, paintCode, true);
            float y = r.y + 52;
            GUI.Label(new Rect(r.x, y, 90, 40), "Fırça", UIKit.Label);
            int[] sizes = { 0, 1, 2, 4 };
            string[] names = { "İnce", "Orta", "Kalın", "Dev" };
            for (int i = 0; i < sizes.Length; i++)
                if (GUI.Button(new Rect(r.x + 90 + i * 92, y, 86, 42), names[i], brushSize == sizes[i] ? s_tabOn : s_tab)) brushSize = sizes[i];
            float bx = r.x + 470;
            if (GUI.Button(new Rect(bx, y, 130, 42), "Kova", s_tab)) { WingPaint.Fill(design, paintCode); Recompute(); }
            if (GUI.Button(new Rect(bx + 138, y, 130, 42), "Şerit", s_tab))
            {
                // Seçili renk + aynı kalıbın bir sonraki rengi
                var p = WingPaint.Palettes[paletteIndex];
                byte other = (byte)(p.start + 1 + ((Mathf.Max(0, paintCode - 1 - p.start) + 1) % p.count));
                WingPaint.Stripes(design, paintCode == 0 ? (byte)(p.start + 1) : paintCode, other, 6);
                Recompute();
            }
            if (GUI.Button(new Rect(bx + 276, y, 154, 42), "Temizle", s_tab)) { WingPaint.Fill(design, 0); Recompute(); }
        }

        void DrawTextTools(Rect r)
        {
            GUI.SetNextControlName("wingText");
            string before = design.text ?? "";
            string typed = GUI.TextField(new Rect(r.x, r.y, 330, 44), before, WingPaint.MaxTextLength, s_field);
            textFocused = GUI.GetNameOfFocusedControl() == "wingText";
            if (typed != before)
            {
                var sb = new System.Text.StringBuilder();
                foreach (char c in typed) if (WingPaint.Supported(c)) sb.Append(c);
                design.text = WingPaint.Upper(sb.ToString());
                Recompute();
            }
            for (int i = 1; i <= 3; i++)
                if (GUI.Button(new Rect(r.x + 340 + (i - 1) * 70, r.y, 64, 44), i + "x", design.textSize == i ? s_tabOn : s_tab)) { design.textSize = i; Recompute(); }
            if (GUI.Button(new Rect(r.x + 560, r.y, 170, 44), design.textOutline ? "Çerçeve: AÇIK" : "Çerçeve: KAPALI", s_tab)) { design.textOutline = !design.textOutline; Recompute(); }
            if (GUI.Button(new Rect(r.x + 740, r.y, 160, 44), "Yazıyı sil", s_tab)) { design.text = ""; Recompute(); }

            byte col = PaletteRow(r.x, r.y + 54, design.textColor, false);
            if (col != design.textColor && col != 0) { design.textColor = col; Recompute(); }
        }

        bool HandlePaintInput(Event e)
        {
            bool inCanvas = CanvasRect.Contains(e.mousePosition);
            if (tool == Tool.Text)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && inCanvas)
                {
                    Vector2 w = CanvasToWorld(e.mousePosition);
                    var cell = WingPaint.WorldToCell(new Vector2(Mathf.Max(0f, w.x), w.y));
                    design.textPos = new Vector2((cell.x + 0.5f) / WingPaint.GW, (cell.y + 0.5f) / WingPaint.GH);
                    GUI.FocusControl(null);
                    Recompute();
                    e.Use();
                }
                return true;
            }
            if (tool != Tool.Paint) return false;
            if (e.type == EventType.MouseDown && inCanvas && (e.button == 0 || e.button == 1)) painting = true;
            if (e.type == EventType.MouseUp) { painting = false; return true; }
            if (painting && inCanvas && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                Vector2 w = CanvasToWorld(e.mousePosition);
                if (w.x >= 0f)
                {
                    WingPaint.Brush(design, WingPaint.WorldToCell(w), brushSize, e.button == 1 ? (byte)0 : paintCode);
                    Recompute();
                }
                e.Use();
            }
            return true;
        }

        void DrawMaterials(Rect r)
        {
            GUI.Label(new Rect(r.x, r.y, 400, 34), "Materyal oranı", UIKit.Label);
            float y = r.y + 40;
            float w = design.wood, m = design.metal, f = design.fabric;
            float nw = Slider(new Rect(r.x, y, r.width, 32), "Odun", w, WingMaterials.Wood);
            float nm = Slider(new Rect(r.x, y + 36, r.width, 32), "Metal", m, WingMaterials.Metal);
            float nf = Slider(new Rect(r.x, y + 72, r.width, 32), "Kumaş", f, WingMaterials.Fabric);

            if (!Mathf.Approximately(nw, w)) Rebalance(ref design.wood, ref design.metal, ref design.fabric, nw);
            else if (!Mathf.Approximately(nm, m)) Rebalance(ref design.metal, ref design.wood, ref design.fabric, nm);
            else if (!Mathf.Approximately(nf, f)) Rebalance(ref design.fabric, ref design.wood, ref design.metal, nf);
            else return;
            Recompute();
        }

        float Slider(Rect r, string name, float v, Color c)
        {
            UIKit.Rect(new Rect(r.x, r.y + 6, 20, 20), c);
            GUI.Label(new Rect(r.x + 30, r.y, 130, r.height), name, UIKit.Label);
            GUI.Label(new Rect(r.x + r.width - 80, r.y, 80, r.height), Mathf.RoundToInt(v * 100) + "%", UIKit.Label);
            return GUI.HorizontalSlider(new Rect(r.x + 170, r.y + 10, r.width - 270, r.height), v, 0f, 1f);
        }

        /// <summary>Bir slider değişince diğer ikisi oranlarını koruyarak kalan payı paylaşır.</summary>
        static void Rebalance(ref float changed, ref float a, ref float b, float newValue)
        {
            changed = Mathf.Clamp01(newValue);
            float rest = 1f - changed;
            float sum = a + b;
            if (sum < 0.0001f) { a = b = rest * 0.5f; return; }
            a = rest * a / sum;
            b = rest * b / sum;
        }

        void DrawStatsPanel(Rect r)
        {
            UIKit.PanelBox(r);
            float x = r.x + 30, y = r.y + 20, w = r.width - 60;
            UIKit.Shadowed(new Rect(x, y, w, 50), "Uçuş statları", UIKit.Title);
            y += 70;

            Color bar = new Color(0.92f, 0.92f, 0.92f);
            StatRow(ref y, x, w, "Lift", stats.lift, bar);
            StatRow(ref y, x, w, "Speed", stats.speed, bar);
            StatRow(ref y, x, w, "Durability", stats.durability, bar);
            StatRow(ref y, x, w, "Agility", stats.agility, bar);
            StatRow(ref y, x, w, "Weight", stats.weight, new Color(0.55f, 0.55f, 0.55f));
            StatRow(ref y, x, w, "Glide Efficiency", stats.glide, bar);

            // Malzeme dengesi (Emir): biri artarken diğeri azalır
            y += 6;
            GUI.Label(new Rect(x, y, w, 30), "MALZEME DENGESİ", UIKit.Small);
            y += 32;
            Color warm = new Color(1f, 0.82f, 0.4f);
            StatRow(ref y, x, w, "İvme (itki)", stats.accel01, warm);
            StatRow(ref y, x, w, "Enerji dayanımı", stats.stamina01, warm);
            StatRow(ref y, x, w, "Havada asılı kalma", stats.float01, warm);
            StatRow(ref y, x, w, "Kaya dayanımı", stats.toughness01, warm);

            y += 10;
            Num(ref y, x, w, "Kanat alanı (2 kanat)", stats.area.ToString("0.00") + " m²");
            Num(ref y, x, w, "Toplam kütle", stats.totalMass.ToString("0.0") + " kg");
            Num(ref y, x, w, "Dayanıklılık", Mathf.RoundToInt(stats.maxHP) + " HP");

            y += 30;
            if (!valid)
            {
                var old = UIKit.Label.normal.textColor;
                UIKit.Label.normal.textColor = UIKit.Warning;
                GUI.Label(new Rect(x, y, w, 40), "! " + invalidReason, UIKit.Label);
                UIKit.Label.normal.textColor = old;
            }
            // Maliyet ve envanter
            bool afford = Affordable(out int cw, out int cm, out int cf);
            var inv = Survival.Inventory.Instance;
            y = r.y + 680;
            GUI.Label(new Rect(x, y, w, 32), "Malzeme  (gereken / sende)", UIKit.Label);
            y += 38;
            CostRow(ref y, x, w, "Odun", cw, inv != null ? inv.Get(Survival.Resource.Wood) : 99);
            CostRow(ref y, x, w, "Metal", cm, inv != null ? inv.Get(Survival.Resource.Metal) : 99);
            CostRow(ref y, x, w, "Kumaş", cf, inv != null ? inv.Get(Survival.Resource.Fabric) : 99);

            y = r.yMax - 150;
            // (Emir) Adım adım: Şekil → Boya → Yazı → Tak. Boyama ve yazı aşaması atlanmasın.
            bool last = tool == Tool.Text;
            GUI.enabled = valid && (!last || afford);
            string label = !last ? (tool == Tool.Shape ? "İLERİ: Boya  →  (Enter)" : "İLERİ: Yazı  →  (Enter)")
                         : afford ? "YAP VE TAK  (Enter)" : "MALZEME YETERSİZ";
            if (GUI.Button(new Rect(x, y, w, 64), label, UIKit.Button)) Advance();
            GUI.enabled = true;
            if (GUI.Button(new Rect(x, y + 76, w, 50), "Vazgeç  (Esc)", UIKit.Button)) { Close(); onCancel?.Invoke(); }
        }

        static void CostRow(ref float y, float x, float w, string name, int need, int have)
        {
            bool ok = have >= need;
            // (Emir) Yetmeyen malzeme belirgin kırmızı: satırın arkası da hafif kızarır
            var red = new Color(1f, 0.25f, 0.22f);
            if (!ok) UIKit.Rect(new Rect(x - 6, y, w + 12, 28), new Color(0.85f, 0.1f, 0.08f, 0.22f));
            var st = new GUIStyle(UIKit.Small);
            st.normal.textColor = ok ? UIKit.Text : red;
            GUI.Label(new Rect(x, y, w, 30), name, st);
            var right = new GUIStyle(st) { alignment = TextAnchor.UpperRight, fontStyle = ok ? FontStyle.Normal : FontStyle.Bold };
            GUI.Label(new Rect(x, y, w, 30), need == 0 ? "—" : $"{need} / {have}{(ok ? "" : "  !")}", right);
            y += 30;
        }

        static void StatRow(ref float y, float x, float w, string name, float v, Color c)
        {
            GUI.Label(new Rect(x, y, 260, 32), name, UIKit.Label);
            UIKit.Bar(new Rect(x + 230, y + 8, w - 230, 18), v, c);
            y += 44;
        }

        static void Num(ref float y, float x, float w, string name, string val)
        {
            GUI.Label(new Rect(x, y, w, 30), name, UIKit.Small);
            var st = new GUIStyle(UIKit.Small) { alignment = TextAnchor.UpperRight };
            st.normal.textColor = UIKit.Text;
            GUI.Label(new Rect(x, y, w, 30), val, st);
            y += 32;
        }

        // ------------------------------------------------------------------ Canvas
        static Vector2 WorldToCanvas(Vector2 w)
        {
            return new Vector2(
                CanvasRect.x + (w.x - XMin) / (XMax - XMin) * CanvasRect.width,
                CanvasRect.y + (1f - (w.y - YMin) / (YMax - YMin)) * CanvasRect.height);
        }

        static Vector2 CanvasToWorld(Vector2 g)
        {
            return new Vector2(
                XMin + (g.x - CanvasRect.x) / CanvasRect.width * (XMax - XMin),
                YMin + (1f - (g.y - CanvasRect.y) / CanvasRect.height) * (YMax - YMin));
        }

        const int MinPoints = 3, MaxPoints = 16;

        static Vector2 ClampToCanvasWorld(Vector2 w) => new Vector2(
            Mathf.Clamp(w.x, 0.05f, WingDesign.MaxSpan), Mathf.Clamp(w.y, -WingDesign.MaxChord, WingDesign.MaxChord));

        /// <summary>Fareye en yakın kanat kenarı (gövdedeki kapanış kenarı hariç): points'e eklenecek sıra, yoksa -1.</summary>
        int EdgeAt(Vector2 mouse, float maxDist) => EdgeAt(mouse, maxDist, out _);

        int EdgeAt(Vector2 mouse, float maxDist, out Vector2 onEdge)
        {
            var poly = design.GetPolygon(); // [kök ön, noktalar..., kök arka]
            int best = -1;
            float bestD = maxDist;
            onEdge = mouse;
            for (int i = 0; i < poly.Length - 1; i++)
            {
                Vector2 a = WorldToCanvas(poly[i]), b = WorldToCanvas(poly[i + 1]);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(mouse - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                Vector2 p = a + ab * t;
                float d = Vector2.Distance(mouse, p);
                if (d < bestD) { bestD = d; best = i; onEdge = p; } // poly[i]..poly[i+1] arası = points[i] konumuna ekle
            }
            return best;
        }

        /// <summary>(Emir) Fare bir kenarın üstündeyken eklenecek noktanın önizlemesi.</summary>
        void DrawInsertPreview()
        {
            if (tool != Tool.Shape || dragIndex >= 0 || design.points.Length >= MaxPoints) return;
            Vector2 mouse = Event.current.mousePosition;
            if (!CanvasRect.Contains(mouse)) return;
            // Var olan bir noktanın üstündeyse ekleme değil sürükleme olur: önizleme yok
            foreach (var pt in design.points)
                if (Vector2.Distance(WorldToCanvas(pt), mouse) < 26f) return;
            if (EdgeAt(mouse, 14f, out Vector2 p) < 0) return;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
            const float s = 12f;
            UIKit.Rect(new Rect(p.x - s * 0.5f - 2, p.y - s * 0.5f - 2, s + 4, s + 4), new Color(0f, 0f, 0f, 0.7f * pulse));
            UIKit.Rect(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), new Color(1f, 1f, 1f, 0.6f * pulse + 0.2f));
        }

        void HandleCanvasInput()
        {
            Event e = Event.current;
            if (HandlePaintInput(e)) return; // boya/yazı modunda noktalar sürüklenmez
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                float best = 26f;
                dragIndex = -1;
                for (int i = 0; i < design.points.Length; i++)
                {
                    float d = Vector2.Distance(WorldToCanvas(design.points[i]), e.mousePosition);
                    if (d < best) { best = d; dragIndex = i; }
                }
                // (Emir) Noktaya değil de iki nokta arasındaki kenara tıklandıysa oraya yeni nokta ekle ve hemen sürükle
                if (dragIndex < 0 && design.points.Length < MaxPoints)
                {
                    int edge = EdgeAt(e.mousePosition, 14f, out Vector2 onEdge);
                    if (edge >= 0)
                    {
                        Vector2 w = ClampToCanvasWorld(CanvasToWorld(onEdge)); // önizlemedeki noktanın tam yeri
                        var list = new System.Collections.Generic.List<Vector2>(design.points);
                        list.Insert(edge, w);
                        design.points = list.ToArray();
                        dragIndex = edge;
                        Recompute();
                    }
                }
                if (dragIndex >= 0) e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 1)
            {
                // Sağ tık: noktayı sil (en az MinPoints kalır)
                if (design.points.Length > MinPoints)
                    for (int i = 0; i < design.points.Length; i++)
                        if (Vector2.Distance(WorldToCanvas(design.points[i]), e.mousePosition) < 20f)
                        {
                            var list = new System.Collections.Generic.List<Vector2>(design.points);
                            list.RemoveAt(i);
                            design.points = list.ToArray();
                            Recompute();
                            e.Use();
                            break;
                        }
            }
            else if (e.type == EventType.MouseDrag && dragIndex >= 0)
            {
                Vector2 w = CanvasToWorld(e.mousePosition);
                w.x = Mathf.Clamp(w.x, 0.05f, WingDesign.MaxSpan);
                w.y = Mathf.Clamp(w.y, -WingDesign.MaxChord, WingDesign.MaxChord);
                design.points[dragIndex] = w;
                Recompute();
                e.Use();
            }
            else if (e.type == EventType.MouseUp && dragIndex >= 0)
            {
                dragIndex = -1;
                e.Use();
            }
        }

        void DrawOutline()
        {
            var poly = design.GetPolygon();
            Color lc = valid ? UIKit.Accent : UIKit.Warning;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = WorldToCanvas(poly[i]), b = WorldToCanvas(poly[(i + 1) % poly.Length]);
                UIKit.Line(a, b, lc, 3f);
            }
            for (int i = 0; i < poly.Length; i++)
            {
                bool fixedPt = i == 0 || i == poly.Length - 1;
                Vector2 c = WorldToCanvas(poly[i]);
                float s = fixedPt ? 12f : 22f;
                UIKit.Rect(new Rect(c.x - s * 0.5f - 2, c.y - s * 0.5f - 2, s + 4, s + 4), Color.black);
                UIKit.Rect(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s),
                    fixedPt ? UIKit.Muted : (dragIndex == i - 1 ? new Color(0.78f, 0.07f, 0.06f) : Color.white));
            }
        }

        void RasterizeCanvas()
        {
            if (canvasTex == null)
            {
                canvasTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                pixels = new Color32[TexW * TexH];
            }

            var poly = design.GetPolygon();
            Color fill = design.BlendedColor();
            Color bg = new Color(0.08f, 0.08f, 0.08f);
            Color grid = new Color(0.15f, 0.15f, 0.15f);
            Color gridMajor = new Color(0.26f, 0.26f, 0.26f);
            Color body = new Color(0.78f, 0.07f, 0.06f); // kiwi: oyundaki tek renk

            var textMap = WingPaint.TextMap(design);
            float dx = (XMax - XMin) / TexW, dy = (YMax - YMin) / TexH;
            for (int py = 0; py < TexH; py++)
            {
                float wy = YMin + (py + 0.5f) * dy;
                for (int px = 0; px < TexW; px++)
                {
                    float wx = XMin + (px + 0.5f) * dx;
                    Color c = bg;
                    float gx = Mathf.Abs(wx / 0.1f - Mathf.Round(wx / 0.1f));
                    float gy = Mathf.Abs(wy / 0.1f - Mathf.Round(wy / 0.1f));
                    if (gx < 0.06f || gy < 0.06f) c = grid;
                    float mx = Mathf.Abs(wx / 0.5f - Mathf.Round(wx / 0.5f));
                    if (mx < 0.015f || Mathf.Abs(wy) < dy * 0.6f) c = gridMajor;

                    // Gövde silueti
                    float bx = wx + 0.26f;
                    if (bx * bx / (0.26f * 0.26f) + wy * wy / (0.36f * 0.36f) < 1f) c = body;

                    if (PolygonUtil.PointInPolygon(new Vector2(wx, wy), poly))
                    {
                        // Boya ve yazı (Emir): kanatta nasıl görünecekse öyle
                        Color f = fill;
                        if (wx >= 0f)
                        {
                            var cell = WingPaint.WorldToCell(new Vector2(wx, wy));
                            int tc = textMap != null && textMap.TryGetValue(cell.y * WingPaint.GW + cell.x, out int tv) ? tv : -1;
                            if (tc == -2) f = WingPaint.OutlineFor(WingPaint.ColorOf(design.textColor));
                            else if (tc >= 0) f = WingPaint.ColorOf(tc);
                            else if (design.paint != null && design.paint.Length == WingPaint.GW * WingPaint.GH)
                            {
                                int code = design.paint[cell.y * WingPaint.GW + cell.x];
                                if (code > 0) f = WingPaint.ColorOf(code);
                            }
                        }
                        c = Color.Lerp(c, f, valid ? 0.95f : 0.5f);
                    }

                    pixels[py * TexW + px] = c;
                }
            }
            canvasTex.SetPixels32(pixels);
            canvasTex.Apply(false);
        }
    }
}
