using UnityEngine;

namespace Antjam.UI
{
    /// <summary>
    /// Prototip için ortak IMGUI yardımcıları. Her şey 1920x1080 referans çözünürlükte çizilir ve ölçeklenir.
    /// UI sorumlusu ileride bunu uGUI / UI Toolkit ile değiştirebilir.
    /// </summary>
    public static class UIKit
    {
        public const float RefW = 1920f, RefH = 1080f;

        // Sanat yönü: arayüz tamamen siyah-beyaz. Kırmızı sadece kiwiye ait.
        public static readonly Color Accent = new Color(0.96f, 0.96f, 0.96f);
        public static readonly Color Panel = new Color(0.03f, 0.03f, 0.03f, 0.8f);
        public static readonly Color Text = new Color(0.95f, 0.95f, 0.95f);
        public static readonly Color Muted = new Color(0.6f, 0.6f, 0.6f);
        public static readonly Color Warning = new Color(0.45f, 0.45f, 0.45f);

        static Texture2D white;
        public static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                    white.SetPixel(0, 0, Color.white);
                    white.Apply();
                }
                return white;
            }
        }

        static GUIStyle label, title, huge, button, small, center;
        public static GUIStyle Label => label;
        public static GUIStyle Title => title;
        public static GUIStyle Huge => huge;
        public static GUIStyle Button => button;
        public static GUIStyle Small => small;
        public static GUIStyle Center => center;

        /// <summary>OnGUI başında çağır: stilleri hazırlar ve ölçek matrisini kurar. Ölçek değerini döner.</summary>
        public static float Begin()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true };
                label.normal.textColor = Text;
                small = new GUIStyle(label) { fontSize = 19 };
                small.normal.textColor = Muted;
                title = new GUIStyle(label) { fontSize = 40, fontStyle = FontStyle.Bold };
                huge = new GUIStyle(label) { fontSize = 88, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
                button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
                button.normal.textColor = Text;
                button.hover.textColor = Accent;
            }
            float s = Mathf.Min(Screen.width / RefW, Screen.height / RefH);
            float ox = (Screen.width - RefW * s) * 0.5f;
            float oy = (Screen.height - RefH * s) * 0.5f;
            GUI.matrix = Matrix4x4.TRS(new Vector3(ox, oy, 0), Quaternion.identity, new Vector3(s, s, 1));
            return s;
        }

        public static void Rect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c * old; // dıştaki solma (alpha) korunur
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }

        public static void PanelBox(Rect r) => Rect(r, Panel);

        /// <summary>Kiwi kırmızısı: arayüzde sadece "sen" ve önemli anlar için.</summary>
        public static readonly Color KiwiRed = new Color(0.9f, 0.1f, 0.08f);

        /// <summary>Köşeleri yuvarlatılmış dolu dikdörtgen.</summary>
        public static void Round(Rect r, Color c, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            // Renkli DrawTexture GUI.color'ı yok sayar; solma efektleri için elle çarp
            GUI.DrawTexture(r, White, ScaleMode.StretchToFill, true, 0f, c * GUI.color, 0f, radius);
        }

        /// <summary>Yuvarlatılmış çerçeve (halka).</summary>
        public static void RoundFrame(Rect r, Color c, float radius, float width)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, White, ScaleMode.StretchToFill, true, 0f, c * GUI.color, width, radius);
        }

        public static void Circle(Vector2 center, float radius, Color c)
            => Round(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), c, radius);

        public static void Ring(Vector2 center, float radius, Color c, float width)
            => RoundFrame(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), c, radius, width);

        /// <summary>Gölgeli yazı, renk ve boyut verilerek (stil kopyalanmadan geçici değiştirilir).</summary>
        public static void Print(Rect r, string text, GUIStyle style, Color color, bool shadow = true)
        {
            var c = style.normal.textColor;
            if (shadow)
            {
                style.normal.textColor = new Color(0, 0, 0, 0.75f * color.a);
                GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), text, style);
            }
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = c;
        }

        /// <summary>Klavye tuşu görünümü (beyaz tuş, siyah harf). fill: alttan dolan kırmızı (basılı tutma).</summary>
        public static void KeyCap(Rect r, string key, float fill = 0f)
        {
            Round(new Rect(r.x, r.y + 5, r.width, r.height), new Color(0, 0, 0, 0.55f), 10);
            Round(r, new Color(0.95f, 0.95f, 0.95f), 10);
            if (fill > 0f)
            {
                float h = r.height * Mathf.Clamp01(fill);
                Round(new Rect(r.x, r.yMax - h, r.width, h), KiwiRed, 10);
            }
            var st = keyStyle ?? (keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
            st.fontSize = Mathf.RoundToInt(r.height * (key.Length > 2 ? 0.36f : 0.5f));
            st.normal.textColor = fill > 0.5f ? Color.white : new Color(0.08f, 0.08f, 0.08f);
            GUI.Label(r, key, st);
        }
        static GUIStyle keyStyle;

        public static void Line(Vector2 a, Vector2 b, Color c, float width)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var m = GUI.matrix;
            RotateAround(ang, a);
            Rect(new Rect(a.x, a.y - width * 0.5f, len, width), c);
            GUI.matrix = m;
        }

        /// <summary>
        /// GUIUtility.RotateAroundPivot dönme merkezini ölçeklenmemiş ekran pikseli olarak bekler; biz 1920x1080 referans
        /// koordinatında çiziyoruz. Merkezi mevcut GUI matrisiyle ekrana çevirip döndürür (ekran 1920 değilse kayma olmasın).
        /// </summary>
        public static void RotateAround(float angle, Vector2 pivot)
            => GUIUtility.RotateAroundPivot(angle, GUI.matrix.MultiplyPoint3x4(pivot));

        public static void Bar(Rect r, float value01, Color fill)
        {
            Rect(r, new Color(1, 1, 1, 0.08f));
            Rect(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value01), r.height), fill);
        }

        public static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }

        /// <summary>Dünya noktasını referans GUI koordinatına çevirir (ekran dışındaysa false).</summary>
        public static bool WorldToGUI(Camera cam, Vector3 world, out Vector2 gui)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            float s = Mathf.Min(Screen.width / RefW, Screen.height / RefH);
            float ox = (Screen.width - RefW * s) * 0.5f;
            float oy = (Screen.height - RefH * s) * 0.5f;
            gui = new Vector2((sp.x - ox) / s, (Screen.height - sp.y - oy) / s);
            return sp.z > 0;
        }
    }
}
