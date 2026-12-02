using System.Globalization;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Oyun içi ışık ayar paneli (F8): güneşin yönü/yüksekliği, gücü, sıcaklığı, boyutu (gölge yumuşaklığı),
    /// gölge koyuluğu, ortam ışığı, god rays ve görüntü yumuşaklığı. Değişiklik anında uygulanır ve kaydedilir
    /// (menü ↔ oyun ve sonraki açılışlarda korunur). "Değerleri kopyala" ayarları panoya alır.
    /// LookPresets ile birlikte çalışır (Numpad 1-8 görünümleri bu ayarların üstüne uygulanır).
    /// </summary>
    [RequireComponent(typeof(LookPresets))]
    public class LightTuner : MonoBehaviour
    {
        const string Pref = "antjam.light.";
        public bool open;

        LookPresets presets;
        PainterlyPostFX fx;
        CursorLockMode prevLock; bool prevVisible;
        string copied; float copiedAt = -10f;

        void Awake()
        {
            presets = GetComponent<LookPresets>();
            fx = GetComponent<PainterlyPostFX>();
            Load();
        }

        /// <summary>Panel açık mı (GameManager açıkken imleci kilitlemez).</summary>
        public static bool IsOpen { get; private set; }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))   // F6 artık en üst checkpoint (DevCheats)
            {
                open = !open;
                if (open) { prevLock = Cursor.lockState; prevVisible = Cursor.visible; }
                else if (FindAnyObjectByType<GameManager>() == null) { Cursor.lockState = prevLock; Cursor.visible = prevVisible; }
            }
            IsOpen = open;
            if (open) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void OnDisable() { IsOpen = false; }

        // ------------------------------------------------------------ kayıt
        void Load()
        {
            try
            {
                if (!PlayerPrefs.HasKey(Pref + "saved")) return;
                presets.overrideSunRotation = PlayerPrefs.GetInt(Pref + "rot", 0) == 1;
                presets.sunYaw = PlayerPrefs.GetFloat(Pref + "yaw", presets.sunYaw);
                presets.sunElevation = PlayerPrefs.GetFloat(Pref + "elev", presets.sunElevation);
                presets.softLight = PlayerPrefs.GetFloat(Pref + "power", presets.softLight);
                presets.warmth = PlayerPrefs.GetFloat(Pref + "warm", presets.warmth);
                presets.sunSize = PlayerPrefs.GetFloat(Pref + "size", presets.sunSize);
                presets.shadowStrength = PlayerPrefs.GetFloat(Pref + "shadow", presets.shadowStrength);
                presets.ambientBoost = PlayerPrefs.GetFloat(Pref + "ambient", presets.ambientBoost);
                presets.rayMul = PlayerPrefs.GetFloat(Pref + "rays", presets.rayMul);
                if (fx != null) fx.softness = PlayerPrefs.GetFloat(Pref + "soft", fx.softness);
            }
            catch { }
        }

        void Save()
        {
            try
            {
                PlayerPrefs.SetInt(Pref + "saved", 1);
                PlayerPrefs.SetInt(Pref + "rot", presets.overrideSunRotation ? 1 : 0);
                PlayerPrefs.SetFloat(Pref + "yaw", presets.sunYaw);
                PlayerPrefs.SetFloat(Pref + "elev", presets.sunElevation);
                PlayerPrefs.SetFloat(Pref + "power", presets.softLight);
                PlayerPrefs.SetFloat(Pref + "warm", presets.warmth);
                PlayerPrefs.SetFloat(Pref + "size", presets.sunSize);
                PlayerPrefs.SetFloat(Pref + "shadow", presets.shadowStrength);
                PlayerPrefs.SetFloat(Pref + "ambient", presets.ambientBoost);
                PlayerPrefs.SetFloat(Pref + "rays", presets.rayMul);
                if (fx != null) PlayerPrefs.SetFloat(Pref + "soft", fx.softness);
                PlayerPrefs.Save();
            }
            catch { }
        }

        void ResetAll()
        {
            try { foreach (var k in new[] { "saved", "rot", "yaw", "elev", "power", "warm", "size", "shadow", "ambient", "rays", "soft" }) PlayerPrefs.DeleteKey(Pref + k); } catch { }
            // Takımın seçtiği varsayılan ışık (2 Aralık)
            presets.overrideSunRotation = true; presets.sunYaw = 316f; presets.sunElevation = 49f;
            presets.softLight = 0.59f; presets.warmth = 0.24f; presets.sunSize = 2.1f; presets.shadowStrength = 0.63f;
            presets.ambientBoost = 0.76f; presets.rayMul = 0.55f;
            if (fx != null) fx.softness = 0.27f;
            presets.Apply(Mathf.Max(0, presets.Current), false);
        }

        string Values()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Format(c,
                "Işık ayarı — yön {0:0}°, yükseklik {1:0}°, güç {2:0.00}, sıcaklık {3:0.00}, güneş boyutu {4:0.0}°, gölge {5:0.00}, ortam {6:0.00}, god rays {7:0.00}, yumuşaklık {8:0.00}, görünüm {9}",
                presets.sunYaw, presets.sunElevation, presets.softLight, presets.warmth, presets.sunSize, presets.shadowStrength,
                presets.ambientBoost, presets.rayMul, fx != null ? fx.softness : 0f, presets.Current + 1);
        }

        // ------------------------------------------------------------ panel
        void OnGUI()
        {
            if (!open) return;
            UIKit.Begin();
            var r = new Rect(UIKit.RefW - 560, 110, 520, 760);
            UIKit.Round(r, new Color(0.03f, 0.03f, 0.03f, 0.9f), 18);
            UIKit.Rect(new Rect(r.x + 24, r.y + 62, 60, 4), UIKit.KiwiRed);
            UIKit.Print(new Rect(r.x + 24, r.y + 14, 400, 46), "IŞIK", new GUIStyle(UIKit.Title) { fontSize = 34 }, Color.white, false);
            UIKit.Print(new Rect(r.x + 200, r.y + 22, 300, 30), "F8 kapat · anında uygulanır", new GUIStyle(UIKit.Small) { alignment = TextAnchor.MiddleRight }, new Color(1, 1, 1, 0.55f), false);

            float y = r.y + 84;
            bool changed = false;
            float yaw = presets.sunYaw, elev = presets.sunElevation;
            changed |= Slider(ref y, r, "Güneşin yönü", ref yaw, 0f, 360f, "0°");
            changed |= Slider(ref y, r, "Güneşin yüksekliği", ref elev, 10f, 89f, "0°");
            if (!Mathf.Approximately(yaw, presets.sunYaw) || !Mathf.Approximately(elev, presets.sunElevation))
            { presets.sunYaw = yaw; presets.sunElevation = elev; presets.overrideSunRotation = true; }
            changed |= Slider(ref y, r, "Işık gücü", ref presets.softLight, 0.3f, 1.3f, "0.00");
            changed |= Slider(ref y, r, "Sıcaklık (soğuk ↔ sıcak)", ref presets.warmth, -1f, 1f, "0.00");
            changed |= Slider(ref y, r, "Güneş boyutu (gölge kenarı)", ref presets.sunSize, 0.5f, 8f, "0.0°");
            changed |= Slider(ref y, r, "Gölge koyuluğu", ref presets.shadowStrength, 0f, 1f, "0.00");
            changed |= Slider(ref y, r, "Ortam ışığı", ref presets.ambientBoost, 0.5f, 2f, "0.00");
            changed |= Slider(ref y, r, "God rays", ref presets.rayMul, 0f, 2f, "0.00");
            if (fx != null) changed |= Slider(ref y, r, "Görüntü yumuşaklığı", ref fx.softness, 0f, 1f, "0.00");

            if (changed)
            {
                presets.Apply(Mathf.Max(0, presets.Current), false);
                Save();
            }

            y += 6;
            if (GUI.Button(new Rect(r.x + 24, y, 230, 52), "Kopyala", UIKit.Button))
            {
                copied = Values();
                GUIUtility.systemCopyBuffer = copied;
                copiedAt = Time.unscaledTime;
                Debug.Log("[Işık] " + copied);
            }
            if (GUI.Button(new Rect(r.x + 266, y, 230, 52), "Sıfırla", UIKit.Button)) ResetAll();
            if (Time.unscaledTime - copiedAt < 3f)
                UIKit.Print(new Rect(r.x + 24, y + 58, r.width - 48, 30), "Panoya kopyalandı — bana yapıştırın, varsayılan yapayım", new GUIStyle(UIKit.Small), new Color(0.7f, 1f, 0.7f), false);
        }

        static bool Slider(ref float y, Rect r, string label, ref float value, float min, float max, string fmt)
        {
            UIKit.Print(new Rect(r.x + 24, y, 300, 28), label, new GUIStyle(UIKit.Small) { fontSize = 20 }, Color.white, false);
            string shown = fmt.EndsWith("°") ? value.ToString(fmt.TrimEnd('°'), CultureInfo.InvariantCulture) + "°" : value.ToString(fmt, CultureInfo.InvariantCulture);
            UIKit.Print(new Rect(r.xMax - 124, y, 100, 28), shown, new GUIStyle(UIKit.Small) { fontSize = 20, alignment = TextAnchor.MiddleRight }, new Color(1f, 0.85f, 0.45f), false);
            float v = GUI.HorizontalSlider(new Rect(r.x + 24, y + 34, r.width - 48, 20), value, min, max);
            y += 66;
            if (Mathf.Approximately(v, value)) return false;
            value = v;
            return true;
        }
    }
}
