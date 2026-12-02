using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Antjam.Flight;
using Antjam.Level;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Oyun içi arayüz (IMGUI). Veri tablosu değil, oyun göstergesi:
    ///  - Sol kenarda dikey "kaçış çizelgesi": göl → çıkış, kiwi işareti, tezgâhlar, en iyi yükseklik.
    ///  - Durum başlığı + rüzgâr pusulası (yükselen akımı bir bakışta söyler).
    ///  - Kanat kartı (sağlık parçaları, çırpma noktaları), ikonlu malzeme rozetleri (sadece yerde).
    ///  - Tuş görünümlü etkileşim ipucu, zıplayan yazılar, kayan duyurular.
    /// Fatih'in MovesHud'u (skor sağ üst, enerji alt orta, öğretici 820) ile çakışmayacak yerleşim.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        public GameManager game;
        public KiwiController kiwi;
        public Camera cam;

        public string Prompt { get; set; }
        public bool ShowPause { get; set; }
        public string BigText { get; set; }
        public string BigSubText { get; set; }

        string message; float messageUntil, messageStart;
        string subtitle; float subtitleUntil;
        float fade, flash;
        Transform labelTarget; string labelText;
        bool showHelp;

        public void ShowMessage(string text, float seconds) { message = text; messageStart = Time.unscaledTime; messageUntil = messageStart + seconds; }
        public void ShowSubtitle(string text, float seconds) { subtitle = text; subtitleUntil = Time.unscaledTime + seconds; }

        // Kelime + emoji akışı: kelimeler sırayla belirir, her birinin üstünde emojisi zıplar
        (string word, string emoji)[] emojiLine; float emojiLineStart, emojiLineUntil;
        readonly Dictionary<string, Texture2D> emojiTex = new Dictionary<string, Texture2D>();
        const float EmojiLineStep = 0.45f;

        /// <summary>Altyazı yerine akan kelime+emoji dizisi (emoji adları Resources/Antjam/Emoji/emoji_*).</summary>
        public void ShowEmojiLine((string word, string emoji)[] items, float seconds)
        {
            emojiLine = items; emojiLineStart = Time.unscaledTime;
            emojiLineUntil = emojiLineStart + (items != null ? items.Length * EmojiLineStep : 0f) + seconds;
        }
        public void TrackLabel(Transform t, string text) { labelTarget = t; labelText = text; }
        public void Flash() { flash = 1f; }
        public void SetFade(float alpha) { fade = Mathf.Clamp01(alpha); }

        /// <summary>E basılı tutma ilerlemesi (0 = gizli)</summary>
        public float HoldProgress { get; set; }

        struct Floater { public Vector3 world; public string text; public float born; public bool big; public float jitter; }
        readonly List<Floater> floaters = new List<Floater>();
        /// <summary>Dünyada zıplayıp yükselen yazı ("+3 Odun", "BONK!")</summary>
        public void FloatText(Vector3 world, string text, bool big = false)
        {
            floaters.Add(new Floater { world = world, text = text, born = Time.unscaledTime, big = big, jitter = Random.Range(-1f, 1f) });
            if (floaters.Count > 24) floaters.RemoveAt(0);
        }

        string bannerTitle, bannerSub; float bannerStart = -10f;
        /// <summary>Rastgele olay duyurusu: ekranı eğik bir bantla keser</summary>
        public void ShowBanner(string title, string sub) { bannerTitle = title; bannerSub = sub; bannerStart = Time.unscaledTime; }

        string toast; float toastUntil, toastStart;
        /// <summary>Üst ortada aşağı kayan kısa bildirim</summary>
        public void ShowToast(string text, float seconds) { toast = text; toastStart = Time.unscaledTime; toastUntil = toastStart + seconds; }

        public IEnumerator FadeTo(float target, float seconds)
        {
            float start = fade, t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; fade = Mathf.Lerp(start, target, t / seconds); yield return null; }
            fade = target;
        }

        // ---------------------------------------------------------------- Durum (animasyon)
        float altShown, best, recordAt = -10f, recordShownAlt;
        float invAlpha = 1f, wingAlpha;
        readonly float[] resPop = new float[3];
        readonly List<(int res, int amount, float born)> resGains = new List<(int, int, float)>();
        Survival.Inventory hookedInv;

        GUIStyle sBig, sMid, sSmall, sTiny, sCenterBig, sCenterMid, sCenterSmall, sFloat, sBannerTitle, sBannerSub, sRight;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 2.5f);

            var inv = Survival.Inventory.Instance;
            if (inv != hookedInv)
            {
                if (hookedInv != null) hookedInv.Changed -= OnInvChanged;
                hookedInv = inv;
                if (inv != null) inv.Changed += OnInvChanged;
            }

            if (kiwi == null) return;
            float dt = Time.unscaledDeltaTime;
            float alt = Mathf.Max(0f, kiwi.transform.position.y);
            altShown = Mathf.Lerp(altShown, alt, 1f - Mathf.Exp(-dt * 8f));
            if (alt > best)
            {
                best = alt;
                // Yeni zirve kutlaması: 15 m'den sonra, her 10 m'de bir
                if (best > 15f && best - recordShownAlt >= 10f && Time.unscaledTime - recordAt > 3f) { recordAt = Time.unscaledTime; recordShownAlt = best; }
            }

            bool grounded = kiwi.CurrentMode == KiwiController.Mode.Ground || kiwi.CurrentMode == KiwiController.Mode.Water;
            invAlpha = Mathf.MoveTowards(invAlpha, grounded ? 1f : 0f, dt * 3f);
            wingAlpha = Mathf.MoveTowards(wingAlpha, kiwi.Design != null ? 1f : 0f, dt * 3f);
        }

        void OnDestroy() { if (hookedInv != null) hookedInv.Changed -= OnInvChanged; }

        void OnInvChanged(Survival.Resource r, int amount)
        {
            resPop[(int)r] = Time.unscaledTime;
            if (amount > 0) resGains.Add(((int)r, amount, Time.unscaledTime));
        }

