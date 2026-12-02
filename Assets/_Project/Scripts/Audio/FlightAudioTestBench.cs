using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Audio
{
    /// <summary>
    /// Fatih's listening room: sliders for every value the flight physics will send, so the wind and wing sound
    /// can be heard and tuned without the game. Appears by itself in the scene Sandbox_Fatih (nowhere else).
    /// </summary>
    public sealed class FlightAudioTestBench : MonoBehaviour
    {
        const string SceneName = "Sandbox_Fatih";
        static readonly string[] LayerNames = { "Gövde (girdap)", "Hava akışı", "Islık", "Kumaş", "Odun", "Metal", "Hasar", "Yükselen hava", "Kanat çırpma", "Çukur" };

        public WindSynthCore.Params values = new WindSynthCore.Params { speed = 0.35f, vortex = 0.4f, open = 1f, wood = 0.34f, metal = 0.33f, fabric = 0.33f };
        public float altitude;
        public bool autoFlight;
        public bool rocks;
        public float rockWind = 14f;
        public float sonicCharge;

        float _demoTime;
        GameObject _rockRoot;
        Vector2 _scroll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name != SceneName) return;
            if (FindAnyObjectByType<FlightAudioTestBench>() != null) return;
            new GameObject("[Audio] TestBench").AddComponent<FlightAudioTestBench>();
        }

        void OnDisable()
        {
            FlightAudio.Override = null;
            FlightAudio.OverrideAltitude = -1f;
        }

        void Update()
        {
            if (autoFlight) Demo();
            Normalize();
            FlightAudio.Override = values;
            FlightAudio.OverrideAltitude = altitude;
            FlightAudio.StartMusic();
            FlightAudio.SetSonicCharge(sonicCharge);
            if (rocks != (_rockRoot != null)) ToggleRocks();
        }

        // a 40 s flight: glide, dive, pull up, ride an updraft through rough air, level out higher
        void Demo()
        {
            _demoTime += Time.unscaledDeltaTime;
            float t = _demoTime % 40f;
            float glide = 0.35f + 0.05f * Mathf.Sin(t * 0.8f);
            float dive = Bell(t, 9f, 3f), pull = Bell(t, 13f, 1.2f), climb = Bell(t, 22f, 5f), rough = Bell(t, 30f, 4f);
            values.speed = Mathf.Clamp01(glide + 0.6f * dive + 0.25f * pull - 0.1f * climb + 0.1f * rough);
            values.open = 1f - 0.85f * dive;
            values.load = Mathf.Clamp01(0.9f * pull + 0.3f * rough);
            values.updraft = Mathf.Clamp(climb - 0.4f * dive, -1f, 1f);
            values.turbulence = Mathf.Clamp01(0.1f + 0.85f * rough + 0.2f * climb);
            values.vortex = Mathf.Clamp01(0.35f + 0.3f * climb + 0.3f * rough);
            values.bank = 0.6f * Mathf.Sin(t * 0.45f);
            altitude = Mathf.Repeat(_demoTime / 80f, 1f);
        }

        static float Bell(float t, float center, float width)
        {
            float x = (t - center) / width;
            return Mathf.Exp(-x * x);
        }

        void Normalize()
        {
            float sum = values.wood + values.metal + values.fabric;
            if (sum <= 0.001f) { values.wood = 1f; sum = 1f; }
            values.wood /= sum; values.metal /= sum; values.fabric /= sum;
        }

        void ToggleRocks()
        {
            if (_rockRoot != null)
            {
                Destroy(_rockRoot);
                _rockRoot = null;
                FlightAudio.WindAt = null;
                return;
            }
            _rockRoot = new GameObject("Rocks");
            var listener = FindAnyObjectByType<AudioListener>();
            Vector3 center = listener != null ? listener.transform.position : Vector3.zero;
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 2f / 5f;
                var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = "Rock " + i;
                rock.transform.SetParent(_rockRoot.transform, false);
                rock.transform.position = center + new Vector3(Mathf.Sin(angle), 0.2f, Mathf.Cos(angle)) * 9f;
                rock.transform.localScale = Vector3.one * 2f;
                rock.AddComponent<WindWhistleRock>().degree = i;
            }
            // a gust that walks around the circle, so the rocks take turns
            FlightAudio.WindAt = position =>
            {
                float phase = Mathf.Atan2(position.x - center.x, position.z - center.z) - Time.time * 0.6f;
                return Vector3.right * rockWind * (0.55f + 0.45f * Mathf.Sin(phase));
            };
        }

        void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(12, 12, 430, Screen.height / scale - 24), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("<b>Uçuş sesi test paneli</b>  (fizikten gelecek değerler)", Rich());

            autoFlight = GUILayout.Toggle(autoFlight, " Oto uçuş (40 sn: süzülme, dalış, toparlama, yükselen hava, türbülans)");
            GUI.enabled = !autoFlight;
            values.speed = Slider("Bağıl hız", values.speed, 0f, 1f);
            values.vortex = Slider("Girdap gücü", values.vortex, 0f, 1f);
            values.turbulence = Slider("Türbülans", values.turbulence, 0f, 1f);
            values.updraft = Slider("Dikey hava (- iniş, + yükseliş)", values.updraft, -1f, 1f);
            values.load = Slider("Kanat yükü (dönüş, toparlama)", values.load, 0f, 1f);
            values.open = Slider("Kanat açıklığı (0 = dalış)", values.open, 0f, 1f);
            values.bank = Slider("Yatış (sol / sağ)", values.bank, -1f, 1f);
            altitude = Slider("Yükseklik (müzik katmanları)", altitude, 0f, 1f);
            GUI.enabled = true;

            GUILayout.Space(6);
            GUILayout.Label("<b>Kanat</b>", Rich());
            values.wood = Slider("Odun", values.wood, 0f, 1f);
            values.metal = Slider("Metal", values.metal, 0f, 1f);
            values.fabric = Slider("Kumaş", values.fabric, 0f, 1f);
            values.damage = Slider("Hasar", values.damage, 0f, 1f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Hafif (kumaş)")) SetWing(0.25f, 0.05f, 0.7f);
            if (GUILayout.Button("Dengeli (odun)")) SetWing(0.6f, 0.15f, 0.25f);
            if (GUILayout.Button("Ağır (metal)")) SetWing(0.15f, 0.75f, 0.1f);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Kanat çırp")) FlightAudio.Flap();
            if (GUILayout.Button("Güçlü çırp")) FlightAudio.Flap(1.4f);
            bool crafting = values.focus > 0.5f;
            if (GUILayout.Button(crafting ? "Tezgâhtan çık" : "Tezgâha geç")) values.focus = crafting ? 0f : 1f;
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.Label("<b>Anlar</b>", Rich());
            sonicCharge = Slider("Sonic gerilimi", sonicCharge, 0f, 1f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("SONIC BURST")) { sonicCharge = 0f; FlightAudio.SonicBurst(); }
            if (GUILayout.Button("Falcon strike")) FlightAudio.FalconStrike();
            if (GUILayout.Button("Pull-up")) FlightAudio.PullUp();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Çarpma (hafif)")) FlightAudio.Impact(8f, Vector3.zero);
            if (GUILayout.Button("Çarpma (sert)")) FlightAudio.Impact(25f, Vector3.zero);
            if (GUILayout.Button("Kanat kırıldı")) FlightAudio.WingBreak();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Near miss sol")) FlightAudio.NearMiss(-1f);
            if (GUILayout.Button("Near miss sağ")) FlightAudio.NearMiss(1f);
            if (GUILayout.Button("Boost")) FlightAudio.Boost();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Combo +1  (" + FlightAudio.ComboStep + ")")) FlightAudio.Combo(FlightAudio.ComboStep + 1);
            if (GUILayout.Button("Combo bitti")) FlightAudio.ComboBreak();
            if (GUILayout.Button("Suya düşüş")) FlightAudio.Splash();
            if (GUILayout.Button("İniş")) FlightAudio.Land(0.7f);
            GUILayout.EndHorizontal();
            rocks = GUILayout.Toggle(rocks, " Delikli kayalar (5 nota, rüzgâr çevrelerinde dolaşır)");
            if (rocks) rockWind = Slider("Kaya rüzgârı (m/s)", rockWind, 0f, 30f);

            GUILayout.Space(6);
            var director = FlightAudioDirector.Instance;
            var synth = director != null ? director.Synth : null;
            if (synth != null)
            {
                GUILayout.Label("<b>Katman seviyeleri</b> (dB RMS)", Rich());
                for (int i = 0; i < LayerNames.Length; i++)
                    Meter(LayerNames[i], synth.LayerRms[i]);
                Meter("ÇIKIŞ", synth.OutRms);
                GUILayout.Label("Tepe: " + Db(synth.OutPeak).ToString("0.0") + " dBFS");

                var settings = FlightAudioSettings.Get();
                var music = director.MusicLevels;
                if (settings.music != null && settings.music.Length > 0)
                {
                    GUILayout.Label("<b>Müzik katmanları</b>", Rich());
                    for (int i = 0; i < settings.music.Length && i < music.Length; i++)
                        GUILayout.Label((settings.music[i].clip != null ? "" : "(klip yok) ") + settings.music[i].name + ": " + (music[i] * 100f).ToString("0") + "%");
                }
                else GUILayout.Label("Müzik katmanı tanımlı değil (FlightAudioSettings > music).");
            }
            GUILayout.Label("Ayarlar: Assets/_Project/Audio/Resources/FlightAudioSettings (Play'de canlı değişir).");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void SetWing(float wood, float metal, float fabric) { values.wood = wood; values.metal = metal; values.fabric = fabric; }

        static GUIStyle s_rich;
        static GUIStyle Rich() { return s_rich ?? (s_rich = new GUIStyle(GUI.skin.label) { richText = true }); }

        static float Slider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(210));
            value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(140));
            GUILayout.Label(value.ToString("0.00"), GUILayout.Width(40));
            GUILayout.EndHorizontal();
            return value;
        }

        static float Db(float linear) { return linear > 1e-6f ? 20f * Mathf.Log10(linear) : -120f; }

        static void Meter(string label, float rms)
        {
            float db = Db(rms);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(120));
            var rect = GUILayoutUtility.GetRect(200, 14, GUILayout.Width(200));
            GUI.Box(rect, GUIContent.none);
            float k = Mathf.InverseLerp(-60f, 0f, db);
            if (k > 0f) GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * k, rect.height - 2), Texture2D.whiteTexture);
            GUILayout.Label(db > -119f ? db.ToString("0") : "-", GUILayout.Width(40));
            GUILayout.EndHorizontal();
        }
    }
}
