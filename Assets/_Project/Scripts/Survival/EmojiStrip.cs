using System.Collections.Generic;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// (Emir) Konuşmaların üstünde, arada boşluk bırakarak serbestçe dağılmış emojiler (baloncuk yok).
    /// Adlar EmoteSystem'in emojileri (Resources/Antjam/Emoji/emoji_*) ya da malzeme ikonları: "wood", "metal", "fabric"
    /// (Resources/Antjam/UI/icon_*). IMGUI içinde çağrılır.
    /// </summary>
    public static class EmojiStrip
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        static Texture2D Tex(string id)
        {
            if (cache.TryGetValue(id, out var t) && t != null) return t;
            string path = id == "wood" ? "Antjam/UI/icon_wood" : id == "metal" ? "Antjam/UI/icon_metal" : id == "fabric" ? "Antjam/UI/icon_fabric"
                        : "Antjam/Emoji/emoji_" + id;
            cache[id] = t = Resources.Load<Texture2D>(path);
            return t;
        }

        // Her sıra için hafif farklı eğim ve yükseklik: elle serpiştirilmiş gibi dursun
        static readonly float[] Tilt = { -9f, 7f, -4f, 10f };
        static readonly float[] Lift = { 0f, -10f, -4f, -12f };

        /// <summary>
        /// Emojileri 'area' içinde eşit aralıklarla dağıtır (alt kenarı konuşmanın biraz üstünde olmalı).
        /// age: söz başlayalı geçen süre (sırayla zıplayarak belirir).
        /// </summary>
        public static void Draw(Rect area, string[] ids, float size, float age)
        {
            if (ids == null || ids.Length == 0) return;
            int n = ids.Length;
            var oldM = GUI.matrix;
            var oldC = GUI.color;
            for (int k = 0; k < n; k++)
            {
                float ek = Mathf.Clamp01((age - k * 0.1f) / 0.3f);
                if (ek <= 0f) continue;
                float pop = Mathf.SmoothStep(0.4f, 1f, ek) + Mathf.Sin(ek * Mathf.PI) * 0.15f;
                float s = size * pop;
                float bob = Mathf.Sin(age * 2.2f + k * 1.7f) * 3f;
                var c = new Vector2(area.x + area.width * (k + 0.5f) / n, area.yMax - size * 0.5f + Lift[k % Lift.Length] + bob);
                var cell = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);

                GUI.matrix = oldM;
                UIKit.RotateAround(Tilt[k % Tilt.Length], c);
                var t = Tex(ids[k]);
                if (t != null)
                {
                    // hafif gölge: her zeminde okunsun
                    GUI.color = new Color(0f, 0f, 0f, 0.35f * oldC.a);
                    GUI.DrawTexture(new Rect(cell.x + 3f, cell.y + 4f, cell.width, cell.height), t, ScaleMode.ScaleToFit, true);
                    GUI.color = oldC;
                    GUI.DrawTexture(cell, t, ScaleMode.ScaleToFit, true);
                }
                else if (ids[k] == "metal")
                {
                    // metal ikonu yok: parlak gri pul
                    UIKit.Circle(cell.center + new Vector2(3f, 4f), s * 0.4f, new Color(0f, 0f, 0f, 0.3f));
                    UIKit.Circle(cell.center, s * 0.4f, new Color(0.55f, 0.58f, 0.62f));
                    UIKit.Ring(cell.center, s * 0.4f, new Color(0.3f, 0.32f, 0.35f), 3f);
                    UIKit.Circle(cell.center + new Vector2(-s * 0.12f, -s * 0.12f), s * 0.1f, new Color(0.9f, 0.92f, 0.95f));
                }
            }
            GUI.matrix = oldM;
            GUI.color = oldC;
        }
    }
}
