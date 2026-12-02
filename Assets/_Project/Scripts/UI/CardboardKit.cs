using UnityEngine;

namespace Antjam.UI
{
    /// <summary>
    /// Karton/kâğıt temalı IMGUI parçaları (takas balonu, etkileşim ipucu): sarı-beyaz kraft tonları,
    /// lifli karton dokusu, kalın kahve kenar. Renkler çizimde verilir, doku gri tonludur.
    /// </summary>
    public static class CardboardKit
    {
        public static readonly Color Ink = new Color(0.29f, 0.18f, 0.09f);
        public static readonly Color InkSoft = new Color(0.29f, 0.18f, 0.09f, 0.65f);
        public static readonly Color Kraft = new Color(0.96f, 0.78f, 0.42f);
        public static readonly Color KraftDark = new Color(0.62f, 0.43f, 0.2f);
        public static readonly Color Paper = new Color(1f, 0.97f, 0.88f);
        public static readonly Color Yellow = new Color(1f, 0.83f, 0.3f);
        public static readonly Color Shadow = new Color(0.2f, 0.11f, 0.04f, 0.3f);

        /// <summary>Dokulu, köşesi yuvarlatılmış karton parçası (GUI.color'daki solma korunur).</summary>
        public static void Card(Rect r, Color c, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture, ScaleMode.StretchToFill, true, 0f, c * GUI.color, 0f, radius);
        }

        /// <summary>Karton tuş: krem yüz, kahve kenar, mürekkep harf; fill alttan sarı dolar (basılı tutma).</summary>
        public static void KeyCap(Rect r, string key, float fill = 0f)
        {
            Card(new Rect(r.x, r.y + 4f, r.width, r.height), KraftDark, 9f);
            Card(r, Paper, 9f);
            if (fill > 0f)
            {
                float h = r.height * Mathf.Clamp01(fill);
                Card(new Rect(r.x, r.yMax - h, r.width, h), Yellow, 9f);
            }
            UIKit.RoundFrame(r, KraftDark, 9f, 2.5f);
            var st = keyStyle ?? (keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
            st.fontSize = Mathf.RoundToInt(r.height * (key.Length > 2 ? 0.36f : 0.5f));
            UIKit.Print(r, key, st, Ink, false);
        }
        static GUIStyle keyStyle;

        static Texture2D tex;
        /// <summary>Gri tonlu karton/kâğıt dokusu (lif çizgileri + benekler).</summary>
        public static Texture2D Texture
        {
            get
            {
                if (tex != null) return tex;
                const int W = 256, H = 128;
                tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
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
                tex.SetPixels(px);
                tex.Apply(true);
                return tex;
            }
        }
    }
}
