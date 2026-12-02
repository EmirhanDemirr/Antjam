using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Wings
{
    /// <summary>
    /// (Emir) Kanat boyası ve yazısı. Kanadın üstünde GW×GH hücrelik bir boya ızgarası vardır (tek kanat; diğeri aynalanır).
    /// Hücre 0 = boyasız (malzeme rengi), 1.. = <see cref="Colors"/> içindeki renk + 1.
    /// Yazı ayrı tutulur (düzenlenebilsin) ve doku üretilirken 5×7 piksel fontla ızgaranın üstüne basılır.
    /// Sol kanadın dokusunda yazı aynalanır ki yukarıdan iki kanatta da düz okunsun.
    /// </summary>
    public static class WingPaint
    {
        public const int GW = 96, GH = 64;
        public const int MaxTextLength = 12;

        /// <summary>Kanatlar siyah-beyaz filtreden sonra çizilir: boyalar renkli kalır (kiwi kırmızısı gibi).</summary>
        public static bool KeepColorsInBW = true;

        public struct Palette
        {
            public string name;
            public int start, count; // Colors içindeki aralık
        }

        public static readonly List<Color> Colors = new List<Color>();
        public static readonly List<Palette> Palettes = new List<Palette>();

        static WingPaint()
        {
            Add("Kiwi", "C8120F", "1A1A1A", "F2F2F2", "F1E3C4", "7A5230", "F28C28");
            Add("Gün batımı", "FF5E5B", "FF9E4F", "FFD166", "C44569", "6A2C70", "2E1F47");
            Add("Okyanus", "05668D", "028090", "00A896", "02C39A", "BDE4F4", "0B132B");
            Add("Neon", "FF00A8", "00F0FF", "B4FF00", "FFE600", "8A2BE2", "101010");
            Add("Toprak", "6B4226", "A47148", "D9B48F", "556B2F", "8F9779", "3B3024");
            Add("Gri tonlar", "000000", "3A3A3A", "777777", "B0B0B0", "E6E6E6", "FFFFFF");
        }

        static void Add(string name, params string[] hex)
        {
            Palettes.Add(new Palette { name = name, start = Colors.Count, count = hex.Length });
            foreach (var h in hex) Colors.Add(ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.magenta);
        }

        public static Color ColorOf(int code) => code >= 1 && code <= Colors.Count ? Colors[code - 1] : Color.white;

        // ---------------- Izgara ↔ kanat koordinatı (metre) ----------------
        public static Vector2Int WorldToCell(Vector2 w) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt(w.x / WingDesign.MaxSpan * GW), 0, GW - 1),
            Mathf.Clamp(Mathf.FloorToInt((w.y + WingDesign.MaxChord) / (2f * WingDesign.MaxChord) * GH), 0, GH - 1));

        public static Vector2 CellToWorld(int x, int y) => new Vector2(
            (x + 0.5f) / GW * WingDesign.MaxSpan,
            (y + 0.5f) / GH * 2f * WingDesign.MaxChord - WingDesign.MaxChord);

        /// <summary>Kanat mesh'inin UV'si (WingMeshBuilder): ızgarayla birebir.</summary>
        public static Vector2 UV(Vector2 p) => new Vector2(Mathf.Abs(p.x) / WingDesign.MaxSpan, (p.y + WingDesign.MaxChord) / (2f * WingDesign.MaxChord));

        public static void Ensure(WingDesign d)
        {
            if (d.paint == null || d.paint.Length != GW * GH) d.paint = new byte[GW * GH];
        }

        /// <summary>Yuvarlak fırça. code 0 = silgi.</summary>
        public static void Brush(WingDesign d, Vector2Int c, int radius, byte code)
        {
            Ensure(d);
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    if (x * x + y * y > radius * radius + radius) continue;
                    int px = c.x + x, py = c.y + y;
                    if (px < 0 || py < 0 || px >= GW || py >= GH) continue;
                    d.paint[py * GW + px] = code;
                }
        }

        public static void Fill(WingDesign d, byte code)
        {
            Ensure(d);
            for (int i = 0; i < d.paint.Length; i++) d.paint[i] = code;
        }

        /// <summary>Kanadın ön kenarından arka kenarına şeritler (iki renk) — hızlı desen.</summary>
        public static void Stripes(WingDesign d, byte a, byte b, int width)
        {
            Ensure(d);
            for (int y = 0; y < GH; y++)
                for (int x = 0; x < GW; x++)
                    d.paint[y * GW + x] = ((x / Mathf.Max(1, width)) % 2 == 0) ? a : b;
        }

        // ---------------- Doku ----------------
        /// <summary>Kanadın dokusunu üretir. leftWing: yazı aynalanır.</summary>
        public static Texture2D BuildTexture(WingDesign d, bool leftWing, Texture2D reuse)
        {
            var tex = reuse;
            if (tex == null || tex.width != GW || tex.height != GH)
                tex = new Texture2D(GW, GH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = leftWing ? "WingPaint_L" : "WingPaint_R" };
            var px = new Color32[GW * GH];
            Color baseC = d.BlendedColor();
            for (int y = 0; y < GH; y++)
                for (int x = 0; x < GW; x++)
                {
                    int code = d.paint != null && d.paint.Length == GW * GH ? d.paint[y * GW + x] : 0;
                    Color c = code == 0 ? baseC : ColorOf(code);
                    // Malzeme dokusu: hafif ton oynaması (odun damarı / kumaş örgüsü hissi)
                    float n = Mathf.PerlinNoise(x * 0.35f, y * 0.9f) - 0.5f;
                    c *= 1f + n * (0.08f + d.wood * 0.12f);
                    c.a = 1f;
                    px[y * GW + x] = c;
                }
            if (!string.IsNullOrEmpty(d.text)) StampText(px, d, leftWing);
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Yazının hücreleri (tasarım ekranı önizlemesi için): anahtar y*GW+x, değer renk kodu ya da -2 (dış çizgi). Yazı yoksa null.</summary>
        public static Dictionary<int, int> TextMap(WingDesign d)
        {
            if (string.IsNullOrEmpty(d.text)) return null;
            return new Dictionary<int, int>(TextCells(d, false));
        }

        /// <summary>Yazı rengine göre okunaklı dış çizgi rengi (açık renge koyu, koyu renge açık).</summary>
        public static Color OutlineFor(Color fg) =>
            (fg.r * 0.3f + fg.g * 0.59f + fg.b * 0.11f) > 0.5f ? new Color(0.06f, 0.06f, 0.06f) : new Color(0.95f, 0.95f, 0.95f);

        static void StampText(Color32[] px, WingDesign d, bool mirror)
        {
            Color fg = ColorOf(d.textColor);
            Color outline = OutlineFor(fg);
            foreach (var kv in TextCells(d, mirror))
                px[kv.Key] = kv.Value == -2 ? (Color32)outline : (Color32)fg;
        }

        static readonly Dictionary<int, int> s_cells = new Dictionary<int, int>();

        /// <summary>Yazının kapladığı hücreler: anahtar = y*GW+x, değer = renk kodu ya da -2 (dış çizgi).</summary>
        static Dictionary<int, int> TextCells(WingDesign d, bool mirror)
        {
            s_cells.Clear();
            string s = Upper(d.text);
            int scale = Mathf.Clamp(d.textSize, 1, 3);
            int w = s.Length * 6 * scale - scale, h = 7 * scale;
            int cx = Mathf.RoundToInt(d.textPos.x * GW), cy = Mathf.RoundToInt(d.textPos.y * GH);
            int x0 = cx - w / 2, y0 = cy - h / 2;
            var glyphCells = new List<int>();
            for (int i = 0; i < s.Length; i++)
            {
                var g = Glyph(s[i]);
                if (g == null) continue;
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                    {
                        if (g[row * 5 + col] != '1') continue;
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int gx = x0 + (i * 6 + col) * scale + sx;
                                int gy = y0 + (6 - row) * scale + sy; // satır 0 en üst
                                if (mirror) gx = cx - (gx - cx) - 1;
                                if (gx < 0 || gy < 0 || gx >= GW || gy >= GH) continue;
                                glyphCells.Add(gy * GW + gx);
                            }
                    }
            }
            if (d.textOutline)
                foreach (int k in glyphCells)
                {
                    int gx = k % GW, gy = k / GW;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int nx = gx + ox, ny = gy + oy;
                            if (nx < 0 || ny < 0 || nx >= GW || ny >= GH) continue;
                            s_cells[ny * GW + nx] = -2;
                        }
                }
            foreach (int k in glyphCells) s_cells[k] = d.textColor;
            return s_cells;
        }

        // ---------------- 5×7 piksel font (büyük harf, Türkçe harfler, rakamlar) ----------------
        static Dictionary<char, string> s_font;

        static string Glyph(char c)
        {
            if (s_font == null) BuildFont();
            return s_font.TryGetValue(c, out var g) ? g : (c == ' ' ? null : s_font['?']);
        }

        static void BuildFont()
        {
            s_font = new Dictionary<char, string>();
            void G(char c, string rows) => s_font[c] = rows.Replace(" ", "");
            G('A', "01110 10001 10001 11111 10001 10001 10001");
            G('B', "11110 10001 10001 11110 10001 10001 11110");
            G('C', "01110 10001 10000 10000 10000 10001 01110");
            G('Ç', "01110 10001 10000 10000 10001 01110 00100");
            G('D', "11110 10001 10001 10001 10001 10001 11110");
            G('E', "11111 10000 10000 11110 10000 10000 11111");
            G('F', "11111 10000 10000 11110 10000 10000 10000");
            G('G', "01110 10001 10000 10111 10001 10001 01111");
            G('Ğ', "01110 00000 01111 10000 10111 10001 01111");
            G('H', "10001 10001 10001 11111 10001 10001 10001");
            G('I', "01110 00100 00100 00100 00100 00100 01110");
            G('İ', "00100 00000 01110 00100 00100 00100 01110");
            G('J', "00111 00010 00010 00010 00010 10010 01100");
            G('K', "10001 10010 10100 11000 10100 10010 10001");
            G('L', "10000 10000 10000 10000 10000 10000 11111");
            G('M', "10001 11011 10101 10101 10001 10001 10001");
            G('N', "10001 10001 11001 10101 10011 10001 10001");
            G('O', "01110 10001 10001 10001 10001 10001 01110");
            G('Ö', "01010 00000 01110 10001 10001 10001 01110");
            G('P', "11110 10001 10001 11110 10000 10000 10000");
            G('Q', "01110 10001 10001 10001 10101 10010 01101");
            G('R', "11110 10001 10001 11110 10100 10010 10001");
            G('S', "01111 10000 10000 01110 00001 00001 11110");
            G('Ş', "01111 10000 01110 00001 11110 00100 01000");
            G('T', "11111 00100 00100 00100 00100 00100 00100");
            G('U', "10001 10001 10001 10001 10001 10001 01110");
            G('Ü', "01010 00000 10001 10001 10001 10001 01110");
            G('V', "10001 10001 10001 10001 10001 01010 00100");
            G('W', "10001 10001 10001 10101 10101 10101 01010");
            G('X', "10001 10001 01010 00100 01010 10001 10001");
            G('Y', "10001 10001 01010 00100 00100 00100 00100");
            G('Z', "11111 00001 00010 00100 01000 10000 11111");
            G('0', "01110 10001 10011 10101 11001 10001 01110");
            G('1', "00100 01100 00100 00100 00100 00100 01110");
            G('2', "01110 10001 00001 00010 00100 01000 11111");
            G('3', "11111 00010 00100 00010 00001 10001 01110");
            G('4', "00010 00110 01010 10010 11111 00010 00010");
            G('5', "11111 10000 11110 00001 00001 10001 01110");
            G('6', "00110 01000 10000 11110 10001 10001 01110");
            G('7', "11111 00001 00010 00100 01000 01000 01000");
            G('8', "01110 10001 10001 01110 10001 10001 01110");
            G('9', "01110 10001 10001 01111 00001 00010 01100");
            G('!', "00100 00100 00100 00100 00100 00000 00100");
            G('?', "01110 10001 00001 00010 00100 00000 00100");
            G('.', "00000 00000 00000 00000 00000 01100 01100");
            G('-', "00000 00000 00000 11111 00000 00000 00000");
            G('+', "00000 00100 00100 11111 00100 00100 00000");
            G('*', "00000 10101 01110 11111 01110 10101 00000");
            G('<', "00010 00100 01000 10000 01000 00100 00010");
            G('>', "01000 00100 00010 00001 00010 00100 01000");
            G('#', "01010 01010 11111 01010 11111 01010 01010");
            G('♥', "00000 01010 11111 11111 01110 00100 00000");
        }

        /// <summary>Yazılabilen karakterler (giriş filtrelemek için).</summary>
        public static bool Supported(char c)
        {
            if (s_font == null) BuildFont();
            return c == ' ' || s_font.ContainsKey(Upper(c.ToString())[0]);
        }

        /// <summary>Türkçe büyük harf (i → İ, ı → I); kültürden bağımsız çalışır.</summary>
        public static string Upper(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();
        }
    }
}
