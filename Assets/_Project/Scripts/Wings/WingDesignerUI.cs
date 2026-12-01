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
            onEquip = equip; onCancel = cancel; onPreview = preview;
            IsOpen = true;
            dirty = true;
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
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); onCancel?.Invoke(); }
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && valid) Equip();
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
            GUI.Label(new Rect(70, 108, 900, 40), "Noktaları sürükle. Diğer kanat otomatik aynalanır. Sol taraf = gövde, yukarı = ileri.", UIKit.Small);

            HandleCanvasInput();
            if (dirty) { RasterizeCanvas(); dirty = false; }
            GUI.DrawTexture(CanvasRect, canvasTex);
            DrawOutline();

            // Hazır şablonlar
            float bx = 70, by = 770;
            GUI.Label(new Rect(bx, by, 300, 34), "Şablonlar", UIKit.Label);
            by += 38;
            if (GUI.Button(new Rect(bx, by, 210, 50), "Dengeli", UIKit.Button)) Apply(WingDesign.Default());
            if (GUI.Button(new Rect(bx + 225, by, 210, 50), "Süzülücü", UIKit.Button)) Apply(WingDesign.Glider());
            if (GUI.Button(new Rect(bx + 450, by, 210, 50), "Geniş", UIKit.Button)) Apply(WingDesign.Broad());
            if (GUI.Button(new Rect(bx + 675, by, 210, 50), "Zırhlı", UIKit.Button)) Apply(WingDesign.Armored());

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
            GUI.Label(new Rect(r.x + 20, r.y + 52, r.width - 34, r.height - 60), "“" + usta.Line + "”", st);
        }

        void Apply(WingDesign d)
        {
            design = d;
            Recompute();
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

            y += 20;
            Num(ref y, x, w, "Kanat alanı (2 kanat)", stats.area.ToString("0.00") + " m²");
            Num(ref y, x, w, "Açıklık", stats.span.ToString("0.00") + " m");
            Num(ref y, x, w, "En-boy oranı", stats.aspectRatio.ToString("0.0"));
            Num(ref y, x, w, "Toplam kütle", stats.totalMass.ToString("0.0") + " kg");
            Num(ref y, x, w, "Dayanıklılık", Mathf.RoundToInt(stats.maxHP) + " HP");
            Num(ref y, x, w, "Maks. süzülme (L/D)", stats.liftToDragMax.ToString("0.0"));
            Num(ref y, x, w, "İdeal süzülme hızı", stats.bestGlideSpeed.ToString("0.0") + " m/s");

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
            GUI.enabled = valid && afford;
            if (GUI.Button(new Rect(x, y, w, 64), afford ? "YAP VE TAK  (Enter)" : "MALZEME YETERSİZ", UIKit.Button)) Equip();
            GUI.enabled = true;
            if (GUI.Button(new Rect(x, y + 76, w, 50), "Vazgeç  (Esc)", UIKit.Button)) { Close(); onCancel?.Invoke(); }
        }

        static void CostRow(ref float y, float x, float w, string name, int need, int have)
        {
            bool ok = have >= need;
            var st = new GUIStyle(UIKit.Small);
            st.normal.textColor = ok ? UIKit.Text : UIKit.Warning;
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

        void HandleCanvasInput()
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                float best = 26f;
                dragIndex = -1;
                for (int i = 0; i < design.points.Length; i++)
                {
                    float d = Vector2.Distance(WorldToCanvas(design.points[i]), e.mousePosition);
                    if (d < best) { best = d; dragIndex = i; }
                }
                if (dragIndex >= 0) e.Use();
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
                        c = Color.Lerp(c, fill, valid ? 0.9f : 0.5f);

                    pixels[py * TexW + px] = c;
                }
            }
            canvasTex.SetPixels32(pixels);
            canvasTex.Apply(false);
        }
    }
}
