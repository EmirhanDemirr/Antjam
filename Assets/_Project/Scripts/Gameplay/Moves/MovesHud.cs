using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// What the moves show on screen: the speed bar with the sonic mark, the combo counter and its timer, the name
    /// of the last move, the flash of a burst. Drawn on top of the game's own HUD, in its 1920x1080 frame.
    /// </summary>
    public sealed class MovesHud : MonoBehaviour
    {
        KiwiMoves _moves;
        KiwiMovesSettings _settings;
        string _popup;
        float _popupTime = -10f, _comboPunch;
        GUIStyle _big, _small, _popupStyle;
        Texture2D _white;

        void Start()
        {
            _moves = GetComponent<KiwiMoves>();
            _settings = KiwiMovesSettings.Get();
            _white = Texture2D.whiteTexture;
            if (_moves == null) return;
            _moves.MoveDone += OnMove;
            _moves.ComboLost += OnComboLost;
        }

        void OnDestroy()
        {
            if (_moves == null) return;
            _moves.MoveDone -= OnMove;
            _moves.ComboLost -= OnComboLost;
        }

        void OnMove(string move, int combo)
        {
            if (move == "SHOCKWAVE" && _popup == "SONIC BURST" && Time.unscaledTime - _popupTime < 1f) { _comboPunch = 1f; return; }
            _popup = move == "SONIC BURST" ? "SONIC BURST" : move;
            _popupTime = Time.unscaledTime;
            _comboPunch = 1f;
        }

        void OnComboLost() { _popup = null; }

        void OnGUI()
        {
            if (_moves == null || Event.current.type != EventType.Repaint) return;
            // 1080 units high whatever the window; as wide as the window is, so nothing falls off a narrow screen
            const float H = 1080f;
            float scale = Screen.height / H;
            float W = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (_big == null)
            {
                _big = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            var kiwi = _moves.Kiwi;
            bool flying = kiwi != null && kiwi.CurrentMode == KiwiController.Mode.Air && kiwi.HasWings && kiwi.InputEnabled;

            if (flying && _settings.sonicEnabled)
            {
                // speed bar, bottom centre: fills towards the sonic mark
                float full = _settings.sonicSpeed * 1.15f;
                float k = Mathf.Clamp01(_moves.Airspeed / full), mark = _settings.sonicSpeed / full;
                var bar = new Rect(W * 0.5f - 200f, H - 70f, 400f, 14f);
                Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color(0f, 0f, 0f, 0.45f));
                float charge = _moves.SonicCharge;
                Color fill = !_moves.SonicArmed ? new Color(0.6f, 0.6f, 0.6f, 0.8f)
                    : Color.Lerp(new Color(0.55f, 1f, 0.9f, 0.9f), Color.white, charge * (0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * (10f + 30f * charge))));
                Fill(new Rect(bar.x, bar.y, bar.width * k, bar.height), fill);
                Fill(new Rect(bar.x + bar.width * mark - 2f, bar.y - 8f, 4f, bar.height + 16f), Color.white);
                int percent = Mathf.RoundToInt(_moves.Airspeed / _settings.sonicSpeed * 100f);
                _small.alignment = TextAnchor.MiddleRight;
                Shadowed(new Rect(bar.x - 190f, bar.y - 9f, 176f, 32f), _moves.SonicArmed ? "HIZ " + Mathf.Min(percent, 100) + "%" : "SONIC", _small, new Color(1f, 1f, 1f, 0.9f));
            }

            if (_moves.Combo > 0)
            {
                _comboPunch = Mathf.MoveTowards(_comboPunch, 0f, Time.unscaledDeltaTime * 4f);
                int size = Mathf.RoundToInt(64f * (1f + 0.35f * _comboPunch));
                _big.fontSize = size;
                var r = new Rect(W - 400f, 300f, 350f, 110f);
                Shadowed(r, "x" + _moves.Combo, _big, Color.Lerp(new Color(0.55f, 1f, 0.9f), Color.white, _comboPunch));
                var timer = new Rect(W - 290f, 412f, 240f, 8f);
                Fill(timer, new Color(0f, 0f, 0f, 0.45f));
                Fill(new Rect(timer.x + timer.width * (1f - _moves.ComboTimeLeft01), timer.y, timer.width * _moves.ComboTimeLeft01, timer.height), new Color(1f, 1f, 1f, 0.9f));
            }

            // energy for thrust, under the speed bar
            var assist = FlightAssist.Instance;
            if (assist != null && flying && _settings.thrustEnabled && _settings.energyDrain > 0f)
            {
                var bar = new Rect(W * 0.5f - 200f, H - 30f, 400f, 8f);
                Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color(0f, 0f, 0f, 0.45f));
                bool low = assist.Energy < _settings.energyRestart;
                Color c = low ? new Color(1f, 0.45f, 0.35f, 0.95f) : assist.Thrusting ? Color.white : new Color(1f, 0.85f, 0.4f, 0.9f);
                if (assist.Exhausted)
                {
                    // Tükendi: çubuk boyunca kırmızı yanıp söner, kalan kilit süresiyle kısalır (Emir)
                    float lockK = assist.ExhaustedTimer / Mathf.Max(0.01f, _settings.exhaustedLockSeconds);
                    float blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 8f));
                    Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color(1f, 0.1f, 0.08f, 0.35f * blink));
                    Fill(new Rect(bar.x, bar.y, bar.width * lockK, bar.height), new Color(1f, 0.12f, 0.1f, 0.95f * blink));
                }
                else Fill(new Rect(bar.x, bar.y, bar.width * assist.Energy, bar.height), c);
                _small.alignment = TextAnchor.MiddleRight;
                Shadowed(new Rect(bar.x - 190f, bar.y - 12f, 176f, 32f), "ENERJİ", _small, new Color(1f, 1f, 1f, 0.75f));
                if (assist.Hovering)
                {
                    _small.alignment = TextAnchor.MiddleLeft;
                    Shadowed(new Rect(bar.x + bar.width + 14f, bar.y - 34f, 300f, 32f), "SÜZÜLME", _small, new Color(0.55f, 1f, 0.9f, 0.95f));
                }
            }

            // mouse aim: a ring where the player is aiming, a dot where the kiwi is actually going
            var aim = MouseAim.Instance;
            if (aim != null && flying)
            {
                var camera = Camera.main;
                if (aim.Active && camera != null)
                {
                    Vector3 origin = kiwi.transform.position;
                    Mark(camera, origin + aim.AimDirection * 60f, scale, 18f, new Color(1f, 1f, 1f, 0.9f), true);
                    Vector3 v = kiwi.Velocity;
                    if (v.sqrMagnitude > 9f) Mark(camera, origin + v.normalized * 60f, scale, 4f, new Color(0.55f, 1f, 0.9f, 0.9f), false);
                }
                if (aim.Available)
                {
                    _small.alignment = TextAnchor.MiddleRight;
                    Shadowed(new Rect(W - 620f, H - 132f, 600f, 30f), MouseAim.Enabled ? "W: çırp   S: fren / süzül   F2: klavye modu" : "Sol tık: çırp   Sağ tık: fren   F2: fare modu", _small, new Color(1f, 1f, 1f, 0.55f));
                }
            }

            float age = Time.unscaledTime - _popupTime;
            if (_popup != null && age < 1.3f)
            {
                float a = age < 0.1f ? age / 0.1f : 1f - Mathf.InverseLerp(0.8f, 1.3f, age);
                float grow = 1f + 0.25f * Mathf.Clamp01(1f - age / 0.15f);
                _popupStyle.fontSize = Mathf.RoundToInt((_popup == "SONIC BURST" ? 72f : 44f) * grow);
                Shadowed(new Rect(W * 0.5f - 600f, 190f, 1200f, 100f), _popup, _popupStyle, new Color(1f, 1f, 1f, a));
            }

            if (MovesFx.FlashAlpha > 0.003f)
            {
                GUI.matrix = Matrix4x4.identity;
                var flash = MovesFx.FlashColor; flash.a = MovesFx.FlashAlpha;
                Fill(new Rect(0, 0, Screen.width, Screen.height), flash);
            }
        }

        // a mark at a point in the world: a hollow square (ring) or a small filled one (dot)
        void Mark(Camera camera, Vector3 world, float scale, float size, Color color, bool hollow)
        {
            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;
            float x = screen.x / scale, y = (Screen.height - screen.y) / scale;
            if (!hollow) { Fill(new Rect(x - size, y - size, size * 2f, size * 2f), color); return; }
            const float t = 3f;
            float gap = size * 0.45f;
            // four corners, open in the middle of each side
            Fill(new Rect(x - size, y - size, size - gap, t), color); Fill(new Rect(x + gap, y - size, size - gap, t), color);
            Fill(new Rect(x - size, y + size - t, size - gap, t), color); Fill(new Rect(x + gap, y + size - t, size - gap, t), color);
            Fill(new Rect(x - size, y - size, t, size - gap), color); Fill(new Rect(x - size, y + gap, t, size - gap), color);
            Fill(new Rect(x + size - t, y - size, t, size - gap), color); Fill(new Rect(x + size - t, y + gap, t, size - gap), color);
            Fill(new Rect(x - 1.5f, y - 1.5f, 3f, 3f), color);
        }

        void Fill(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _white);
            GUI.color = old;
        }

        static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.6f);
            GUI.Label(new Rect(rect.x + 3f, rect.y + 3f, rect.width, rect.height), text, style);
            GUI.color = color;
            GUI.Label(rect, text, style);
            GUI.color = old;
        }
    }
}
