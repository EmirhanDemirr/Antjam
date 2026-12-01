using Antjam.Audio;
using Antjam.Core;
using Antjam.Moves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.UI
{
    /// <summary>
    /// Ayarlar ekranı (Emir). Şimdilik basit: ses ve fare. PlayerPrefs'te saklanır, her sahne açılışında uygulanır.
    /// Ana menüden ve duraklatma ekranından açılır: <see cref="Open"/>, çizim için <see cref="Draw"/> (UIKit.Begin sonrası).
    /// </summary>
    public static class SettingsMenu
    {
        const string P = "antjam.settings.";

        // ---- Değerler
        public static float Master = 1f, Music = 1f, Sfx = 1f, Wind = 1f;
        public static float MouseSensitivity = 3f;
        public static bool InvertY;

        public static bool IsOpen { get; private set; }
        static bool s_loaded;

        public static void Open() { Load(); IsOpen = true; }
        public static void Close() { Save(); IsOpen = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { IsOpen = false; s_loaded = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Load();
            Apply();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) { IsOpen = false; Apply(); }

        static void Load()
        {
            if (s_loaded) return;
            s_loaded = true;
            Master = PlayerPrefs.GetFloat(P + "master", 1f);
            Music = PlayerPrefs.GetFloat(P + "music", 1f);
            Sfx = PlayerPrefs.GetFloat(P + "sfx", 1f);
            Wind = PlayerPrefs.GetFloat(P + "wind", 1f);
            MouseSensitivity = PlayerPrefs.GetFloat(P + "mouse", 3f);
            InvertY = PlayerPrefs.GetInt(P + "invertY", 0) != 0;
        }

        static void Save()
        {
            PlayerPrefs.SetFloat(P + "master", Master);
            PlayerPrefs.SetFloat(P + "music", Music);
            PlayerPrefs.SetFloat(P + "sfx", Sfx);
            PlayerPrefs.SetFloat(P + "wind", Wind);
            PlayerPrefs.SetFloat(P + "mouse", MouseSensitivity);
            PlayerPrefs.SetInt(P + "invertY", InvertY ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Ayarları sahnedeki sistemlere uygular.</summary>
        public static void Apply()
        {
            AudioListener.volume = Master;
            FlightAudio.MusicVolume = Music;
            FlightAudio.SfxVolume = Sfx;
            FlightAudio.WindVolume = Wind;
            foreach (var wa in Object.FindObjectsByType<WindAudio>(FindObjectsInactive.Exclude))
                wa.volumeScale = Wind;
            foreach (var rig in Object.FindObjectsByType<CameraRig>(FindObjectsInactive.Exclude))
            {
                rig.mouseSensitivity = MouseSensitivity;
                rig.invertY = InvertY;
            }
        }

        // ------------------------------------------------------------ Çizim

        static GUIStyle s_head, s_value, s_toggle;

        /// <summary>Paneli çizer (UIKit.Begin çağrılmış olmalı). Kapalıysa ya da kapatılınca false döner.</summary>
        public static bool Draw()
        {
            if (!IsOpen) return false;
            if (s_head == null)
            {
                s_head = new GUIStyle(UIKit.Label) { fontSize = 22, fontStyle = FontStyle.Bold };
                s_head.normal.textColor = UIKit.Muted;
                s_value = new GUIStyle(UIKit.Label) { alignment = TextAnchor.MiddleRight };
                s_toggle = new GUIStyle(UIKit.Button) { fontSize = 22 };
            }

            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { Close(); e.Use(); return false; }

            UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, 0.65f));
            const float w = 900f, h = 640f;
            float x = (UIKit.RefW - w) * 0.5f, y = (UIKit.RefH - h) * 0.5f;
            UIKit.PanelBox(new Rect(x, y, w, h));
            UIKit.Shadowed(new Rect(x + 40, y + 24, w - 80, 56), "AYARLAR", UIKit.Title);

            float lx = x + 50, cy = y + 100;
            bool changed = false;

            Header(lx, ref cy, "SES");
            changed |= Slider(lx, ref cy, "Ana ses", ref Master, 0f, 1f, Pct(Master));
            changed |= Slider(lx, ref cy, "Müzik", ref Music, 0f, 1f, Pct(Music));
            changed |= Slider(lx, ref cy, "Efektler", ref Sfx, 0f, 1f, Pct(Sfx));
            changed |= Slider(lx, ref cy, "Rüzgâr", ref Wind, 0f, 1f, Pct(Wind));

            Header(lx, ref cy, "FARE");
            changed |= Slider(lx, ref cy, "Hassasiyet", ref MouseSensitivity, 0.5f, 8f, MouseSensitivity.ToString("0.0"));
            changed |= Toggle(lx, ref cy, "Y eksenini ters çevir", ref InvertY);
            bool aim = MouseAim.Enabled;
            if (Toggle(lx, ref cy, "Fareyle nişan alarak uç (F2)", ref aim)) MouseAim.Enabled = aim;

            if (changed) Apply();

            float by = y + h - 90;
            if (GUI.Button(new Rect(x + 50, by, 260, 64), "Varsayılan", UIKit.Button)) ResetDefaults();
            if (GUI.Button(new Rect(x + w - 290, by, 240, 64), "Geri", UIKit.Button)) { Close(); return false; }
            return true;
        }

        static void ResetDefaults()
        {
            Master = Music = Sfx = Wind = 1f;
            MouseSensitivity = 3f;
            InvertY = false;
            Apply();
        }

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        static void Header(float x, ref float y, string text)
        {
            y += 8;
            GUI.Label(new Rect(x, y, 600, 30), text, s_head);
            UIKit.Rect(new Rect(x, y + 32, 800, 1), new Color(1, 1, 1, 0.15f));
            y += 40;
        }

        static bool Slider(float x, ref float y, string label, ref float v, float min, float max, string shown)
        {
            GUI.Label(new Rect(x, y, 330, 36), label, UIKit.Label);
            float nv = GUI.HorizontalSlider(new Rect(x + 340, y + 12, 340, 20), v, min, max);
            GUI.Label(new Rect(x + 690, y, 110, 36), shown, s_value);
            y += 42;
            if (Mathf.Approximately(nv, v)) return false;
            v = nv;
            return true;
        }

        static bool Toggle(float x, ref float y, string label, ref bool v)
        {
            GUI.Label(new Rect(x, y, 600, 36), label, UIKit.Label);
            bool nv = GUI.Button(new Rect(x + 680, y, 120, 36), v ? "AÇIK" : "KAPALI", s_toggle) ? !v : v;
            y += 42;
            if (nv == v) return false;
            v = nv;
            return true;
        }
    }
}