// ------------------------------------------------ Stil önbelleği (optimizasyon: her karede yeni GUIStyle üretme)
        readonly System.Collections.Generic.Dictionary<(GUIStyle, int, int), GUIStyle> styleCache = new System.Collections.Generic.Dictionary<(GUIStyle, int, int), GUIStyle>();
        GUIStyle St(GUIStyle b, int size, TextAnchor? align = null)
        {
            var key = (b, size, align.HasValue ? (int)align.Value : -1);
            if (styleCache.TryGetValue(key, out var s)) return s;
            s = new GUIStyle(b);
            if (size > 0) s.fontSize = size;
            if (align.HasValue) s.alignment = align.Value;
            styleCache[key] = s;
            return s;
        }

        void Styles()
        {
            if (sBig != null) return;
            sBig = new GUIStyle(UIKit.Label) { fontSize = 40, fontStyle = FontStyle.Bold, wordWrap = false };
            sMid = new GUIStyle(UIKit.Label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = false };
            sSmall = new GUIStyle(UIKit.Label) { fontSize = 20, wordWrap = false };
            sTiny = new GUIStyle(UIKit.Label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = false };
            sRight = St(sTiny, 0, TextAnchor.MiddleRight);
            sCenterBig = St(sBig, 0, TextAnchor.MiddleCenter);
            sCenterMid = St(sMid, 0, TextAnchor.MiddleCenter);
            sCenterSmall = new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            sFloat = St(sMid, 0, TextAnchor.MiddleCenter);
            sBannerTitle = St(sBig, 66, TextAnchor.MiddleCenter);
            sBannerSub = St(sSmall, 26, TextAnchor.MiddleCenter);
        }

        static float T => Time.unscaledTime;
        static float Pulse(float speed) => 0.5f + 0.5f * Mathf.Sin(T * speed);
        /// <summary>Hızlı büyüyüp yerine oturan "punch" ölçeği (0 → 1+overshoot → 1)</summary>
        static float Punch(float age, float amount = 0.35f) => 1f + amount * Mathf.Exp(-age * 9f) * Mathf.Cos(age * 22f);

        // ---------------------------------------------------------------- Çizim
        void OnGUI()
        {
            UIKit.Begin();
            Styles();
            var state = game != null ? game.CurrentState : GameManager.State.Play;
            bool playing = state == GameManager.State.Play || state == GameManager.State.Paused;

            if (playing && kiwi != null)
            {
                DrawAltitudeMeter();
                DrawStatus();
                DrawWingCard();
                DrawInventory();
                DrawWingBadge();
                DrawMoveCue();
                DrawPrompt();
                DrawFloaters();
                DrawBanner();
                DrawToast();

                // F1 ipucu: küçük tuş
                if (!showHelp)
                {
                    UIKit.KeyCap(new Rect(UIKit.RefW - 210, UIKit.RefH - 62, 44, 40), "F1");
                    UIKit.Print(new Rect(UIKit.RefW - 156, UIKit.RefH - 62, 150, 40), "kontroller", St(sSmall, 0, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.6f));
                }
                else DrawHelp();
            }

            DrawMessage();

            if (Time.unscaledTime < subtitleUntil && !string.IsNullOrEmpty(subtitle))
            {
                var r = new Rect(UIKit.RefW * 0.5f - 700, 930, 1400, 70);
                var st = new GUIStyle(UIKit.Center) { fontSize = 32, fontStyle = FontStyle.Italic };
                UIKit.Shadowed(r, subtitle, st);
            }
            DrawEmojiLine();

            if (labelTarget != null && cam != null && UIKit.WorldToGUI(cam, labelTarget.position + Vector3.up * 0.9f, out Vector2 g))
            {
                var r = new Rect(g.x - 110, g.y - 40, 220, 44);
                UIKit.Round(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Color.white, 10);
                UIKit.Round(r, Color.black, 8);
                GUI.Label(r, labelText, new GUIStyle(UIKit.Center) { fontSize = 26, fontStyle = FontStyle.Bold });
            }

            if (flash > 0f) UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(1, 1, 1, flash));
            if (fade > 0f) UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, fade));

            if (!string.IsNullOrEmpty(BigText))
            {
                UIKit.Shadowed(new Rect(0, 360, UIKit.RefW, 140), BigText, UIKit.Huge);
                if (!string.IsNullOrEmpty(BigSubText))
                    GUI.Label(new Rect(UIKit.RefW * 0.5f - 500, 520, 1000, 300), BigSubText, UIKit.Center);
            }

            if (ShowPause) DrawPause();
        }

        // ------------------------------------------------ Kaçış çizelgesi (sol kenar)
        const float MeterX = 52f, MeterTop = 150f, MeterBottom = 890f;

        float MeterY(float alt, float exit) => Mathf.Lerp(MeterBottom, MeterTop, Mathf.Clamp01(alt / Mathf.Max(1f, exit)));

        void DrawAltitudeMeter()
        {
            float exit = game != null ? game.exitHeight : 214f;
            float x = MeterX;

            // Arka panel yok: tek çizgilik gösterge. Açık zeminde de okunsun diye rayın altında ince koyu kontur.
            float y = MeterY(altShown, exit);
            UIKit.Round(new Rect(x - 5, MeterTop - 5, 10, MeterBottom - MeterTop + 10), new Color(0, 0, 0, 0.3f), 5);
            UIKit.Round(new Rect(x - 3, MeterTop, 6, MeterBottom - MeterTop), new Color(1, 1, 1, 0.3f), 3);
            UIKit.Round(new Rect(x - 3, y, 6, MeterBottom - y), new Color(1, 1, 1, 0.9f), 3);

            // Çıkış: rayın tepesinde kısa kapak çizgisi + etiket
            UIKit.Round(new Rect(x - 12, MeterTop - 6, 24, 6), new Color(0, 0, 0, 0.3f), 3);
            UIKit.Round(new Rect(x - 10, MeterTop - 5, 20, 4), Color.white, 2);
            UIKit.Print(new Rect(x + 18, MeterTop - 22, 220, 36), "ÇIKIŞ  " + exit.ToString("0") + " m", sTiny, new Color(1, 1, 1, 0.85f));

            // 25 m çentikleri
            for (float h = 25f; h < exit; h += 25f)
            {
                float ty = MeterY(h, exit);
                bool major = Mathf.Abs(h % 50f) < 0.01f;
                UIKit.Rect(new Rect(x + 6, ty - 1, major ? 12 : 7, 2), new Color(1, 1, 1, major ? 0.45f : 0.25f));
            }

            // Tezgâhlar (checkpoint): elmas
            foreach (var wb in Workbench.All)
            {
                if (wb == null) continue;
                float wy = MeterY(wb.transform.position.y, exit);
                bool reached = best >= wb.transform.position.y - 2f;
                var m = GUI.matrix;
                UIKit.RotateAround(45f, new Vector2(x - 16, wy));
                UIKit.Rect(new Rect(x - 22, wy - 6, 12, 12), reached ? Color.white : new Color(1, 1, 1, 0.3f));
                GUI.matrix = m;
            }

            // En iyi yükseklik
            if (best > altShown + 3f)
            {
                float by = MeterY(best, exit);
                UIKit.Rect(new Rect(x - 12, by - 1.5f, 24, 3), UIKit.KiwiRed);
                UIKit.Print(new Rect(x + 22, by - 13, 140, 26), "en iyi " + best.ToString("0"), sTiny, new Color(1, 1, 1, 0.55f));
            }

            // Göl
            for (int i = 0; i < 3; i++)
            {
                float wave = Mathf.Sin(T * 2f + i) * 3f;
                UIKit.Round(new Rect(x - 16 + wave, MeterBottom + 16 + i * 7, 32, 3), new Color(1, 1, 1, 0.5f - i * 0.13f), 2);
            }

            // Kiwi işareti
            bool rising = kiwi.Velocity.y > 2.5f;
            float bob = rising ? 0f : Mathf.Sin(T * 3f) * 1.5f;
            var mk = new Vector2(x, y + bob);
            DrawKiwiMarker(mk, 46f);
            if (rising)
            {
                for (int i = 0; i < 3; i++)
                {
                    float k = (T * 2.2f + i / 3f) % 1f;
                    Chevron(new Vector2(x, y - 24 - k * 26), 8, true, new Color(1, 1, 1, (1f - k) * 0.9f), 3);
                }
            }

            // Yükseklik etiketi: işaretin yanında hap
            // arka plan yok: gölgeli/konturlu yazı her zeminde okunur
            var pill = new Rect(x + 24, y - 22, 116, 44);
            var numSt = St(sMid, 30, TextAnchor.MiddleLeft);
            var numR = new Rect(pill.x, pill.y, 80, pill.height);
            var ink = new Color(0.08f, 0.06f, 0.05f, 0.85f);
            for (int dx = -2; dx <= 2; dx += 2)
                for (int dy = -2; dy <= 2; dy += 2)
                    if (dx != 0 || dy != 0) UIKit.Print(new Rect(numR.x + dx, numR.y + dy, numR.width, numR.height), altShown.ToString("0"), numSt, ink, false);
            UIKit.Print(numR, altShown.ToString("0"), numSt, Color.white, false);
            float numW = numSt.CalcSize(new GUIContent(altShown.ToString("0"))).x;
            UIKit.Print(new Rect(pill.x + numW + 6, pill.y + 4, 30, pill.height), "m", St(sTiny, 0, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.85f));

            // Yeni zirve
            float ra = T - recordAt;
            if (ra < 1.8f)
            {
                float a = 1f - Mathf.Clamp01((ra - 1.2f) / 0.6f);
                var st = St(sMid, Mathf.RoundToInt(26 * Punch(ra, 0.5f)));
                UIKit.Print(new Rect(x + 150, y - 22 - ra * 20, 300, 44), "YENİ ZİRVE!", st, new Color(UIKit.KiwiRed.r, UIKit.KiwiRed.g + 0.1f, UIKit.KiwiRed.b + 0.1f, a));
            }
        }

        // ------------------------------------------------ Durum + rüzgâr pusulası
        void DrawStatus()
        {
            float x0 = 120f, y0 = 34f;
            string mode;
            switch (kiwi.CurrentMode)
            {
                case KiwiController.Mode.Water: mode = "YÜZÜYOR"; break;
                case KiwiController.Mode.Air: mode = kiwi.Folded ? "DALIŞ" : "UÇUŞ"; break;
                case KiwiController.Mode.WallRun: mode = "DUVAR KOŞUSU"; break;
                case KiwiController.Mode.Ground: mode = kiwi.SprintFactor > 0.5f ? "KOŞUYOR" : "YERDE"; break;
                default: mode = ""; break;
            }

            // Kiwi durum ikonu
            var c = new Vector2(x0 + 40, y0 + 46);
            Vector3 w = kiwi.Wind;
            int stateIcon = kiwi.CurrentMode == KiwiController.Mode.Water ? 5
                : kiwi.CurrentMode == KiwiController.Mode.Air || kiwi.CurrentMode == KiwiController.Mode.WallRun ? 4 : 3;
            var stateTexture = Icon(stateIcon);
            if (stateTexture != null)
                DrawHudIcon(new Rect(c.x - 32, c.y - 32, 64, 64), stateTexture);

            // Başlık + hız
            UIKit.Print(new Rect(x0 + 96, y0 + 2, 420, 50), mode, sBig, Color.white);
            bool air = kiwi.CurrentMode == KiwiController.Mode.Air || kiwi.CurrentMode == KiwiController.Mode.WallRun;
            if (air)
            {
                float spd = kiwi.CurrentMode == KiwiController.Mode.WallRun ? kiwi.WallRunSpeed : kiwi.Airspeed;
                float wMode = sBig.CalcSize(new GUIContent(mode)).x;
                UIKit.Print(new Rect(x0 + 112 + wMode, y0 + 2, 120, 50), spd.ToString("0"), St(sBig, 40), new Color(1, 1, 1, 0.55f));
                float wNum = sBig.CalcSize(new GUIContent(spd.ToString("0"))).x;
                UIKit.Print(new Rect(x0 + 116 + wMode + wNum, y0 + 16, 60, 30), "m/s", sTiny, new Color(1, 1, 1, 0.45f));
            }

            // Akım: hap (yükselen akım en önemli bilgi → dikkat çeksin)
            var pill = new Rect(x0 + 96, y0 + 54, 0, 34);
            string current; Color bg, fg;
            if (w.y > 1.5f) { current = "YÜKSELEN AKIM"; bg = Color.Lerp(new Color(0.85f, 0.85f, 0.85f), Color.white, Pulse(5f)); fg = Color.black; }
            else if (w.y < -1.5f) { current = "ÇÖKEN AKIM"; bg = new Color(0.25f, 0.25f, 0.25f, 0.9f); fg = new Color(1, 1, 1, 0.8f); }
            else { current = "YATAY RÜZGÂR"; bg = new Color(0.04f, 0.04f, 0.04f, 0.7f); fg = new Color(1, 1, 1, 0.7f); }
            string label = current + "   " + w.magnitude.ToString("0.0") + " m/s";
            pill.width = sTiny.CalcSize(new GUIContent(label)).x + 64;
            UIKit.Round(pill, bg, 17);
            // Ok işaretleri (yükselen: yukarı akan)
            if (w.y > 1.5f)
                for (int i = 0; i < 2; i++) { float k = (T * 2f + i * 0.5f) % 1f; Chevron(new Vector2(pill.x + 22, pill.y + 24 - k * 14), 6, true, new Color(0, 0, 0, 1f - k), 3); }
            else if (w.y < -1.5f)
                for (int i = 0; i < 2; i++) { float k = (T * 2f + i * 0.5f) % 1f; Chevron(new Vector2(pill.x + 22, pill.y + 10 + k * 14), 6, false, new Color(1, 1, 1, 1f - k), 3); }
            else UIKit.Line(new Vector2(pill.x + 14, pill.y + 17), new Vector2(pill.x + 30, pill.y + 17), fg, 3);
            UIKit.Print(new Rect(pill.x + 40, pill.y, pill.width - 44, pill.height), label, St(sTiny, 0, TextAnchor.MiddleLeft), fg, false);
        }

        /// <summary>Arka plansız okunur yazı: 8 yönlü koyu kenar + üstte renkli yazı.</summary>
        static void Outlined(Rect r, string text, GUIStyle st, Color c)
        {
            var o = new Color(0f, 0f, 0f, 0.8f * c.a);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                UIKit.Print(new Rect(r.x + Mathf.Cos(a) * 2f, r.y + Mathf.Sin(a) * 2f, r.width, r.height), text, st, o, false);
            }
            UIKit.Print(r, text, st, c, false);
        }

        // ------------------------------------------------ Kanat kartı
        void DrawWingCard()
        {
            if (wingAlpha <= 0.01f || kiwi.Design == null) return;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, wingAlpha);
            float x = 120f, y = 140f;
            // arka plan yok: her bilgi tek başına, koyu kenarlı (her zeminde okunur)
            var shade = new Color(0f, 0f, 0f, 0.55f);

            var s = kiwi.Stats;
            float hp01 = kiwi.WingHP / Mathf.Max(1f, s.maxHP);
            if (kiwi.WingsBroken)
            {
                var b = new Rect(x + 16, y + 12, 110, 30);
                UIKit.Round(new Rect(b.x, b.y + 3, b.width, b.height), shade, 15);
                UIKit.Round(b, UIKit.KiwiRed, 15);
                UIKit.Print(b, "KIRIK", St(sTiny, 0, TextAnchor.MiddleCenter), Color.white, false);
                Outlined(new Rect(x + 136, y + 12, 190, 30), "tezgâhta onar", St(sTiny, 0, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.9f));
            }
            else
            {
                Outlined(new Rect(x + 16, y + 10, 80, 30), "KANAT", St(sTiny, 0, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.9f));
                const int segs = 10;
                bool low = hp01 < 0.3f;
                for (int i = 0; i < segs; i++)
                {
                    float f = Mathf.Clamp01(hp01 * segs - i);
                    var r = new Rect(x + 96 + i * 22, y + 16, 18, 18);
                    UIKit.Round(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), shade, 6);
                    UIKit.Round(r, new Color(1, 1, 1, 0.18f), 4);
                    if (f > 0f)
                    {
                        Color col = low ? Color.Lerp(UIKit.KiwiRed, Color.white, Pulse(8f) * 0.5f) : Color.white;
                        UIKit.Round(new Rect(r.x, r.y, r.width * f, r.height), col, 4);
                    }
                }
            }

            // Çırpma: noktalar (dolarken halka)
            Outlined(new Rect(x + 16, y + 50, 80, 30), "ÇIRPMA", St(sTiny, 0, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.9f));
            for (int i = 0; i < kiwi.maxFlaps; i++)
            {
                float fill = Mathf.Clamp01(kiwi.Flaps - i);
                var c = new Vector2(x + 110 + i * 34, y + 65);
                UIKit.Circle(c, 14, shade);
                UIKit.Ring(c, 12, new Color(1, 1, 1, 0.55f), 2);
                if (fill >= 1f) UIKit.Circle(c, 10, Color.white);
                else if (fill > 0f) UIKit.Circle(c, 10 * fill, new Color(1, 1, 1, 0.5f));
            }
            GUI.color = old;
        }

        // ------------------------------------------------ Malzeme rozetleri (sol alt)
        void DrawInventory()
        {
            var inv = Survival.Inventory.Instance;
            if (inv == null || invAlpha <= 0.01f) return;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, invAlpha);
            float slide = (1f - invAlpha) * 60f;
            float x = 120f, y = UIKit.RefH - 112f + slide;

            if (Survival.Inventory.Unlimited)
            {
                var tag = new Rect(x, y - 38, 240, 28);
                UIKit.Round(tag, new Color(1, 1, 1, 0.9f), 14);
                UIKit.Print(tag, "SINIRSIZ MALZEME · F4", St(sTiny, 14, TextAnchor.MiddleCenter), Color.black, false);
            }

            // Sade: sadece ikon (PNG) ve sağ altında adet. Kutu ve yazı yok.
            for (int i = 0; i < 3; i++)
            {
                float age = T - resPop[i];
                float sc = age < 1f ? Punch(age, 0.3f) : 1f;
                const float size = 84f;
                var c = new Vector2(x + 42f + i * 112f, y + 38f);
                var r = new Rect(c.x - size * 0.5f * sc, c.y - size * 0.5f * sc, size * sc, size * sc);
                var icon = Icon(i);
                if (icon != null) DrawHudIcon(r, icon);
                else ResourceIcon(i, c, 20 * sc);
                string n = Survival.Inventory.Unlimited ? "99+" : inv.Get((Survival.Resource)i).ToString();
                var st = St(sMid, Mathf.RoundToInt(30 * sc), TextAnchor.LowerRight);
                var nr = new Rect(c.x - 10f, c.y + 2f, 58f, 42f);
                // koyu konturlu beyaz rakam: her zeminde okunsun
                var ink = new Color(0.1f, 0.07f, 0.06f, 0.95f);
                for (int dx = -2; dx <= 2; dx += 2)
                    for (int dy = -2; dy <= 2; dy += 2)
                        if (dx != 0 || dy != 0) UIKit.Print(new Rect(nr.x + dx, nr.y + dy, nr.width, nr.height), n, st, ink, false);
                UIKit.Print(nr, n, st, age < 0.4f ? new Color(1f, 0.85f, 0.4f) : Color.white, false);
            }

            // Kazanç: rozetin üstünden yükselen "+3"
            for (int k = resGains.Count - 1; k >= 0; k--)
            {
                var g = resGains[k];
                float age = T - g.born;
                if (age > 1.2f) { resGains.RemoveAt(k); continue; }
                var st = St(sMid, Mathf.RoundToInt(28 * Punch(age, 0.4f)), TextAnchor.MiddleCenter);
                UIKit.Print(new Rect(x + 10f + g.res * 112f, y - 30 - age * 50, 64, 40), "+" + g.amount, st, new Color(1, 1, 1, 1f - Mathf.Clamp01((age - 0.8f) / 0.4f)));
            }
            GUI.color = old;
        }

        // ------------------------------------------------ Kanat rozeti (sağ alt)
        // Kanat yoksa / kırıksa: kanat üstünde kırmızı çarpı ("git, kanat al"). Varsa: tezgâhta çizdiğimiz kanadın 2B resmi.
        Texture2D wingBadgeTex, wingPaintTex, wingEmoji;
        Wings.WingDesign wingBadgeFor;
        bool wingBadgeHad;
        float wingBadgeChangedAt = -10f;

        void DrawWingBadge()
        {
            var d = kiwi.Design;
            bool has = d != null && !kiwi.WingsBroken;
            if (d != wingBadgeFor || has != wingBadgeHad)
            {
                if (d != null && d != wingBadgeFor) wingBadgeTex = RenderWing(d, wingBadgeTex);
                wingBadgeFor = d; wingBadgeHad = has;
                wingBadgeChangedAt = T;
            }
            float sc = T - wingBadgeChangedAt < 0.6f ? Punch(T - wingBadgeChangedAt, 0.35f) : 1f;
            var box = new Rect(UIKit.RefW - 470f, UIKit.RefH - 178f, 230f, 150f);
            var c = box.center;
            box = new Rect(c.x - box.width * 0.5f * sc, c.y - box.height * 0.5f * sc, box.width * sc, box.height * sc);
            var old = GUI.color;

            Texture2D art = d != null ? wingBadgeTex : (wingEmoji != null ? wingEmoji : (wingEmoji = Resources.Load<Texture2D>("Antjam/Emoji/emoji_wing")));
            if (art != null)
            {
                var r = art == wingEmoji ? new Rect(c.x - 62f * sc, c.y - 62f * sc, 124f * sc, 124f * sc) : box;
                // gölge
                GUI.color = new Color(0f, 0f, 0f, old.a * 0.35f);
                GUI.DrawTexture(new Rect(r.x + 3f, r.y + 6f, r.width, r.height), art, ScaleMode.ScaleToFit, true);
                GUI.color = has ? old : new Color(old.r * 0.75f, old.g * 0.75f, old.b * 0.75f, old.a * 0.85f);
                GUI.DrawTexture(r, art, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            if (!has)
            {
                // kırmızı çarpı (beyaz konturlu), hafif nabız
                float p = 1f + 0.06f * Pulse(3f);
                float s = 46f * sc * p;
                var a = new Vector2(c.x - s, c.y - s * 0.8f); var b = new Vector2(c.x + s, c.y + s * 0.8f);
                var a2 = new Vector2(c.x - s, c.y + s * 0.8f); var b2 = new Vector2(c.x + s, c.y - s * 0.8f);
                UIKit.Line(a, b, Color.white, 20f); UIKit.Line(a2, b2, Color.white, 20f);
                UIKit.Line(a, b, UIKit.KiwiRed, 12f); UIKit.Line(a2, b2, UIKit.KiwiRed, 12f);
                string hint = d == null ? "kanat yok — Usta'ya git" : "kanat kırık — tezgâhta onar";
                UIKit.Print(new Rect(box.x - 40f, box.yMax - 8f, box.width + 80f, 28f), hint, St(sTiny, 17, TextAnchor.MiddleCenter), Color.white);
            }
        }

        /// <summary>Kanat çokgenini + boyasını (yazı dahil) 2B dokuya çizer: kök solda, uç sağda, hücum kenarı üstte; koyu kontur.</summary>
        Texture2D RenderWing(Wings.WingDesign d, Texture2D reuse)
        {
            const int W = 230, H = 176;                       // MaxSpan : 2*MaxChord oranı (1.7 : 1.3)
            const float pad = 6f;
            var tex = reuse != null && reuse.width == W && reuse.height == H ? reuse
                : new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WingBadge", hideFlags = HideFlags.DontSave };
            wingPaintTex = Wings.WingPaint.BuildTexture(d, false, wingPaintTex);
            var paint = wingPaintTex.GetPixels32();
            var poly = d.GetPolygon();
            float sx = (W - 2f * pad) / Wings.WingDesign.MaxSpan, sy = (H - 2f * pad) / (2f * Wings.WingDesign.MaxChord);
            float s = Mathf.Min(sx, sy);
            var pts = new Vector2[poly.Length];
            for (int i = 0; i < poly.Length; i++) pts[i] = new Vector2(pad + poly[i].x * s, H * 0.5f + poly[i].y * s);
            var px = new Color32[W * H];
            var ink = new Color(0.12f, 0.08f, 0.06f, 1f);
            const float edge = 2.6f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inside = InPoly(pts, p);
                    float dist = EdgeDist(pts, p);
                    Color col;
                    if (inside)
                    {
                        if (dist < edge) col = ink;
                        else
                        {
                            var w = new Vector2((p.x - pad) / s, (p.y - H * 0.5f) / s);
                            var cell = Wings.WingPaint.WorldToCell(w);
                            col = paint[cell.y * Wings.WingPaint.GW + cell.x];
                            col.a = 1f;
                            if (dist < edge + 1f) col = Color.Lerp(ink, col, dist - edge);
                        }
                    }
                    else if (dist < 1.2f) { col = ink; col.a = 1f - dist / 1.2f; }
                    else col = new Color(0f, 0f, 0f, 0f);
                    px[y * W + x] = col;
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        static bool InPoly(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

        static float EdgeDist(Vector2[] poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        /// <summary>Çizelgedeki "sen buradasın" işareti: kırmızı kiwi silueti, beyaz kontur + gölge (icon_ground.png).</summary>
        static void DrawKiwiMarker(Vector2 c, float size)
        {
            var icon = Icon(3);
            if (icon == null)
            {
                UIKit.Circle(c, 14, Color.white);
                UIKit.Circle(c, 10, UIKit.KiwiRed);
                return;
            }
            var old = GUI.color;
            var r = new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size);
            GUI.color = new Color(0f, 0f, 0f, old.a * 0.45f);
            GUI.DrawTexture(new Rect(r.x + 1.5f, r.y + 3f, r.width, r.height), icon, ScaleMode.ScaleToFit, true);
            GUI.color = new Color(1f, 1f, 1f, old.a);
            const float o = 2.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                GUI.DrawTexture(new Rect(r.x + Mathf.Cos(a) * o, r.y + Mathf.Sin(a) * o, r.width, r.height), icon, ScaleMode.ScaleToFit, true);
            }
            // doku krem renkli: kırmızıya boyamak için krem→beyaz farkını telafi eden hafif açık ton
            GUI.color = new Color(UIKit.KiwiRed.r * 1.05f, UIKit.KiwiRed.g * 1.1f, UIKit.KiwiRed.b * 1.15f, old.a);
            GUI.DrawTexture(r, icon, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        static void DrawHudIcon(Rect rect, Texture2D icon)
        {
            Color tint = GUI.color;
            Rect shadow = rect;
            shadow.position += new Vector2(1.5f, 3f);
            GUI.color = new Color(0.08f, 0.07f, 0.05f, tint.a * 0.48f);
            GUI.DrawTexture(shadow, icon, ScaleMode.ScaleToFit, true);
            GUI.color = tint;
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
        }

        static Texture2D[] icons;
        /// <summary>Malzeme ikonları (Resources/Antjam/UI): odun, metal, kumaş.</summary>
        static Texture2D Icon(int i)
        {
            if (icons == null || icons[0] == null)
                icons = new[]
                {
                    Resources.Load<Texture2D>("Antjam/UI/icon_wood"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_metal"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_fabric"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_ground"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_air"),
                    Resources.Load<Texture2D>("Antjam/UI/icon_water"),
                };
            return icons[i];
        }

        /// <summary>Yedek vektör ikonlar (PNG yüklenemezse): kütük, dişli, kumaş rulosu.</summary>
        static void ResourceIcon(int i, Vector2 c, float s)
        {
            Color ink = Color.white;
            switch (i)
            {
                case 0: // kütük: yatay gövde + halkalı uç
                    UIKit.Round(new Rect(c.x - s, c.y - s * 0.42f, s * 1.5f, s * 0.84f), new Color(1, 1, 1, 0.75f), s * 0.2f);
                    UIKit.Circle(new Vector2(c.x + s * 0.5f, c.y), s * 0.48f, ink);
                    UIKit.Ring(new Vector2(c.x + s * 0.5f, c.y), s * 0.3f, new Color(0.16f, 0.16f, 0.16f), 2);
                    UIKit.Circle(new Vector2(c.x + s * 0.5f, c.y), s * 0.08f, new Color(0.16f, 0.16f, 0.16f));
                    break;
                case 1: // dişli
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f + T * 0.3f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        UIKit.Line(c + d * s * 0.55f, c + d * s * 0.95f, ink, s * 0.3f);
                    }
                    UIKit.Circle(c, s * 0.68f, ink);
                    UIKit.Circle(c, s * 0.25f, new Color(0.16f, 0.16f, 0.16f));
                    break;
                default: // kumaş: üst üste katlanmış bez
                    for (int k = 0; k < 3; k++)
                        UIKit.Round(new Rect(c.x - s * 0.9f + k * s * 0.18f, c.y - s * 0.7f + k * s * 0.45f, s * 1.5f, s * 0.42f), new Color(1, 1, 1, 0.55f + k * 0.2f), s * 0.15f);
                    break;
            }
        }

        // ------------------------------------------------ Hareket ipuçları (koşu, duvar, dalış, stall)
        void DrawMoveCue()
        {
            float cx = UIKit.RefW * 0.5f, y = 640f;
            if (kiwi.CurrentMode == KiwiController.Mode.Ground && kiwi.SprintFactor > 0.05f)
            {
                bool ready = kiwi.LaunchReady;
                var bar = new Rect(cx - 170, y + 52, 340, 12);
                UIKit.Round(bar, new Color(0, 0, 0, 0.5f), 6);
                UIKit.Round(new Rect(bar.x, bar.y, bar.width * kiwi.SprintFactor, bar.height), ready ? UIKit.KiwiRed : Color.white, 6);
                if (ready)
                {
                    float sc = 1f + 0.06f * Pulse(10f);
                    var cap = new Rect(cx - 190, y - 4, 130 * sc, 48 * sc);
                    UIKit.KeyCap(cap, "SPACE");
                    if (takeoffArt != null) DrawReaction(takeoffArt, new Rect(cx - 40, y - 4, 190 * sc, 48 * sc), 1f);
                    else UIKit.Print(new Rect(cx - 40, y - 4, 320, 48), "HAVALAN!", St(sBig, Mathf.RoundToInt(38 * sc)), Color.white);
                }
                else
                {
                    // ileri akan oklar
                    for (int i = 0; i < 5; i++)
                    {
                        float k = (T * 3f + i / 5f) % 1f;
                        var p = new Vector2(cx - 80 + k * 160, y + 22);
                        float a = Mathf.Sin(k * Mathf.PI);
                        UIKit.Line(p + new Vector2(-8, -10), p, new Color(1, 1, 1, a), 4);
                        UIKit.Line(p + new Vector2(-8, 10), p, new Color(1, 1, 1, a), 4);
                    }
                }
            }
            else if (kiwi.IsWallRunning)
            {
                UIKit.KeyCap(new Rect(cx - 210, y, 130, 48), "SPACE");
                UIKit.Print(new Rect(cx - 64, y, 400, 48), "DUVARDAN SIÇRA", sBig, Color.white);
            }
            else if (kiwi.Folded)
            {
                UIKit.KeyCap(new Rect(cx - 220, y, 110, 48), "SHIFT");
                UIKit.Print(new Rect(cx - 96, y, 420, 48), "bırak → YUKARI FIRLA", St(sBig, 34), Color.white);
            }

            if (kiwi.CurrentMode == KiwiController.Mode.Air && kiwi.Stalled)
            {
                float p = Pulse(12f);
                var band = new Rect(cx - 330, 300, 660, 70);
                UIKit.Round(band, Color.Lerp(new Color(0, 0, 0, 0.75f), new Color(UIKit.KiwiRed.r, UIKit.KiwiRed.g, UIKit.KiwiRed.b, 0.85f), p), 35);
                if (stallArt != null) DrawReaction(stallArt, new Rect(band.x, band.y + 4, band.width - 150, band.height - 8), 1f);
                else UIKit.Print(new Rect(band.x, band.y, band.width - 150, band.height), "STALL!", St(sBig, 44, TextAnchor.MiddleCenter), Color.white, false);
                UIKit.KeyCap(new Rect(band.xMax - 190, band.y + 12, 46, 46), "W");
                UIKit.Print(new Rect(band.xMax - 136, band.y, 130, band.height), "burnu indir", St(sTiny, 0, TextAnchor.MiddleLeft), Color.white, false);
            }
        }

        // ------------------------------------------------ Kelime + emoji akışı (arka plansız)
        GUIStyle sEmojiWord;

        void DrawEmojiLine()
        {
            if (emojiLine == null || emojiLine.Length == 0) return;
            float now = Time.unscaledTime;
            if (now >= emojiLineUntil) { emojiLine = null; return; }
            float age = now - emojiLineStart;
            float fadeOut = Mathf.Clamp01((emojiLineUntil - now) / 0.5f);

            if (sEmojiWord == null) sEmojiWord = new GUIStyle(UIKit.Center) { fontSize = 40, fontStyle = FontStyle.Bold, wordWrap = false };
            int n = emojiLine.Length;
            const float gap = 44f, emojiSize = 78f, wordY = 950f;
            var widths = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                widths[i] = Mathf.Max(96f, sEmojiWord.CalcSize(new GUIContent(emojiLine[i].word)).x + 10f);
                total += widths[i] + (i > 0 ? gap : 0f);
            }

            float x = UIKit.RefW * 0.5f - total * 0.5f;
            var oldM = GUI.matrix; var oldC = GUI.color;
            for (int i = 0; i < n; i++)
            {
                float w = widths[i];
                float cx = x + w * 0.5f;
                x += w + gap;
                float e = Mathf.Clamp01((age - i * EmojiLineStep) / 0.32f);
                if (e <= 0f) continue;
                float a = Mathf.SmoothStep(0f, 1f, e) * fadeOut;

                // emoji: zıplayarak büyür, sonra hafifçe sallanır
                float pop = Mathf.SmoothStep(0.3f, 1f, e) + Mathf.Sin(e * Mathf.PI) * 0.22f;
                float s = emojiSize * pop;
                float bob = Mathf.Sin(age * 2.4f + i * 1.3f) * 4f;
                var c = new Vector2(cx, wordY - 58f + bob);
                var tex = EmojiTex(emojiLine[i].emoji);
                if (tex != null)
                {
                    GUI.matrix = oldM;
                    UIKit.RotateAround(Mathf.Sin(age * 1.8f + i) * 6f, c);
                    GUI.color = new Color(0f, 0f, 0f, 0.35f * a * oldC.a);
                    GUI.DrawTexture(new Rect(c.x - s * 0.5f + 3f, c.y - s * 0.5f + 4f, s, s), tex, ScaleMode.ScaleToFit, true);
                    GUI.color = new Color(oldC.r, oldC.g, oldC.b, oldC.a * a);
                    GUI.DrawTexture(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), tex, ScaleMode.ScaleToFit, true);
                    GUI.matrix = oldM;
                    GUI.color = oldC;
                }

                // kelime: aşağıdan kayarak gelir, koyu kenarlı beyaz
                float rise = (1f - Mathf.SmoothStep(0f, 1f, e)) * 18f;
                var wr = new Rect(cx - w * 0.5f - 20f, wordY + rise, w + 40f, 56f);
                var outline = new Color(0.08f, 0.05f, 0.03f, 0.9f * a);
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI * 0.25f;
                    UIKit.Print(new Rect(wr.x + Mathf.Cos(ang) * 2.5f, wr.y + Mathf.Sin(ang) * 2.5f, wr.width, wr.height), emojiLine[i].word, sEmojiWord, outline, false);
                }
                UIKit.Print(wr, emojiLine[i].word, sEmojiWord, new Color(1f, 1f, 1f, a), false);
            }
            GUI.matrix = oldM; GUI.color = oldC;
        }

        Texture2D EmojiTex(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (emojiTex.TryGetValue(id, out var t) && t != null) return t;
            return emojiTex[id] = Resources.Load<Texture2D>("Antjam/Emoji/emoji_" + id);
        }

        // ------------------------------------------------ Etkileşim ipucu: tuş + eylem
        static readonly Regex KeyRx = new Regex(@"^\s*\[([^\]]+)\]\s*(.*)$");

        void DrawPrompt()
        {
            if (string.IsNullOrEmpty(Prompt)) return;
            string key = "E", text = Prompt, hint = null;
            var m = KeyRx.Match(Prompt);
            if (m.Success)
            {
                string k = m.Groups[1].Value.Trim();
                text = m.Groups[2].Value.Trim();
                if (k.ToLowerInvariant().Contains("basılı")) { hint = "BASILI TUT"; k = k.Split(' ')[0]; }
                key = k;
            }
            // Karton etiket: sarı-beyaz kraft, kahve kenar, mürekkep yazı (takas balonuyla aynı dil)
            float bob = Mathf.Sin(T * 3f) * 3f;
            var st = St(sMid, 0, TextAnchor.MiddleLeft);
            float tw = st.CalcSize(new GUIContent(text)).x;
            float kw = Mathf.Max(52f, key.Length > 2 ? key.Length * 16f + 20f : 52f);
            float w = kw + 24 + tw + 40;
            var r = new Rect(UIKit.RefW * 0.5f - w * 0.5f, 720 + bob, w, 72);
            var mm = GUI.matrix;
            UIKit.RotateAround(-1.2f, r.center);
            CardboardKit.Card(new Rect(r.x + 4, r.y + 9, r.width, r.height), CardboardKit.Shadow, 18);
            CardboardKit.Card(new Rect(r.x, r.y + 5, r.width, r.height), CardboardKit.KraftDark, 18);
            CardboardKit.Card(r, Color.Lerp(CardboardKit.Paper, CardboardKit.Yellow, 0.35f), 18);
            // üst kenarda açık sarı kâğıt şeridi
            CardboardKit.Card(new Rect(r.x + 6, r.y + 5, r.width - 12, 10), new Color(1f, 1f, 0.95f, 0.55f), 5);
            UIKit.RoundFrame(r, CardboardKit.KraftDark, 18, 3f);
            CardboardKit.KeyCap(new Rect(r.x + 12, r.y + 10, kw, 52), key, HoldProgress);
            UIKit.Print(new Rect(r.x + kw + 28, r.y, tw + 20, r.height), text, st, CardboardKit.Ink, false);
            if (hint != null)
            {
                var hr = new Rect(r.x + 12, r.y - 32, 124, 26);
                bool holding = HoldProgress > 0f;
                CardboardKit.Card(new Rect(hr.x, hr.y + 3, hr.width, hr.height), CardboardKit.KraftDark, 8);
                CardboardKit.Card(hr, holding ? CardboardKit.Yellow : CardboardKit.Paper, 8);
                UIKit.RoundFrame(hr, CardboardKit.KraftDark, 8, 2f);
                UIKit.Print(hr, hint, St(sTiny, 13, TextAnchor.MiddleCenter), CardboardKit.Ink, false);
            }
            GUI.matrix = mm;
        }

        // ------------------------------------------------ Zıplayan yazılar
        Texture2D bonkArt, takeoffArt, stallArt;

        void Awake()
        {
            eventTitleLetters = Resources.Load<Texture2D>("Antjam/UI/event_letters_title");
            eventCaptionLetters = Resources.Load<Texture2D>("Antjam/UI/event_letters_caption");
            bonkArt = Resources.Load<Texture2D>("Antjam/UI/reaction_bonk");
            takeoffArt = Resources.Load<Texture2D>("Antjam/UI/reaction_havalan");
            stallArt = Resources.Load<Texture2D>("Antjam/UI/reaction_stall");
        }

        static void DrawReaction(Texture2D art, Rect area, float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
            GUI.DrawTexture(area, art, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        void DrawFloaters()
        {
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                float age = T - f.born;
                if (age > 1.6f) { floaters.RemoveAt(i); continue; }
                if (cam == null || !UIKit.WorldToGUI(cam, f.world + Vector3.up * (0.6f + age * 0.9f), out Vector2 g)) continue;
                float sc = Punch(age, f.big ? 0.7f : 0.45f);
                float a = 1f - Mathf.Clamp01((age - 1f) / 0.6f);
                sFloat.fontSize = Mathf.RoundToInt((f.big ? 54 : 32) * sc);
                var m = GUI.matrix;
                UIKit.RotateAround(f.jitter * (f.big ? 10f : 5f) * Mathf.Exp(-age * 3f), g);
                var r = new Rect(g.x - 250, g.y - 40, 500, 80);
                if (f.big && f.text == "BONK!" && bonkArt != null)
                    DrawReaction(bonkArt, new Rect(g.x - 115 * sc, g.y - 36 * sc, 230 * sc, 72 * sc), a);
                else UIKit.Print(r, f.text, sFloat, new Color(1, 1, 1, a));
                GUI.matrix = m;
            }
        }

        // ------------------------------------------------ Olay duyurusu: eğik bant
        const string CardLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZÇĞİÖŞÜÂabcdefghijklmnopqrstuvwxyzçğıöşüâ0123456789!?.:,;-…' ";
        static readonly byte[] CardWidths = { 76, 66, 69, 66, 61, 56, 72, 68, 29, 59, 74, 58, 78, 68, 73, 62, 75, 70, 65, 67, 68, 76, 95, 76, 76, 68, 69, 72, 29, 73, 65, 68, 76, 61, 58, 61, 58, 61, 45, 59, 57, 27, 37, 61, 27, 84, 57, 61, 58, 58, 45, 57, 43, 57, 62, 90, 66, 62, 54, 61, 59, 27, 61, 57, 57, 61, 60, 45, 61, 60, 63, 60, 60, 59, 60, 60, 28, 56, 28, 28, 28, 28, 35, 84, 27, 23 };
        Texture2D eventTitleLetters, eventCaptionLetters;

        void DrawCardboardLettering(Rect area, string text, GUIStyle style, bool heading)
        {
            if (string.IsNullOrEmpty(text)) return;
            var atlas = heading ? eventTitleLetters : eventCaptionLetters;
            float total = 0f;
            foreach (char ch in text)
            {
                int index = CardLetters.IndexOf(ch);
                if (atlas == null || index < 0)
                {
                    UIKit.Print(area, text, style, Color.white);
                    return;
                }
                total += CardWidths[index];
            }
            float scale = Mathf.Min(style.fontSize / 78f, area.width / total);
            float x = area.center.x - total * scale * 0.5f;
            float y = area.center.y - 60f * scale;
            foreach (char ch in text)
            {
                int i = CardLetters.IndexOf(ch);
                float width = CardWidths[i];
                if (ch != ' ')
                {
                    var uv = new Rect((i % 16) / 16f, 1f - (i / 16 + 1) / 6f, width / 1536f, 1f / 6f);
                    GUI.DrawTextureWithTexCoords(new Rect(x, y, width * scale, 120f * scale), atlas, uv, true);
                }
                x += width * scale;
            }
        }
        void DrawBanner()
        {
            float b = T - bannerStart;
            if (b >= 4.6f || string.IsNullOrEmpty(bannerTitle)) return;
            float inK = Mathf.Clamp01(b / 0.3f);
            float ease = 1f - Mathf.Pow(1f - inK, 3f);
            float outK = Mathf.Clamp01((b - 3.9f) / 0.7f);
            float a = 1f - outK;
            float slide = (1f - ease) * -UIKit.RefW + outK * UIKit.RefW * 0.4f;

            var m = GUI.matrix;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, a);
            UIKit.RotateAround(-3f, new Vector2(UIKit.RefW * 0.5f, 240));
            sBannerTitle.fontSize = Mathf.RoundToInt(66 * (b < 0.9f ? Punch(Mathf.Max(0f, b - 0.15f), 0.25f) : 1f));
            DrawCardboardLettering(new Rect(slide, 190, UIKit.RefW, 76), bannerTitle, sBannerTitle, true);
            DrawCardboardLettering(new Rect(UIKit.RefW * 0.5f - 640 + slide, 262, 1280, 40), bannerSub, sBannerSub, false);
            GUI.matrix = m;
            GUI.color = old;
        }

        // ------------------------------------------------ Bildirim (üst orta)
        void DrawToast()
        {
            if (T >= toastUntil || string.IsNullOrEmpty(toast)) return;
            float inT = Mathf.Clamp01((T - toastStart) / 0.3f);
            float ease = 1f - Mathf.Pow(1f - inT, 3f);
            float outT = Mathf.Clamp01((toastUntil - T) / 0.4f);
            float w = sSmall.CalcSize(new GUIContent(toast)).x + 90;
            var r = new Rect(UIKit.RefW * 0.5f - w * 0.5f, -60 + ease * 84, w, 50);
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, outT);
            UIKit.Round(r, new Color(0.04f, 0.04f, 0.04f, 0.88f), 25);
            float pop = Punch(T - toastStart, 0.5f);
            UIKit.Circle(new Vector2(r.x + 28, r.center.y), 9 * pop, UIKit.KiwiRed);
            UIKit.Print(new Rect(r.x + 50, r.y, w - 60, r.height), toast, St(sSmall, 0, TextAnchor.MiddleLeft), Color.white, false);
            GUI.color = old;
        }

        // ------------------------------------------------ Ortadaki mesaj
        void DrawMessage()
        {
            if (T >= messageUntil || string.IsNullOrEmpty(message)) return;
            float age = T - messageStart;
            float a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((messageUntil - T) / 0.4f);
            var st = new GUIStyle(UIKit.Center) { fontSize = 28, fontStyle = FontStyle.Bold };
            var size = st.CalcHeight(new GUIContent(message), 1000);
            var r = new Rect(UIKit.RefW * 0.5f - 540, 96, 1080, size + 30);
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, a);
            float tw = Mathf.Min(1080, st.CalcSize(new GUIContent(message)).x + 80);
            UIKit.Round(new Rect(UIKit.RefW * 0.5f - tw * 0.5f, r.y, tw, r.height), new Color(0, 0, 0, 0.5f), 20);
            UIKit.Print(r, message, st, Color.white);
            GUI.color = old;
        }

        // ------------------------------------------------ Yardım ve duraklatma
        void DrawHelp()
        {
            var r = new Rect(UIKit.RefW - 620, UIKit.RefH - 860, 590, 830);
            UIKit.Round(r, new Color(0.03f, 0.03f, 0.03f, 0.9f), 18);
            UIKit.Rect(new Rect(r.x + 24, r.y + 64, 60, 4), UIKit.KiwiRed);
            UIKit.Print(new Rect(r.x + 24, r.y + 14, 400, 46), "KONTROLLER", sBig, Color.white, false);
            GUI.Label(new Rect(r.x + 24, r.y + 84, r.width - 48, r.height - 100),
                "<b>Fare</b>  etrafa bak (havada bırakınca arkaya döner)\n\n" +
                "<b>Malzeme</b>\nAğaç: E basılı → odun · Hurda: E → metal · Saz: E basılı → kumaş · Kiwi: E → takas\n" +
                "Sol tık: gagala (ağaç 4, saz 2, hurda 2 vuruşta toplanır)\n\n" +
                "<b>Yerde</b>\nW/A/S/D yürü · Shift koş · Space zıpla · E tezgâh\nKoşu hızlanınca Space: havalan\n\n" +
                "<b>Duvar koşusu</b>\nDuvarın yanına zıpla: duvarda koş, hızlan · Space: sıçra\n\n" +
                "<b>Havada</b>\nFare/W/S burun · A/D yatış · Space çırp\nShift basılı: kanatları kapat · bırak: yukarı fırla\n" +
                "Fare modu: W itki · S / sağ tık fren-süzül · Sol tık hedef kilitle\nKlavye modu: Q itki · Sağ tık fren-süzül\n\n" +
                "<b>Emoji</b>  1 el sallama · 2 kalp · 3 kahkaha · 4 soru · 5 müzik (kiwiler cevap verir)\n\n" +
                "R son tezgâh · Esc menü · F1 kapat · F2 fare/klavye modu · F3 kiwi dansı · F4 sınırsız malzeme · F5 sınırsız kanat · F6 en üst checkpoint",
                new GUIStyle(UIKit.Small) { richText = true, normal = { textColor = UIKit.Text } });
        }

        Texture2D pauseTitle, resumeArt, benchArt, pauseSettingsArt, mainMenuArt;

        static bool PauseButton(Rect hit, Texture2D art, string label)
        {
            if (art == null) return GUI.Button(hit, label, UIKit.Button);
            float height = hit.Contains(Event.current.mousePosition) ? 56f : 51f;
            float width = Mathf.Min(hit.width, height * art.width / art.height);
            var rect = new Rect(hit.center.x - width / 2f, hit.center.y - height / 2f, width, height);
            DrawHudIcon(rect, art);
            return GUI.Button(hit, GUIContent.none, GUIStyle.none);
        }

        void DrawPause()
        {
            UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, 0.6f));
            float cx = UIKit.RefW * 0.5f;
            if (SettingsMenu.Draw()) return;
            if (pauseTitle == null)
            {
                pauseTitle = Resources.Load<Texture2D>("Antjam/UI/pause_paused");
                resumeArt = Resources.Load<Texture2D>("Antjam/UI/pause_resume");
                benchArt = Resources.Load<Texture2D>("Antjam/UI/pause_bench");
                pauseSettingsArt = Resources.Load<Texture2D>("Antjam/UI/menu_settings");
                mainMenuArt = Resources.Load<Texture2D>("Antjam/UI/pause_main");
            }
            var heading = new Rect(cx - 370, 298, 740, 106);
            if (pauseTitle != null) DrawHudIcon(heading, pauseTitle);
            else UIKit.Shadowed(heading, "DURAKLATILDI", UIKit.Huge);
            if (PauseButton(new Rect(cx - 200, 460, 400, 70), resumeArt, "Devam")) game.Resume();
            if (PauseButton(new Rect(cx - 200, 550, 400, 70), benchArt, "Son tezgâha dön")) { game.Resume(); game.Respawn(); }
            if (PauseButton(new Rect(cx - 200, 640, 400, 70), pauseSettingsArt, "Ayarlar")) SettingsMenu.Open();
            if (PauseButton(new Rect(cx - 200, 730, 400, 70), mainMenuArt, "Ana menü")) game.BackToMenu();
        }

        // ------------------------------------------------ Yardımcı
        static void Chevron(Vector2 p, float s, bool up, Color c, float width)
        {
            float dy = up ? s * 0.6f : -s * 0.6f;
            UIKit.Line(new Vector2(p.x - s, p.y + dy), p, c, width);
            UIKit.Line(new Vector2(p.x + s, p.y + dy), p, c, width);
        }
    }
}
