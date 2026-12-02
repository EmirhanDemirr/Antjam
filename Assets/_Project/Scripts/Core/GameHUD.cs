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

        void Styles()
        {
            if (sBig != null) return;
            sBig = new GUIStyle(UIKit.Label) { fontSize = 40, fontStyle = FontStyle.Bold, wordWrap = false };
            sMid = new GUIStyle(UIKit.Label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = false };
            sSmall = new GUIStyle(UIKit.Label) { fontSize = 20, wordWrap = false };
            sTiny = new GUIStyle(UIKit.Label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = false };
            sRight = new GUIStyle(sTiny) { alignment = TextAnchor.MiddleRight };
            sCenterBig = new GUIStyle(sBig) { alignment = TextAnchor.MiddleCenter };
            sCenterMid = new GUIStyle(sMid) { alignment = TextAnchor.MiddleCenter };
            sCenterSmall = new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            sFloat = new GUIStyle(sMid) { alignment = TextAnchor.MiddleCenter };
            sBannerTitle = new GUIStyle(sBig) { fontSize = 66, alignment = TextAnchor.MiddleCenter };
            sBannerSub = new GUIStyle(sSmall) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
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
                DrawMoveCue();
                DrawPrompt();
                DrawFloaters();
                DrawBanner();
                DrawToast();

                // F1 ipucu: küçük tuş
                if (!showHelp)
                {
                    UIKit.KeyCap(new Rect(UIKit.RefW - 210, UIKit.RefH - 62, 44, 40), "F1");
                    UIKit.Print(new Rect(UIKit.RefW - 156, UIKit.RefH - 62, 150, 40), "kontroller", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleLeft }, new Color(1, 1, 1, 0.6f));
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

            // Arka gölge şeridi
            UIKit.Round(new Rect(x - 22, MeterTop - 70, 44, MeterBottom - MeterTop + 120), new Color(0, 0, 0, 0.35f), 22);

            // Çıkış: parlayan açıklık
            float glow = 0.6f + 0.4f * Pulse(2.2f);
            UIKit.Circle(new Vector2(x, MeterTop - 34), 20 + 4 * glow, new Color(1, 1, 1, 0.12f * glow));
            UIKit.Circle(new Vector2(x, MeterTop - 34), 14, new Color(1, 1, 1, 0.95f));
            UIKit.Ring(new Vector2(x, MeterTop - 34), 19, new Color(1, 1, 1, 0.5f), 2);
            UIKit.Print(new Rect(x + 30, MeterTop - 52, 220, 36), "ÇIKIŞ  " + exit.ToString("0") + " m", sTiny, new Color(1, 1, 1, 0.85f));

            // Ray: altı dolu (çıkılan), üstü boş
            float y = MeterY(altShown, exit);
            UIKit.Round(new Rect(x - 3, MeterTop, 6, MeterBottom - MeterTop), new Color(1, 1, 1, 0.16f), 3);
            UIKit.Round(new Rect(x - 3, y, 6, MeterBottom - y), new Color(1, 1, 1, 0.85f), 3);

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
                GUIUtility.RotateAroundPivot(45f, new Vector2(x - 16, wy));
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
            UIKit.Circle(mk, 17, new Color(0, 0, 0, 0.5f));
            UIKit.Circle(mk, 14, Color.white);
            UIKit.Circle(mk, 10, UIKit.KiwiRed);
            if (rising)
            {
                for (int i = 0; i < 3; i++)
                {
                    float k = (T * 2.2f + i / 3f) % 1f;
                    Chevron(new Vector2(x, y - 24 - k * 26), 8, true, new Color(1, 1, 1, (1f - k) * 0.9f), 3);
                }
            }

            // Yükseklik etiketi: işaretin yanında hap
            var pill = new Rect(x + 26, y - 22, 116, 44);
            UIKit.Round(pill, new Color(0.04f, 0.04f, 0.04f, 0.85f), 22);
            UIKit.Print(new Rect(pill.x + 14, pill.y, 70, pill.height), altShown.ToString("0"), new GUIStyle(sMid) { fontSize = 30, alignment = TextAnchor.MiddleRight }, Color.white, false);
            UIKit.Print(new Rect(pill.x + 86, pill.y + 4, 30, pill.height), "m", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleLeft }, new Color(1, 1, 1, 0.6f), false);

            // Yeni zirve
            float ra = T - recordAt;
            if (ra < 1.8f)
            {
                float a = 1f - Mathf.Clamp01((ra - 1.2f) / 0.6f);
                var st = new GUIStyle(sMid) { fontSize = Mathf.RoundToInt(26 * Punch(ra, 0.5f)) };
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

            // Pusula
            var c = new Vector2(x0 + 40, y0 + 46);
            Vector3 w = kiwi.Wind;
            UIKit.Circle(c, 40, new Color(0.04f, 0.04f, 0.04f, 0.8f));
            UIKit.Ring(c, 40, new Color(1, 1, 1, 0.35f), 2);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                UIKit.Line(c + d * 33, c + d * (i % 2 == 0 ? 38 : 36), new Color(1, 1, 1, 0.35f), 2);
            }
            var flat = new Vector3(w.x, 0, w.z);
            if (flat.magnitude > 0.4f && cam != null)
            {
                var fwd = cam.transform.forward; fwd.y = 0;
                float ang = Vector3.SignedAngle(fwd.sqrMagnitude > 0.01f ? fwd : Vector3.forward, flat, Vector3.up) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
                float len = Mathf.Lerp(14f, 28f, Mathf.Clamp01(flat.magnitude / 12f));
                var tip = c + d * len;
                var side = new Vector2(-d.y, d.x);
                UIKit.Line(c - d * len * 0.6f, tip, Color.white, 4);
                UIKit.Line(tip, tip - d * 10 + side * 8, Color.white, 4);
                UIKit.Line(tip, tip - d * 10 - side * 8, Color.white, 4);
            }
            UIKit.Circle(c, 5, Color.white);

            // Başlık + hız
            UIKit.Print(new Rect(x0 + 96, y0 + 2, 420, 50), mode, sBig, Color.white);
            bool air = kiwi.CurrentMode == KiwiController.Mode.Air || kiwi.CurrentMode == KiwiController.Mode.WallRun;
            if (air)
            {
                float spd = kiwi.CurrentMode == KiwiController.Mode.WallRun ? kiwi.WallRunSpeed : kiwi.Airspeed;
                float wMode = sBig.CalcSize(new GUIContent(mode)).x;
                UIKit.Print(new Rect(x0 + 112 + wMode, y0 + 2, 120, 50), spd.ToString("0"), new GUIStyle(sBig) { fontSize = 40 }, new Color(1, 1, 1, 0.55f));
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
            UIKit.Print(new Rect(pill.x + 40, pill.y, pill.width - 44, pill.height), label, new GUIStyle(sTiny) { alignment = TextAnchor.MiddleLeft }, fg, false);
        }

        // ------------------------------------------------ Kanat kartı
        void DrawWingCard()
        {
            if (wingAlpha <= 0.01f || kiwi.Design == null) return;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, wingAlpha);
            float x = 120f, y = 140f;
            var card = new Rect(x, y, 330, 92);
            UIKit.Round(card, new Color(0.04f, 0.04f, 0.04f, 0.78f), 14);

            var s = kiwi.Stats;
            float hp01 = kiwi.WingHP / Mathf.Max(1f, s.maxHP);
            if (kiwi.WingsBroken)
            {
                var b = new Rect(x + 16, y + 12, 110, 30);
                UIKit.Round(b, UIKit.KiwiRed, 15);
                UIKit.Print(b, "KIRIK", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter }, Color.white, false);
                UIKit.Print(new Rect(x + 136, y + 12, 190, 30), "tezgâhta onar", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleLeft }, new Color(1, 1, 1, 0.6f), false);
            }
            else
            {
                UIKit.Print(new Rect(x + 16, y + 10, 80, 30), "KANAT", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleLeft }, new Color(1, 1, 1, 0.6f), false);
                const int segs = 10;
                bool low = hp01 < 0.3f;
                for (int i = 0; i < segs; i++)
                {
                    float f = Mathf.Clamp01(hp01 * segs - i);
                    var r = new Rect(x + 96 + i * 22, y + 16, 18, 18);
                    UIKit.Round(r, new Color(1, 1, 1, 0.12f), 4);
                    if (f > 0f)
                    {
                        Color col = low ? Color.Lerp(UIKit.KiwiRed, Color.white, Pulse(8f) * 0.5f) : Color.white;
                        UIKit.Round(new Rect(r.x, r.y, r.width * f, r.height), col, 4);
                    }
                }
            }

            // Çırpma: noktalar (dolarken halka)
            UIKit.Print(new Rect(x + 16, y + 50, 80, 30), "ÇIRPMA", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleLeft }, new Color(1, 1, 1, 0.6f), false);
            for (int i = 0; i < kiwi.maxFlaps; i++)
            {
                float fill = Mathf.Clamp01(kiwi.Flaps - i);
                var c = new Vector2(x + 110 + i * 34, y + 65);
                UIKit.Ring(c, 12, new Color(1, 1, 1, 0.35f), 2);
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
                UIKit.Print(tag, "SINIRSIZ MALZEME · F4", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter, fontSize = 14 }, Color.black, false);
            }

            string[] names = { "ODUN", "METAL", "KUMAŞ" };
            for (int i = 0; i < 3; i++)
            {
                float age = T - resPop[i];
                float sc = age < 1f ? Punch(age, 0.3f) : 1f;
                var r = new Rect(x + i * 176, y, 164, 76);
                UIKit.Round(r, new Color(0.04f, 0.04f, 0.04f, 0.8f), 38);
                var c = new Vector2(r.x + 38, r.center.y);
                UIKit.Circle(c, 30 * sc, age < 0.4f ? UIKit.KiwiRed : new Color(0.16f, 0.16f, 0.16f));
                ResourceIcon(i, c, 20 * sc);
                string n = Survival.Inventory.Unlimited ? "99+" : inv.Get((Survival.Resource)i).ToString();
                var st = new GUIStyle(sMid) { fontSize = Mathf.RoundToInt(30 * sc), alignment = TextAnchor.MiddleLeft };
                UIKit.Print(new Rect(r.x + 78, r.y + 6, 90, 40), n, st, Color.white, false);
                UIKit.Print(new Rect(r.x + 78, r.y + 40, 90, 24), names[i], new GUIStyle(sTiny) { fontSize = 13, alignment = TextAnchor.MiddleLeft }, new Color(1, 1, 1, 0.5f), false);
            }

            // Kazanç: rozetin üstünden yükselen "+3"
            for (int k = resGains.Count - 1; k >= 0; k--)
            {
                var g = resGains[k];
                float age = T - g.born;
                if (age > 1.2f) { resGains.RemoveAt(k); continue; }
                var st = new GUIStyle(sMid) { fontSize = Mathf.RoundToInt(28 * Punch(age, 0.4f)), alignment = TextAnchor.MiddleCenter };
                UIKit.Print(new Rect(x + g.res * 176 + 8, y - 30 - age * 50, 64, 40), "+" + g.amount, st, new Color(1, 1, 1, 1f - Mathf.Clamp01((age - 0.8f) / 0.4f)));
            }
            GUI.color = old;
        }

        /// <summary>Basit vektör ikonlar: kütük, dişli, kumaş rulosu.</summary>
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
                    UIKit.Print(new Rect(cx - 40, y - 4, 320, 48), "HAVALAN!", new GUIStyle(sBig) { fontSize = Mathf.RoundToInt(38 * sc) }, Color.white);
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
                UIKit.Print(new Rect(cx - 96, y, 420, 48), "bırak → YUKARI FIRLA", new GUIStyle(sBig) { fontSize = 34 }, Color.white);
            }

            if (kiwi.CurrentMode == KiwiController.Mode.Air && kiwi.Stalled)
            {
                float p = Pulse(12f);
                var band = new Rect(cx - 330, 300, 660, 70);
                UIKit.Round(band, Color.Lerp(new Color(0, 0, 0, 0.75f), new Color(UIKit.KiwiRed.r, UIKit.KiwiRed.g, UIKit.KiwiRed.b, 0.85f), p), 35);
                UIKit.Print(new Rect(band.x, band.y, band.width - 150, band.height), "STALL!", new GUIStyle(sBig) { alignment = TextAnchor.MiddleCenter, fontSize = 44 }, Color.white, false);
                UIKit.KeyCap(new Rect(band.xMax - 190, band.y + 12, 46, 46), "W");
                UIKit.Print(new Rect(band.xMax - 136, band.y, 130, band.height), "burnu indir", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleLeft }, Color.white, false);
            }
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
            float bob = Mathf.Sin(T * 3f) * 3f;
            var st = new GUIStyle(sMid) { alignment = TextAnchor.MiddleLeft };
            float tw = st.CalcSize(new GUIContent(text)).x;
            float w = 76 + tw + 40;
            var r = new Rect(UIKit.RefW * 0.5f - w * 0.5f, 720 + bob, w, 72);
            UIKit.Round(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.35f), 36);
            UIKit.Round(r, new Color(0.04f, 0.04f, 0.04f, 0.88f), 36);
            UIKit.KeyCap(new Rect(r.x + 12, r.y + 10, 52, 52), key, HoldProgress);
            UIKit.Print(new Rect(r.x + 80, r.y, tw + 20, r.height), text, st, Color.white, false);
            if (hint != null)
            {
                var hr = new Rect(r.x + 12, r.y - 30, 120, 24);
                UIKit.Round(hr, HoldProgress > 0f ? UIKit.KiwiRed : new Color(1, 1, 1, 0.9f), 12);
                UIKit.Print(hr, hint, new GUIStyle(sTiny) { fontSize = 13, alignment = TextAnchor.MiddleCenter }, HoldProgress > 0f ? Color.white : Color.black, false);
            }
        }

        // ------------------------------------------------ Zıplayan yazılar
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
                GUIUtility.RotateAroundPivot(f.jitter * (f.big ? 10f : 5f) * Mathf.Exp(-age * 3f), g);
                var r = new Rect(g.x - 250, g.y - 40, 500, 80);
                if (f.big)
                {
                    // kırmızı gölge + beyaz yazı: çizgi roman "BONK!"
                    UIKit.Print(new Rect(r.x + 4, r.y + 4, r.width, r.height), f.text, sFloat, new Color(UIKit.KiwiRed.r, UIKit.KiwiRed.g, UIKit.KiwiRed.b, a), false);
                    UIKit.Print(r, f.text, sFloat, new Color(1, 1, 1, a), false);
                }
                else UIKit.Print(r, f.text, sFloat, new Color(1, 1, 1, a));
                GUI.matrix = m;
            }
        }

        // ------------------------------------------------ Olay duyurusu: eğik bant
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
            GUIUtility.RotateAroundPivot(-3f, new Vector2(UIKit.RefW * 0.5f, 240));
            var band = new Rect(-200 + slide, 180, UIKit.RefW + 400, 130);
            UIKit.Rect(band, new Color(0.02f, 0.02f, 0.02f, 0.88f));
            UIKit.Rect(new Rect(band.x, band.y, band.width, 6), UIKit.KiwiRed);
            UIKit.Rect(new Rect(band.x, band.yMax - 3, band.width, 3), new Color(1, 1, 1, 0.6f));
            sBannerTitle.fontSize = Mathf.RoundToInt(66 * (b < 0.9f ? Punch(Mathf.Max(0f, b - 0.15f), 0.25f) : 1f));
            UIKit.Print(new Rect(slide, 190, UIKit.RefW, 76), bannerTitle, sBannerTitle, Color.white);
            UIKit.Print(new Rect(UIKit.RefW * 0.5f - 640 + slide, 262, 1280, 40), bannerSub, sBannerSub, new Color(1, 1, 1, 0.8f), false);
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
            UIKit.Print(new Rect(r.x + 50, r.y, w - 60, r.height), toast, new GUIStyle(sSmall) { alignment = TextAnchor.MiddleLeft }, Color.white, false);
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
                "R son tezgâh · Esc menü · F1 kapat · F2 fare/klavye modu · F3 renk filtresi · F4 sınırsız malzeme",
                new GUIStyle(UIKit.Small) { richText = true, normal = { textColor = UIKit.Text } });
        }

        void DrawPause()
        {
            UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, 0.6f));
            float cx = UIKit.RefW * 0.5f;
            if (SettingsMenu.Draw()) return;
            UIKit.Shadowed(new Rect(0, 300, UIKit.RefW, 100), "DURAKLATILDI", UIKit.Huge);
            UIKit.Rect(new Rect(cx - 50, 405, 100, 5), UIKit.KiwiRed);
            if (GUI.Button(new Rect(cx - 200, 460, 400, 70), "Devam", UIKit.Button)) game.Resume();
            if (GUI.Button(new Rect(cx - 200, 550, 400, 70), "Son tezgâha dön", UIKit.Button)) { game.Resume(); game.Respawn(); }
            if (GUI.Button(new Rect(cx - 200, 640, 400, 70), "Ayarlar", UIKit.Button)) SettingsMenu.Open();
            if (GUI.Button(new Rect(cx - 200, 730, 400, 70), "Ana menü", UIKit.Button)) game.BackToMenu();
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
