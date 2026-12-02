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
        Antjam.Core.GameManager _game;
        Antjam.Core.GameHUD _hud;
        Texture2D _white;

        void Start()
        {
            _game = FindAnyObjectByType<Antjam.Core.GameManager>();
            _hud = FindAnyObjectByType<Antjam.Core.GameHUD>();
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

        float _hintFlown;
        bool _hintMouse = true;

        void OnGUI()
        {
            // on top of the game's own HUD, its fade to black included (the order is decided before the repaint,
            // so this has to be set on every GUI event, not only when drawing)
            GUI.depth = -10;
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

            if (_moves.Combo > 0 && (RunScore.Instance == null || !RunScore.Instance.Finished))
            {
                _comboPunch = Mathf.MoveTowards(_comboPunch, 0f, Time.unscaledDeltaTime * 4f);
                int size = Mathf.RoundToInt(64f * (1f + 0.35f * _comboPunch));
                _big.fontSize = size;
                var r = new Rect(W - 400f, 330f, 350f, 110f);
                Shadowed(r, "x" + _moves.Combo, _big, Color.Lerp(new Color(0.55f, 1f, 0.9f), Color.white, _comboPunch));
                var timer = new Rect(W - 290f, 442f, 240f, 8f);
                Fill(timer, new Color(0f, 0f, 0f, 0.45f));
                Fill(new Rect(timer.x + timer.width * (1f - _moves.ComboTimeLeft01), timer.y, timer.width * _moves.ComboTimeLeft01, timer.height), new Color(1f, 1f, 1f, 0.9f));
            }

            // energy for thrust, under the speed bar
            // (Emir) kanat takılıyken yerde de görünür, daha kalın ve alt kenardan yukarıda: kaçırılmasın / kesilmesin
            var assist = FlightAssist.Instance;
            if (assist == null && kiwi != null) assist = kiwi.GetComponent<FlightAssist>();
            bool winged = kiwi != null && kiwi.HasWings && kiwi.CurrentMode != KiwiController.Mode.Frozen
                          && (_game == null || _game.CurrentState == Antjam.Core.GameManager.State.Play);
            if (assist != null && winged && _settings.thrustEnabled && _settings.energyDrain > 0f)
            {
                var bar = new Rect(W * 0.5f - 200f, H - 44f, 400f, 12f);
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

            // targets in a dive: the pieces ahead are marked, the locked one stands out with its distance
            if (flying && _settings.targetAssist)
            {
                var camera = Camera.main;
                if (camera != null)
                {
                    var locked = _moves.LockedTarget;
                    var hover = _moves.HoverTarget;
                    var nearby = _moves.NearbyTargets;
                    for (int i = 0; i < nearby.Count && i < 12; i++)
                        if (nearby[i] != null && nearby[i] != locked && nearby[i] != hover) Mark(camera, nearby[i].position, scale, 12f, new Color(1f, 1f, 1f, 0.45f), true);
                    // the piece under the aim: a click would lock it
                    if (hover != null)
                    {
                        Mark(camera, hover.position, scale, 22f, Color.white, true);
                        Vector3 hs = camera.WorldToScreenPoint(hover.position);
                        if (hs.z > 0f)
                        {
                            _small.alignment = TextAnchor.MiddleCenter;
                            Shadowed(new Rect(hs.x / scale - 130f, (Screen.height - hs.y) / scale + 26f, 260f, 28f), "SOL TIK: kilitle", _small, new Color(1f, 1f, 1f, 0.9f));
                        }
                    }
                    if (locked != null)
                    {
                        float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 14f);
                        Mark(camera, locked.position, scale, 30f * pulse, MovesFx.Energy, true);
                        Vector3 screen = camera.WorldToScreenPoint(locked.position);
                        if (screen.z > 0f)
                        {
                            _small.alignment = TextAnchor.MiddleCenter;
                            Shadowed(new Rect(screen.x / scale - 180f, (Screen.height - screen.y) / scale + 34f, 360f, 28f),
                                _moves.RivalLocked ? "KİLİTLİ  ·  SOL TIK: bırak" : "HEDEF  " + Vector3.Distance(locked.position, kiwi.transform.position).ToString("0") + " m", _small, MovesFx.Energy);
                        }
                    }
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
                // the key hints: there for the first stretch of flying, then gone (F1 lists everything);
                // switching between mouse and keyboard flying brings them back
                if (_hintMouse != MouseAim.Enabled) { _hintMouse = MouseAim.Enabled; _hintFlown = 0f; }
                _hintFlown += Time.unscaledDeltaTime;
                float hint = _settings.hintSeconds <= 0f ? 1f : 1f - Mathf.InverseLerp(_settings.hintSeconds - 2f, _settings.hintSeconds, _hintFlown);
                if (aim.Available && hint > 0.01f)
                {
                    _small.alignment = TextAnchor.MiddleRight;
                    Shadowed(new Rect(W - 760f, H - 132f, 740f, 30f), MouseAim.Enabled ? "W: çırp   S: fren / süzül   Sol tık: hedef   F2: klavye modu" : "Q: çırp   Sağ tık: fren   Sol tık: hedef   F2: fare modu", _small, new Color(1f, 1f, 1f, 0.55f * hint));
                }
            }

            // the rival: its name over its head, and how far above or below it is
            var ghost = GhostRival.Instance;
            if (ghost != null && ghost.RivalTransform != null && kiwi != null)
            {
                var camera = Camera.main;
                bool rivalSeen = false;
                if (camera != null)
                {
                    Vector3 screen = camera.WorldToScreenPoint(ghost.RivalTransform.position + Vector3.up * 0.9f);
                    rivalSeen = screen.z > 0f && screen.x > 0f && screen.x < Screen.width && screen.y > 0f && screen.y < Screen.height;
                    if (screen.z > 0f)
                    {
                        float x = screen.x / scale, y = (Screen.height - screen.y) / scale;
                        float distance = Vector3.Distance(ghost.RivalTransform.position, kiwi.transform.position);
                        var tag = new Rect(x - 90f, y - 34f, 180f, 30f);
                        Fill(new Rect(tag.x - 2f, tag.y - 2f, tag.width + 4f, tag.height + 4f), new Color(1f, 1f, 1f, 0.9f));
                        Fill(tag, new Color(0f, 0f, 0f, 0.95f));
                        _small.alignment = TextAnchor.MiddleCenter;
                        Shadowed(tag, GhostRival.Label + (distance > 25f ? "  " + distance.ToString("0") + " m" : ""), _small, Color.white);
                    }
                }
                // where the rival is, in words: only while its tag is not on the screen to say it
                if (flying && !(rivalSeen && _settings.rivalTextOnlyOffscreen))
                {
                    float lead = ghost.HeightLead;
                    _small.alignment = TextAnchor.MiddleRight;
                    string text = Mathf.Abs(lead) < 2f ? GhostRival.Label + " yanında" : lead > 0f ? GhostRival.Label + " " + lead.ToString("0") + " m yukarıda" : GhostRival.Label + " " + (-lead).ToString("0") + " m aşağıda";
                    Shadowed(new Rect(W - 520f, 190f, 470f, 30f), text, _small, lead > 2f ? new Color(1f, 0.6f, 0.5f, 0.9f) : new Color(0.55f, 1f, 0.9f, 0.9f));
                }
            }

            // score, top right; the last gain pops up next to the move's name
            var score = RunScore.Instance;
            bool ending = score != null && score.Finished;
            if (score != null && !ending && kiwi != null && kiwi.HasWings && kiwi.InputEnabled)
            {
                _big.fontSize = 44;
                Shadowed(new Rect(W - 400f, 36f, 350f, 60f), score.Score.ToString("N0"), _big, Color.white);
                _small.alignment = TextAnchor.MiddleRight;
                Shadowed(new Rect(W - 400f, 92f, 350f, 30f), "SKOR" + (score.Best > 0 && _settings.showBestWhileFlying ? "   en iyi " + score.Best.ToString("N0") : ""), _small, new Color(1f, 1f, 1f, 0.6f));
                float gainAge = Time.unscaledTime - score.LastGainTime;
                if (gainAge < 1.2f && score.LastGain > 0)
                {
                    float a = 1f - Mathf.InverseLerp(0.7f, 1.2f, gainAge);
                    _big.fontSize = Mathf.RoundToInt(34f * (1f + 0.3f * Mathf.Clamp01(1f - gainAge / 0.15f)));
                    string gain = "+" + score.LastGain.ToString("N0") + (score.LastMultiplier > 1 ? "  x" + score.LastMultiplier : "");
                    Shadowed(new Rect(W - 400f, 126f, 350f, 50f), gain, _big, new Color(MovesFx.Energy.r, MovesFx.Energy.g, MovesFx.Energy.b, a));
                }
            }

            // the tutorial's current step, above the bars
            var tutorial = MovesTutorial.Instance;
            if (tutorial != null && tutorial.Running && !string.IsNullOrEmpty(tutorial.Text))
            {
                var box = new Rect(W * 0.5f - 480f, 820f, 960f, 70f);
                float flashT = Mathf.Clamp01(1f - (Time.unscaledTime - tutorial.DoneTime) / 0.5f);
                Fill(box, Color.Lerp(new Color(0f, 0f, 0f, 0.6f), new Color(MovesFx.Energy.r, MovesFx.Energy.g, MovesFx.Energy.b, 0.7f), flashT));
                Fill(new Rect(box.x, box.yMax - 5f, box.width * tutorial.Progress, 5f), MovesFx.Energy);
                _small.alignment = TextAnchor.MiddleCenter; _small.fontSize = 26;
                Shadowed(new Rect(box.x + 70f, box.y, box.width - 140f, box.height - 4f), tutorial.Text, _small, Color.white);
                _small.fontSize = 22;
                _small.alignment = TextAnchor.MiddleLeft;
                Shadowed(new Rect(box.x + 14f, box.y, 60f, box.height - 4f), tutorial.Step + "/" + tutorial.StepCount, _small, new Color(1f, 1f, 1f, 0.6f));
                _small.alignment = TextAnchor.MiddleRight;
                Shadowed(new Rect(box.xMax - 150f, box.y, 136f, box.height - 4f), "Tab: geç", _small, new Color(1f, 1f, 1f, 0.45f));
            }

            // the end of the run: what was done, and what it is worth
            if (ending && _game != null && _game.CurrentState == Antjam.Core.GameManager.State.Ending && _hud != null && !string.IsNullOrEmpty(_hud.BigSubText))
            {
                var panel = new Rect(W * 0.5f - 520f, 800f, 1040f, 240f);
                Fill(panel, new Color(0f, 0f, 0f, 0.55f));
                string[] medals = { "", "BRONZ", "GÜMÜŞ", "ALTIN" };
                Color[] medalColors = { Color.white, new Color(0.85f, 0.55f, 0.3f), new Color(0.85f, 0.88f, 0.92f), MovesFx.Energy };
                _big.alignment = TextAnchor.MiddleCenter; _big.fontSize = 56;
                Shadowed(new Rect(panel.x, panel.y + 8f, panel.width, 70f), score.Total.ToString("N0") + (score.Medal > 0 ? "   " + medals[score.Medal] : ""), _big, medalColors[score.Medal]);
                _big.alignment = TextAnchor.MiddleRight;
                _small.alignment = TextAnchor.MiddleCenter;
                Shadowed(new Rect(panel.x, panel.y + 80f, panel.width, 32f),
                    "hareketler " + score.Score.ToString("N0") + "   +   süre " + score.TimeBonus.ToString("N0") + (score.NewBest ? "      YENİ REKOR" : "      en iyi " + score.Best.ToString("N0")),
                    _small, score.NewBest ? MovesFx.Energy : new Color(1f, 1f, 1f, 0.8f));
                Shadowed(new Rect(panel.x, panel.y + 124f, panel.width, 32f),
                    "en iyi combo x" + _moves.BestCombo + "      sonic burst " + _moves.SonicBursts + "      strike " + _moves.Strikes + "      halka " + _moves.RingsPassed + "      near miss " + _moves.NearMisses,
                    _small, Color.white);
                if (ghost != null && ghost.Rival != null)
                {
                    bool won = ghost.StoredNewBest;
                    Shadowed(new Rect(panel.x, panel.y + 198f, panel.width, 30f),
                        won ? GhostRival.Label + " geçildi. Artık rakip sensin." : GhostRival.Label + " daha hızlıydı: " + Antjam.Core.GameManager.FormatTime(ghost.Rival.duration),
                        _small, won ? MovesFx.Energy : new Color(1f, 0.6f, 0.5f, 0.9f));
                }
                int next = score.Medal >= 3 ? 0 : score.Medal == 2 ? _settings.goldScore : score.Medal == 1 ? _settings.silverScore : _settings.bronzeScore;
                Shadowed(new Rect(panel.x, panel.y + 168f, panel.width, 32f),
                    "en yüksek hız " + score.TopSpeed.ToString("0") + " m/s" + (next > 0 ? "      sonraki madalya: " + next.ToString("N0") : "      en yüksek madalya"),
                    _small, new Color(1f, 1f, 1f, 0.7f));
            }
            _big.alignment = TextAnchor.MiddleRight;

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
