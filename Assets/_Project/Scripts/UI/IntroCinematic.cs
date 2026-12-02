using Antjam.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Antjam.UI
{
    /// <summary>
    /// Açılış animasyonu: oyun ana menü sahnesinde açıldığında, menü görünmeden önce bir kez oynar.
    /// Videonun kendi ses izi kapalıdır, ses ayrı dosyadan gelir. Video kendi saatinde oynamaz: her kare sesin
    /// zamanına göre ilerletilir, bu yüzden görüntü ilk andan son kareye kadar sese bağlıdır ve kayamaz.
    /// Ses videodan uzunsa video bitince ekran kararır ve ses bitene kadar siyah kalır; sonra menü açılır.
    /// Sahneye ve MainMenu koduna dokunmaz: kendini çalışma anında kurar, menüyü o süre boyunca bekletir.
    /// Başlamadan önce simsiyah ekranda "Press "Space" to Play" yazar; animasyon Space (ya da Enter) ile başlar.
    /// Geçmek için: Space, Enter ya da Esc.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public class IntroCinematic : MonoBehaviour
    {
        public enum Step { Preparing, Waiting, Playing, Loading, Out }

        const string VideoPath = "Intro/intro_video";
        const string AudioPath = "Intro/intro_audio";
        const float SkipAfter = 1f;        // the first second cannot be skipped (a key still held from launching)
        const float VideoFade = 0.5f;      // last frame to black once the video is over
        const float MenuFade = 0.5f;       // black to menu
        const float SkipFade = 0.4f;
        const float PrepareTimeout = 5f;   // a video that cannot be opened must not lock the game on a black screen

        public static IntroCinematic Instance { get; private set; }
        /// <summary>The intro is only offered once per run of the game.</summary>
        public static bool Offered { get; private set; }

        // read by tests
        public Step Phase { get; private set; }
        public float Black => _black;
        public double VideoTime => _video != null ? _video.time : 0.0;
        public float AudioTime => _audio != null ? _audio.time : 0f;
        public float MaxDrift { get; private set; }
        public bool VideoEnded => _videoEnded;
        public bool Skipped => _skip;

        VideoPlayer _video;
        AudioSource _audio;
        MainMenu _menu;
        string _menuScene;
        float _black = 1f, _wait, _played, _hintUntil, _gain = 1f, _askedAt;
        long _asked = -1;
        bool _videoEnded, _failed, _skip, _reloading, _free;
        // (Emirhan) animasyon siyah ekranda "Press "Space" to Play" ile başlar; Space hazırlık sırasında basılırsa hazır olunca başlar
        bool _startAsked;
        static bool StartKey => Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Offered = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Offered) return;
            Offered = true;
            string menuScene = FlightAudioSettings.Get().menuScene;
            // only when the game opens on the menu: pressing Play in the game scene in the editor goes straight in
            if (SceneManager.GetActiveScene().name != menuScene) return;
            var clip = Resources.Load<VideoClip>(VideoPath);
            if (clip == null) { Debug.LogWarning("[IntroCinematic] Resources/" + VideoPath + " bulunamadı (git lfs pull?), açılış animasyonu atlandı."); return; }

            var go = new GameObject("IntroCinematic");
            DontDestroyOnLoad(go);
            var intro = go.AddComponent<IntroCinematic>();
            intro.Begin(clip, Resources.Load<AudioClip>(AudioPath), menuScene);
        }

        void Begin(VideoClip clip, AudioClip sound, string menuScene)
        {
            Instance = this;
            _menuScene = menuScene;
            Phase = Step.Preparing;

            // the menu waits: no buttons, and Enter / Space must not start the game from under the video
            _menu = FindAnyObjectByType<MainMenu>();
            if (_menu != null) _menu.enabled = false;
            Cursor.visible = false;

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.clip = sound;
            _audio.loop = false;
            _audio.spatialBlend = 0f;
            _audio.priority = 0;
            _audio.ignoreListenerVolume = true;   // everything else is held silent through the listener
            _audio.ignoreListenerPause = true;
            if (sound == null) Debug.LogWarning("[IntroCinematic] Resources/" + AudioPath + " bulunamadı, animasyon sessiz oynayacak.");
            else if (sound.loadState == AudioDataLoadState.Unloaded) sound.LoadAudioData();   // the clip is not set to preload

            _video = gameObject.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.source = VideoSource.VideoClip;
            _video.clip = clip;
            _video.renderMode = VideoRenderMode.APIOnly;              // drawn in OnGUI, so post effects stay off it
            _video.audioOutputMode = VideoAudioOutputMode.None;       // the sound comes from the separate file
            _video.isLooping = false;
            _video.errorReceived += (v, message) => { _failed = true; Debug.LogWarning("[IntroCinematic] video açılamadı: " + message); };
            _video.loopPointReached += v => _videoEnded = true;
            _video.Prepare();

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_reloading && scene.name == _menuScene)
            {
                _reloading = false;
                Phase = Step.Out;   // the menu has started afresh under the black screen
                return;
            }
            // something else loaded a scene while the intro was on (a test, a debug shortcut): get out of the way
            AudioListener.volume = SettingsMenu.Master;
            Cursor.visible = true;
            Destroy(gameObject);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            switch (Phase)
            {
                case Step.Preparing:
                    _wait += dt;
                    if (StartKey) _startAsked = true;
                    if (_failed || _wait > PrepareTimeout) { Finish(); break; }
                    if (_audio.clip != null && _audio.clip.loadState == AudioDataLoadState.Failed)
                    {
                        Debug.LogWarning("[IntroCinematic] ses yüklenemedi, animasyon sessiz oynayacak.");
                        _audio.clip = null;
                    }
                    bool soundReady = _audio.clip == null || _audio.clip.loadState == AudioDataLoadState.Loaded;
                    if (_video.isPrepared && soundReady) Phase = Step.Waiting;
                    break;

                case Step.Waiting:
                    if (_failed) { Finish(); break; }
                    if (StartKey) _startAsked = true;
                    if (_startAsked)
                    {
                        // the sound starts and the picture follows its clock frame by frame (see Follow)
                        _audio.volume = SettingsMenu.Master;
                        if (_audio.clip != null) _audio.Play();
                        _free = !_video.canStep;    // a player that cannot be stepped runs on its own clock
                        _video.Play();              // a player that was never started cannot be stepped either
                        Phase = Step.Playing;
                    }
                    break;

                case Step.Playing:
                    _played += dt;
                    if (_failed) { Finish(); break; }
                    bool sounding = _audio.clip != null && _audio.isPlaying;
                    float clock = sounding ? _audio.time : _played;
                    if (!_free) Follow(clock);
                    // a player that never reports its end must not hold the last frame for ever
                    if (!_videoEnded && _played > (float)_video.length + 0.5f) _videoEnded = true;
                    if (!_videoEnded && _video.frame >= 0 && clock > 0.3f)
                        MaxDrift = Mathf.Max(MaxDrift, Mathf.Abs(clock - (float)(_video.frame / _video.frameRate)));

                    if (_played > SkipAfter && !_skip)
                    {
                        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) _skip = true;
                        else if (Input.anyKeyDown) _hintUntil = Time.unscaledTime + 2.5f;
                    }

                    if (_skip)
                    {
                        _gain = Mathf.MoveTowards(_gain, 0f, dt / SkipFade);
                        _black = Mathf.MoveTowards(_black, 1f, dt / SkipFade);
                        _audio.volume = SettingsMenu.Master * _gain;
                        if (_gain <= 0f && _black >= 1f) Finish();
                        break;
                    }

                    _audio.volume = SettingsMenu.Master;
                    // picture: up from black on the first frame, down to black when the video is over
                    if (_videoEnded) _black = Mathf.MoveTowards(_black, 1f, dt / VideoFade);
                    else if (_video.texture != null && _video.frame >= 0) _black = 0f;
                    // the sound may outlast the picture: the screen stays black until it has ended
                    if (_videoEnded && _black >= 1f && !sounding && _played > 0.5f) Finish();
                    break;

                case Step.Out:
                    _black = Mathf.MoveTowards(_black, 0f, dt / MenuFade);
                    if (_black <= 0f)
                    {
                        AudioListener.volume = SettingsMenu.Master;
                        Destroy(gameObject);
                    }
                    break;
            }
        }

        /// <summary>
        /// Shows the frame that belongs to the given moment of the sound. The player stays paused and is stepped,
        /// so the picture cannot run ahead of or fall behind the sound; after a long hitch it jumps instead of crawling.
        /// </summary>
        void Follow(float clock)
        {
            if (_video.isPlaying) _video.Pause();   // from here on only the sound moves the picture
            long want = (long)Mathf.Floor(clock * (float)_video.frameRate);
            if (want > (long)_video.frameCount - 1) { _videoEnded = true; return; }
            long have = _video.frame;
            if (have >= want) { _asked = -1; return; }
            if (_asked > have && Time.unscaledTime - _askedAt < 0.5f) return;   // the frame asked for is on its way
            if (want - have > 6) { _video.frame = want; _asked = want; }
            else { _video.StepForward(); _asked = have + 1; }
            _askedAt = Time.unscaledTime;
        }

        void LateUpdate()
        {
            // the menu's own sounds stay silent under the intro and come up with the menu
            AudioListener.volume = Phase == Step.Out ? SettingsMenu.Master * (1f - _black) : 0f;
        }

        /// <summary>Ends the intro: the menu scene starts again under black, so its own entrance plays as usual.</summary>
        void Finish()
        {
            if (Phase == Step.Loading || Phase == Step.Out) return;
            Phase = Step.Loading;
            _black = 1f;
            if (_audio != null) _audio.Stop();
            if (_video != null) _video.Stop();
            _reloading = true;
            SceneManager.LoadScene(_menuScene);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = -1000;   // above every other screen
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);

            if (Phase == Step.Out)
            {
                GUI.color = new Color(0f, 0f, 0f, _black);
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
            }
            else
            {
                GUI.color = Color.black;
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
                var frame = Phase == Step.Playing && _video != null ? _video.texture : null;
                if (frame != null && _black < 1f)
                {
                    float light = 1f - _black;
                    GUI.color = new Color(light, light, light, 1f);
                    GUI.DrawTexture(screen, frame, ScaleMode.ScaleToFit, false);
                }
                if (Phase == Step.Preparing || Phase == Step.Waiting) DrawPressSpace();
                if (Phase == Step.Playing && !_skip && Time.unscaledTime < _hintUntil)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.55f);
                    var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontSize = Mathf.RoundToInt(Screen.height * 0.022f) };
                    GUI.Label(new Rect(0f, 0f, Screen.width - Screen.height * 0.03f, Screen.height - Screen.height * 0.03f), "Space: geç", style);
                }
            }
            GUI.color = color;
            GUI.matrix = matrix;
        }

        GUIStyle _pressStyle;

        /// <summary>Simsiyah ekranda ortada kalın, yavaşça nefes alan "Press "Space" to Play".</summary>
        void DrawPressSpace()
        {
            var m = GUI.matrix;
            UIKit.Begin();   // 1920x1080 referans
            if (_pressStyle == null)
                _pressStyle = new GUIStyle(UIKit.Huge) { fontSize = 72, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            float t = Time.unscaledTime;
            float breathe = 0.6f + 0.4f * (0.5f + 0.5f * Mathf.Sin(t * 2.6f));
            float a = _startAsked ? 1f : breathe;
            var r = new Rect(0f, UIKit.RefH * 0.5f - 60f, UIKit.RefW, 120f);
            // siyah ekran GUI.color = siyah ile çizildi; sıfırlanmazsa yazı da siyaha boyanır
            var c = GUI.color;
            GUI.color = Color.white;
            UIKit.Print(r, "Press \"Space\" to Play", _pressStyle, new Color(1f, 1f, 1f, a), false);
            GUI.color = c;
            GUI.matrix = m;
        }
    }
}
