using System.Collections.Generic;
using Antjam.Core;
using Antjam.Level;
using Antjam.UI;
using GameAudioToolkit;
using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// The colony as a voice-chat lobby: who is talking, and how far away they sound.
    ///   - Name tags: a kiwi that speaks gets a name plate at its feet ("PLAYER 7") with moving level bars, for as
    ///     long as its voice sounds. Kiwis close by show their name faintly even when silent. Black and white,
    ///     like the rest of the interface. At the feet, because the place over the head belongs to the emoji bubbles.
    ///   - Microphone colour: a kiwi's voice from far away loses its highs and lows, as if it came through a
    ///     small microphone. Unity's own filters on the voice that is sounding, taken off again when it ends.
    /// Nothing in the game calls this. It starts with GameVoices, hears of every kiwi voice from FlightAudio.Voiced
    /// (and of the falling whistles from FallWhistles) and finds the kiwi standing at that place.
    /// Every part has its switch in FlightAudioSettings ("Sesli sohbet hissi").
    /// </summary>
    [DefaultExecutionOrder(955)]
    public sealed class VoiceLobby : MonoBehaviour
    {
        public static VoiceLobby Instance { get; private set; }
        /// <summary>Kiwis whose voice is sounding right now, and the most at one moment so far. For tests.</summary>
        public int SpeakingNow { get; private set; }
        public int MostSpeakingAtOnce { get; private set; }
        /// <summary>Voices that were matched to a kiwi so far, and voices nobody was standing at (the player's own).</summary>
        public int MatchedVoices { get; private set; }
        public int UnmatchedVoices { get; private set; }
        /// <summary>Tags drawn in the last frame (speaking ones, and all).</summary>
        public int SpeakingTagsDrawn { get; private set; }
        public int TagsDrawn { get; private set; }
        /// <summary>Voices being filtered right now, and the cutoffs (Hz) of the one set last.</summary>
        public int FilteredNow { get; private set; }
        public float LastLowPass { get; private set; } = 22000f;
        public float LastHighPass { get; private set; } = 10f;
        public float LastVoiceDistance { get; private set; }
        /// <summary>The longest this script took in one frame so far (Update and drawing), in milliseconds. For tests.</summary>
        public float WorstUpdateMs { get; private set; }
        public float WorstDrawMs { get; private set; }
        readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();

        const float TagHeight = -0.08f;      // metres above the kiwi's feet: just under it
        const float TagLinger = 0.9f;        // seconds a tag stays after the voice ends
        const float MicLowPassFar = 3200f, MicHighPassFar = 450f;   // cutoffs at full distance and full amount

        sealed class Line
        {
            public KiwiNPC npc;
            public AudioHandle handle;   // a voice of the audio toolkit's pool...
            public AudioSource source;   // ...or a source of our own (the falling whistles)
            public bool own;
        }

        sealed class Tag
        {
            public KiwiNPC npc;
            public string name;
            public float spokeAt = -100f, seed;
            public bool speaking;
        }

        sealed class Filters
        {
            public AudioLowPassFilter low;
            public AudioHighPassFilter high;
            public int frame;
            public bool on;
        }

        struct Drawn { public Tag tag; public float distance, alpha; public bool speaking; }

        FlightAudioSettings _s;
        GameManager _game;
        Camera _camera;
        float _nextSearch;
        readonly List<Line> _lines = new List<Line>();
        readonly Dictionary<KiwiNPC, Tag> _tags = new Dictionary<KiwiNPC, Tag>();
        readonly Dictionary<AudioSource, Filters> _filters = new Dictionary<AudioSource, Filters>();
        readonly List<AudioSource> _dead = new List<AudioSource>();
        readonly List<Drawn> _draw = new List<Drawn>();
        GUIStyle _style;
        readonly GUIContent _content = new GUIContent();
        int _nextNumber = 2;   // PLAYER 1 is the rival

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake() { Instance = this; _s = FlightAudioSettings.Get(); }

        void OnEnable() { FlightAudio.Voiced += OnVoiced; }

        void OnDisable()
        {
            FlightAudio.Voiced -= OnVoiced;
            foreach (var pair in _filters) Switch(pair.Value, false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ who is speaking

        void OnVoiced(string id, Vector3 position, AudioHandle handle)
        {
            var npc = Who(position);
            if (npc == null) { UnmatchedVoices++; return; }
            Add(new Line { npc = npc, handle = handle, source = handle.Source });
        }

        /// <summary>A kiwi sounds through a source that is not the audio toolkit's (the falling whistle).</summary>
        public void Speak(KiwiNPC npc, AudioSource source)
        {
            if (npc == null || source == null) return;
            Add(new Line { npc = npc, source = source, own = true });
        }

        void Add(Line line)
        {
            MatchedVoices++;
            _lines.Add(line);
            var tag = TagOf(line.npc);
            tag.spokeAt = Time.unscaledTime; tag.speaking = true;
        }

        // the kiwi standing where the voice came from; nobody if it is the player's own voice
        KiwiNPC Who(Vector3 position)
        {
            if (_game != null && _game.kiwi != null && (_game.kiwi.transform.position - position).sqrMagnitude < 0.04f) return null;
            var voices = GameVoices.Instance;
            if (voices == null) return null;
            KiwiNPC best = null; float bestSqr = 1.5f * 1.5f;
            foreach (var npc in voices.Npcs)
            {
                if (npc == null) continue;
                float sqr = (npc.Position - position).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = npc; }
            }
            return best;
        }

        Tag TagOf(KiwiNPC npc)
        {
            if (_tags.TryGetValue(npc, out var tag)) return tag;
            // the colony names its kiwis Kiwi_0, Kiwi_1 ...: the same kiwi keeps the same number
            int number = -1;
            string n = npc.name;
            int cut = n.LastIndexOf('_');
            if (cut >= 0 && int.TryParse(n.Substring(cut + 1), out int index)) number = index + 2;
            if (number < 2) number = _nextNumber;
            if (number >= _nextNumber) _nextNumber = number + 1;
            tag = new Tag { npc = npc, name = "PLAYER " + number, seed = Random.value * 10f };
            _tags[npc] = tag;
            return tag;
        }

        /// <summary>The name a kiwi goes by ("PLAYER 7"). For tests.</summary>
        public string NameOf(KiwiNPC npc) { return npc != null ? TagOf(npc).name : null; }

        static bool Sounding(Line line)
        {
            if (line.npc == null) return false;
            if (line.own) return line.source != null && line.source.isPlaying;
            return line.handle.IsValid;
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            _watch.Restart();
            Step();
            float ms = (float)_watch.Elapsed.TotalMilliseconds;
            if (ms > WorstUpdateMs) WorstUpdateMs = ms;
        }

        void Step()
        {
            float now = Time.unscaledTime;
            if (now >= _nextSearch)
            {
                _nextSearch = now + 1f;
                if (_game == null) _game = FindAnyObjectByType<GameManager>();
                _camera = Camera.main;
                if (_tags.Count > 400) Forget();
            }

            var director = FlightAudioDirector.Instance;
            Transform listener = director != null ? director.Listener : null;
            Vector3 ear = listener != null ? listener.position : Vector3.zero;

            foreach (var pair in _tags) pair.Value.speaking = false;
            int filtered = 0;
            for (int i = _lines.Count - 1; i >= 0; i--)
            {
                var line = _lines[i];
                if (!Sounding(line)) { _lines.RemoveAt(i); continue; }
                var tag = TagOf(line.npc);
                tag.speaking = true; tag.spokeAt = now;
                if (_s.voiceMic && listener != null && Colour(line, ear)) filtered++;
            }
            int speaking = 0;
            foreach (var pair in _tags) if (pair.Value.speaking) speaking++;
            SpeakingNow = speaking;
            if (speaking > MostSpeakingAtOnce) MostSpeakingAtOnce = speaking;
            FilteredNow = filtered;

            // a voice that ended, or whose source went on to play something else: its filters come off
            int frame = Time.frameCount;
            _dead.Clear();
            foreach (var pair in _filters)
            {
                if (pair.Key == null) { _dead.Add(pair.Key); continue; }
                if (pair.Value.on && pair.Value.frame != frame) Switch(pair.Value, false);
            }
            for (int i = 0; i < _dead.Count; i++) _filters.Remove(_dead[i]);

            Choose(now);
        }

        void Forget()
        {
            var gone = new List<KiwiNPC>();
            foreach (var pair in _tags) if (pair.Key == null) gone.Add(pair.Key);
            foreach (var npc in gone) _tags.Remove(npc);
        }

        // ------------------------------------------------------------------ microphone colour

        // far away: less highs, less lows. True if this voice is being filtered.
        bool Colour(Line line, Vector3 ear)
        {
            var source = line.own ? line.source : line.handle.Source;
            if (source == null) return false;
            float distance = (source.transform.position - ear).magnitude;
            float t = Mathf.InverseLerp(_s.voiceMicNear, Mathf.Max(_s.voiceMicNear + 1f, _s.voiceMicFar), distance) * Mathf.Clamp01(_s.voiceMicAmount);
            if (t < 0.02f) return false;
            if (!_filters.TryGetValue(source, out var f))
            {
                f = new Filters { low = source.gameObject.AddComponent<AudioLowPassFilter>(), high = source.gameObject.AddComponent<AudioHighPassFilter>() };
                f.low.lowpassResonanceQ = 1f; f.high.highpassResonanceQ = 1f;
                _filters[source] = f;
            }
            // (equal steps of pitch, not of hertz)
            f.low.cutoffFrequency = 22000f * Mathf.Pow(MicLowPassFar / 22000f, t);
            f.high.cutoffFrequency = 10f * Mathf.Pow(MicHighPassFar / 10f, t);
            f.frame = Time.frameCount;
            Switch(f, true);
            LastLowPass = f.low.cutoffFrequency; LastHighPass = f.high.cutoffFrequency; LastVoiceDistance = distance;
            return true;
        }

        static void Switch(Filters f, bool on)
        {
            if (f.on == on && (f.low == null || f.low.enabled == on)) return;
            f.on = on;
            if (f.low != null) f.low.enabled = on;
            if (f.high != null) f.high.enabled = on;
        }

        // ------------------------------------------------------------------ name tags

        // which tags to draw this frame: the speakers first, then the kiwis close by
        void Choose(float now)
        {
            _draw.Clear();
            if (!_s.voiceTags || _camera == null || _game == null) return;
            var state = _game.CurrentState;
            if (state != GameManager.State.Play && state != GameManager.State.Intro) return;
            var voices = GameVoices.Instance;
            if (voices == null) return;

            Vector3 eye = _camera.transform.position;
            float range = _s.voiceTagRange, near = state == GameManager.State.Play ? _s.voiceTagNearRange : 0f;
            foreach (var npc in voices.Npcs)
            {
                if (npc == null) continue;
                float distance = (npc.Position - eye).magnitude;
                if (distance > range) continue;
                _tags.TryGetValue(npc, out var tag);
                float since = tag != null ? now - tag.spokeAt : 100f;
                bool speaking = tag != null && tag.speaking;
                float voice = speaking ? 1f : Mathf.Clamp01(1f - (since - 0.15f) / TagLinger);
                float idle = distance < near ? 0.5f * Mathf.Clamp01((near - distance) / (near * 0.25f)) : 0f;
                float alpha = Mathf.Max(voice, idle);
                if (alpha <= 0.02f) continue;
                if (tag == null) tag = TagOf(npc);
                _draw.Add(new Drawn { tag = tag, distance = distance, alpha = alpha, speaking = voice > 0.02f });
            }
            if (_draw.Count > _s.voiceTagMax)
            {
                // speakers before the silent, the near before the far
                _draw.Sort((a, b) => a.speaking != b.speaking ? (a.speaking ? -1 : 1) : a.distance.CompareTo(b.distance));
                _draw.RemoveRange(_s.voiceTagMax, _draw.Count - _s.voiceTagMax);
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = 10;   // behind the HUD and the emoji bubbles
            if (_draw.Count == 0 || _camera == null) { TagsDrawn = SpeakingTagsDrawn = 0; return; }
            _watch.Restart();
            UIKit.Begin();
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
                _style.padding = new RectOffset(0, 0, 0, 0); _style.margin = new RectOffset(0, 0, 0, 0);
            }
            float time = Time.unscaledTime;
            int drawn = 0, speakers = 0;
            for (int i = 0; i < _draw.Count; i++)
            {
                var d = _draw[i];
                var npc = d.tag.npc;
                if (npc == null) continue;
                // görünen (interpolasyonlu) gövdeyi izle: fizik konumu 50 Hz'de adım adım ilerler, plaka titremesin
                if (!UIKit.WorldToGUI(_camera, npc.transform.position + Vector3.up * TagHeight, out Vector2 g)) continue;
                if (g.x < -100f || g.x > UIKit.RefW + 100f || g.y < -50f || g.y > UIKit.RefH + 50f) continue;

                float sc = Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(6f, 40f, d.distance));
                float h = 28f * sc, pad = 10f * sc;
                _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(19f * sc * 0.5f) * 2);   // even sizes only: fewer glyph sets to draw
                _content.text = d.tag.name;
                float textWidth = _style.CalcSize(_content).x;
                float bars = d.speaking ? 19f * sc : 0f;
                float w = pad * 2f + bars + textWidth;
                var r = new Rect(g.x - w * 0.5f, g.y + 4f * sc, w, h);

                float a = d.alpha;
                if (d.speaking) UIKit.Round(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.9f * a), h * 0.5f + 2f);
                UIKit.Round(r, new Color(0f, 0f, 0f, (d.speaking ? 0.92f : 0.6f) * a), h * 0.5f);
                if (d.speaking)
                {
                    // three bars that move while the voice sounds, and settle when it stops
                    float level = d.tag.speaking ? 1f : 0.25f;
                    for (int k = 0; k < 3; k++)
                    {
                        float beat = 0.3f + 0.7f * Mathf.Abs(Mathf.Sin(time * (13f + k * 4.3f) + d.tag.seed + k * 1.7f));
                        float bh = Mathf.Max(2f, (h - 10f * sc) * beat * level);
                        UIKit.Rect(new Rect(r.x + pad + k * 5.5f * sc, r.center.y - bh * 0.5f, 3.5f * sc, bh), new Color(1f, 1f, 1f, a));
                    }
                    speakers++;
                }
                _style.normal.textColor = new Color(1f, 1f, 1f, a);
                GUI.Label(new Rect(r.x + pad + bars, r.y, textWidth + 2f, h), _content, _style);
                drawn++;
            }
            TagsDrawn = drawn; SpeakingTagsDrawn = speakers;
            float ms = (float)_watch.Elapsed.TotalMilliseconds;
            if (ms > WorstDrawMs) WorstDrawMs = ms;
        }
    }
}
