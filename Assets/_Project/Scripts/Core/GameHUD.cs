using System.Collections;
using Antjam.Flight;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Core
{
    /// <summary>Oyun içi arayüz (IMGUI prototip): yükseklik, hız, kanat durumu, ipuçları, altyazı, pause, final.</summary>
    public class GameHUD : MonoBehaviour
    {
        public GameManager game;
        public KiwiController kiwi;
        public Camera cam;

        public string Prompt { get; set; }
        public bool ShowPause { get; set; }
        public string BigText { get; set; }
        public string BigSubText { get; set; }

        string message; float messageUntil;
        string subtitle; float subtitleUntil;
        float fade, flash;
        Transform labelTarget; string labelText;
        bool showHelp;

        public void ShowMessage(string text, float seconds) { message = text; messageUntil = Time.unscaledTime + seconds; }
        public void ShowSubtitle(string text, float seconds) { subtitle = text; subtitleUntil = Time.unscaledTime + seconds; }
        public void TrackLabel(Transform t, string text) { labelTarget = t; labelText = text; }
        public void Flash() { flash = 1f; }
        public void SetFade(float alpha) { fade = Mathf.Clamp01(alpha); }

        // ---------------------------------------------------------------- Hayatta kalma arayüzü
        /// <summary>E basılı tutma ilerlemesi (0 = gizli)</summary>
        public float HoldProgress { get; set; }

        struct Floater { public Vector3 world; public string text; public float born; public bool big; }
        readonly System.Collections.Generic.List<Floater> floaters = new System.Collections.Generic.List<Floater>();
        /// <summary>Dünyada yükselip kaybolan yazı ("+3 Odun", "BONK!")</summary>
        public void FloatText(Vector3 world, string text, bool big = false)
        {
            floaters.Add(new Floater { world = world, text = text, born = Time.unscaledTime, big = big });
            if (floaters.Count > 24) floaters.RemoveAt(0);
        }

        string bannerTitle, bannerSub; float bannerStart = -10f;
        /// <summary>Rastgele olay duyurusu (ekran ortası üstü, büyük)</summary>
        public void ShowBanner(string title, string sub) { bannerTitle = title; bannerSub = sub; bannerStart = Time.unscaledTime; }

        void DrawSurvival()
        {
            var inv = Survival.Inventory.Instance;
            if (inv != null)
            {
                float y = kiwi != null && kiwi.Design != null ? 360f : 235f;
                var r = new Rect(30, y, 420, 62);
                UIKit.PanelBox(r);
                var st = new GUIStyle(UIKit.Label) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(r, $"Odun  {inv.Get(Survival.Resource.Wood)}     Metal  {inv.Get(Survival.Resource.Metal)}     Kumaş  {inv.Get(Survival.Resource.Fabric)}", st);
            }

            if (HoldProgress > 0f)
                UIKit.Bar(new Rect(UIKit.RefW * 0.5f - 200, 896, 400, 12), HoldProgress, UIKit.Accent);

            // Süzülen yazılar
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                float age = Time.unscaledTime - f.born;
                if (age > 1.6f) { floaters.RemoveAt(i); continue; }
                if (cam == null || !UIKit.WorldToGUI(cam, f.world + Vector3.up * (0.6f + age * 0.9f), out Vector2 g)) continue;
                var st = new GUIStyle(UIKit.Center) { fontSize = f.big ? 46 : 30, fontStyle = FontStyle.Bold };
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, 1f - Mathf.Clamp01((age - 1f) / 0.6f));
                UIKit.Shadowed(new Rect(g.x - 200, g.y - 30, 400, 60), f.text, st);
                GUI.color = old;
            }

            // Olay duyurusu
            float b = Time.unscaledTime - bannerStart;
            if (b < 4.5f && !string.IsNullOrEmpty(bannerTitle))
            {
                float a = Mathf.Clamp01(b / 0.25f) * (1f - Mathf.Clamp01((b - 3.8f) / 0.7f));
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, a);
                UIKit.Rect(new Rect(0, 170, UIKit.RefW, 150), new Color(0, 0, 0, 0.55f));
                UIKit.Rect(new Rect(UIKit.RefW * 0.5f - 60, 182, 120, 5), new Color(0.78f, 0.07f, 0.06f));
                var t = new GUIStyle(UIKit.Center) { fontSize = 56, fontStyle = FontStyle.Bold };
                UIKit.Shadowed(new Rect(0, 192, UIKit.RefW, 70), bannerTitle, t);
                GUI.Label(new Rect(UIKit.RefW * 0.5f - 600, 262, 1200, 44), bannerSub, UIKit.Center);
                GUI.color = old;
            }
        }

        string toast; float toastUntil, toastStart;
        /// <summary>Sağ üstte kısa bildirim (yeni kiwi düştü vb.)</summary>
        public void ShowToast(string text, float seconds) { toast = text; toastStart = Time.unscaledTime; toastUntil = toastStart + seconds; }

        public IEnumerator FadeTo(float target, float seconds)
        {
            float start = fade, t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; fade = Mathf.Lerp(start, target, t / seconds); yield return null; }
            fade = target;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 2.5f);
        }

        void OnGUI()
        {
            UIKit.Begin();
            var state = game != null ? game.CurrentState : GameManager.State.Play;

            if (state == GameManager.State.Play || state == GameManager.State.Paused)
            {
                DrawFlightPanel();
                DrawWingPanel();
                DrawSurvival();
                if (!string.IsNullOrEmpty(Prompt))
                {
                    var r = new Rect(UIKit.RefW * 0.5f - 300, 820, 600, 64);
                    UIKit.PanelBox(r);
                    GUI.Label(r, Prompt, UIKit.Center);
                }
                GUI.Label(new Rect(UIKit.RefW - 380, UIKit.RefH - 50, 360, 40), showHelp ? "" : "F1: kontroller", UIKit.Small);
                if (showHelp) DrawHelp();
            }

            if (Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(message))
            {
                var r = new Rect(UIKit.RefW * 0.5f - 520, 60, 1040, 110);
                var st = new GUIStyle(UIKit.Center) { fontSize = 28, fontStyle = FontStyle.Bold };
                UIKit.Shadowed(r, message, st);
            }

            if ((state == GameManager.State.Play || state == GameManager.State.Paused) && Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
            {
                // Sağdan kayarak gelir, sonunda solar
                float inT = Mathf.Clamp01((Time.unscaledTime - toastStart) / 0.25f);
                float outT = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.4f);
                float x = UIKit.RefW - 30 - 560 + (1f - inT) * 600f;
                var r = new Rect(x, 30, 560, 56);
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, outT);
                UIKit.PanelBox(r);
                UIKit.Rect(new Rect(r.x, r.y, 6, r.height), new Color(0.78f, 0.07f, 0.06f)); // kiwi kırmızısı şerit
                GUI.Label(new Rect(r.x + 22, r.y + 12, r.width - 30, 36), toast, UIKit.Label);
                GUI.color = old;
            }

            if (Time.unscaledTime < subtitleUntil && !string.IsNullOrEmpty(subtitle))
            {
                var r = new Rect(UIKit.RefW * 0.5f - 700, 930, 1400, 70);
                var st = new GUIStyle(UIKit.Center) { fontSize = 32, fontStyle = FontStyle.Italic };
                UIKit.Shadowed(r, subtitle, st);
            }

            if (labelTarget != null && cam != null && UIKit.WorldToGUI(cam, labelTarget.position + Vector3.up * 0.9f, out Vector2 g))
            {
                var r = new Rect(g.x - 110, g.y - 40, 220, 44);
                UIKit.Rect(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Color.white);
                UIKit.Rect(r, Color.black);
                var st = new GUIStyle(UIKit.Center) { fontSize = 26, fontStyle = FontStyle.Bold };
                GUI.Label(r, labelText, st);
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

        void DrawFlightPanel()
        {
            if (kiwi == null) return;
            var r = new Rect(30, 30, 420, 190);
            UIKit.PanelBox(r);
            float alt = kiwi.transform.position.y;
            float exit = game != null ? game.exitHeight : 214f;
            GUI.Label(new Rect(50, 42, 380, 34), $"Yükseklik  {alt:0} m  /  {exit:0} m", UIKit.Label);
            UIKit.Bar(new Rect(50, 82, 380, 14), alt / exit, UIKit.Accent);

            bool air = kiwi.CurrentMode == KiwiController.Mode.Air;
            string speed = air ? $"Hava hızı  {kiwi.Airspeed:0.0} m/s" : ModeName(kiwi.CurrentMode);
            GUI.Label(new Rect(50, 108, 380, 34), speed, UIKit.Label);
            Vector3 w = kiwi.Wind;
            string windTxt = w.y > 1.5f ? "Yükselen akım ↑" : w.y < -1.5f ? "Çöken akım ↓" : "Yatay rüzgâr";
            GUI.Label(new Rect(50, 145, 380, 34), $"Rüzgâr  {w.magnitude:0.0} m/s  ·  {windTxt}", UIKit.Small);

            if (kiwi.CurrentMode == KiwiController.Mode.Ground && kiwi.SprintFactor > 0.05f)
            {
                var st = new GUIStyle(UIKit.Center) { fontSize = 28, fontStyle = FontStyle.Bold };
                bool ready = kiwi.LaunchReady;
                UIKit.Bar(new Rect(UIKit.RefW * 0.5f - 160, 812, 320, 10), kiwi.SprintFactor, ready ? UIKit.Accent : UIKit.Muted);
                UIKit.Shadowed(new Rect(0, 760, UIKit.RefW, 44), ready ? "HAZIR — Space: havalan!" : "KOŞU", st);
            }
            else if (kiwi.IsWallRunning)
            {
                var st = new GUIStyle(UIKit.Center) { fontSize = 30, fontStyle = FontStyle.Bold };
                UIKit.Shadowed(new Rect(0, 760, UIKit.RefW, 44), $"DUVAR KOŞUSU  {kiwi.WallRunSpeed:0} m/s  —  Space: sıçra", st);
            }
            else if (kiwi.Folded)
            {
                var st = new GUIStyle(UIKit.Center) { fontSize = 30, fontStyle = FontStyle.Bold };
                UIKit.Shadowed(new Rect(0, 760, UIKit.RefW, 44), "KANATLAR KAPALI — bırak: yukarı fırla", st);
            }

            if (air && kiwi.Stalled)
            {
                var st = new GUIStyle(UIKit.Center) { fontSize = 44, fontStyle = FontStyle.Bold };
                st.normal.textColor = UIKit.Warning;
                UIKit.Shadowed(new Rect(0, 300, UIKit.RefW, 60), "STALL — burnu indir (W)", st);
            }
        }

        static string ModeName(KiwiController.Mode m)
        {
            switch (m)
            {
                case KiwiController.Mode.Water: return "Yüzüyor";
                case KiwiController.Mode.Ground: return "Yerde";
                default: return "";
            }
        }

        void DrawWingPanel()
        {
            if (kiwi == null || kiwi.Design == null) return;
            var r = new Rect(30, 235, 420, 110);
            UIKit.PanelBox(r);
            var s = kiwi.Stats;
            GUI.Label(new Rect(50, 245, 200, 32), kiwi.WingsBroken ? "Kanat KIRIK" : "Kanat", UIKit.Label);
            UIKit.Bar(new Rect(170, 256, 260, 14), kiwi.WingHP / Mathf.Max(1f, s.maxHP),
                kiwi.WingHP / Mathf.Max(1f, s.maxHP) > 0.3f ? new Color(0.95f, 0.75f, 0.35f) : UIKit.Warning);

            GUI.Label(new Rect(50, 290, 200, 32), "Çırpma", UIKit.Label);
            for (int i = 0; i < kiwi.maxFlaps; i++)
            {
                float fill = Mathf.Clamp01(kiwi.Flaps - i);
                var pr = new Rect(170 + i * 50, 296, 38, 20);
                UIKit.Rect(pr, new Color(1, 1, 1, 0.1f));
                UIKit.Rect(new Rect(pr.x, pr.y, pr.width * fill, pr.height), fill >= 1f ? UIKit.Accent : UIKit.Muted);
            }
        }

        void DrawHelp()
        {
            var r = new Rect(UIKit.RefW - 600, UIKit.RefH - 700, 570, 670);
            UIKit.PanelBox(r);
            GUI.Label(new Rect(r.x + 20, r.y + 15, r.width - 40, r.height - 30),
                "<b>Fare</b> etrafa bak (havada bırakınca arkaya döner)\n\n" +
                "<b>Malzeme</b>\nAğaç: E basılı → odun · Hurda: E → metal · Saz: E basılı → kumaş · Kiwi: E → takas\n\n" +
                "<b>Yerde</b>\nW/A/S/D kameraya göre yürü · Shift koş · Space zıpla · E tezgâh\nKoşu hızlanınca Space: havalan ve yükselişe geç\n\n" +
                "<b>Duvar koşusu</b>\nDuvarın yanına zıpla (ya da kanat kapalı yaklaş): duvarda koş, hızlan\nSpace: duvardan sıçra\n\n" +
                "<b>Havada</b>\nS burun yukarı · W burun aşağı\nA/D yatış (dönüş) · Space kanat çırp\nShift basılı: kanatları kapat (küçül, hızlan, dar yerden geç)\nShift bırak: hızlıysan yukarı fırla\n\n" +
                "R son tezgâh · Esc menü · F1 kapat",
                new GUIStyle(UIKit.Small) { richText = true, normal = { textColor = UIKit.Text } });
        }

        void DrawPause()
        {
            UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, 0.6f));
            float cx = UIKit.RefW * 0.5f;
            UIKit.Shadowed(new Rect(0, 300, UIKit.RefW, 100), "DURAKLATILDI", UIKit.Huge);
            if (GUI.Button(new Rect(cx - 200, 460, 400, 70), "Devam", UIKit.Button)) game.Resume();
            if (GUI.Button(new Rect(cx - 200, 550, 400, 70), "Son tezgâha dön", UIKit.Button)) { game.Resume(); game.Respawn(); }
            if (GUI.Button(new Rect(cx - 200, 640, 400, 70), "Ana menü", UIKit.Button)) game.BackToMenu();
        }
    }
}
