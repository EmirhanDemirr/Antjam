using System;
using System.Collections.Generic;
using System.IO;
using Antjam.Core;
using Antjam.Flight;
using Antjam.Wings;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>One recorded run: where the kiwi was, ten times a second, and the wing it flew.</summary>
    [Serializable]
    public sealed class GhostRun
    {
        public float duration;
        public int score;
        /// <summary>Depth of the pit the run was flown in: a run from a pit of another size is not a fair rival.</summary>
        public float pitHeight;
        public Vector2[] wingPoints;
        public float wood, metal, fabric;
        public List<float> time = new List<float>();
        public List<Vector3> position = new List<Vector3>();
        public List<Vector3> euler = new List<Vector3>();
        public List<float> tuck = new List<float>();
        public List<bool> air = new List<bool>();
    }

    /// <summary>
    /// The rival: the fastest run so far, flying alongside as "PLAYER 1". No network; a recording.
    ///   - Every run is recorded while it is played (position, rotation, wings folded or not, ten times a second).
    ///   - A run that reaches the exit faster than the stored one replaces it (a file in the player's data folder).
    ///   - On the next run the stored one is played back on the same clock, so the two can be raced.
    ///   - With nothing stored, a run shipped with the game is used (Resources/GhostDefault, made from the editor
    ///     menu Tools > Fatih > En iyi koşuyu varsayılan hayalet yap).
    /// The rival is only a picture of a kiwi: it has no collider and changes nothing in the game.
    /// </summary>
    public sealed class GhostRival : MonoBehaviour
    {
        public const string FileName = "ghost_best.json";
        public const string DefaultResourcesName = "GhostDefault";
        public const string Label = "PLAYER 1";
        const float SampleSeconds = 0.1f;

        public static GhostRival Instance { get; private set; }
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The run being raced against, null if there is none.</summary>
        public GhostRun Rival { get; private set; }
        /// <summary>The rival's kiwi in the scene, null while it is not shown.</summary>
        public Transform RivalTransform => _visual != null && _visual.activeSelf ? _visual.transform : null;
        /// <summary>Metres the rival is above (+) or below (-) the player right now.</summary>
        public float HeightLead { get; private set; }
        public bool RivalFinished { get; private set; }
        public int RecordedSamples => _recording != null ? _recording.time.Count : 0;
        /// <summary>Set when this run ended: true if it beat the rival (or there was none) and was stored.</summary>
        public bool StoredNewBest { get; private set; }

        KiwiMovesSettings _settings;
        KiwiController _kiwi;
        GameManager _game;
        GhostRun _recording;
        float _nextSample;
        bool _saved;

        GameObject _visual;
        KiwiLook _look;
        WingRig _rig;
        int _cursor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            _settings = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
        }

        void Start()
        {
            _game = FindAnyObjectByType<GameManager>();
            _recording = new GhostRun();
            Rival = Load();
            var field = Antjam.Wind.WindField.Instance;
            if (field != null)
            {
                _recording.pitHeight = field.pitHeight;
                // recorded in a pit of another depth (the level was resized since): leave it out
                if (Rival != null && Rival.pitHeight > 0f && Mathf.Abs(Rival.pitHeight - field.pitHeight) > 1f) Rival = null;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_visual != null) Destroy(_visual);
        }

        // ------------------------------------------------------------------ storage

        public static GhostRun Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var run = JsonUtility.FromJson<GhostRun>(File.ReadAllText(FilePath));
                    if (Valid(run)) return run;
                }
            }
            catch (Exception e) { Debug.LogWarning("[GhostRival] The stored run could not be read: " + e.Message); }
            var shipped = Resources.Load<TextAsset>(DefaultResourcesName);
            if (shipped != null)
            {
                try
                {
                    var run = JsonUtility.FromJson<GhostRun>(shipped.text);
                    if (Valid(run)) return run;
                }
                catch (Exception e) { Debug.LogWarning("[GhostRival] The shipped run could not be read: " + e.Message); }
            }
            return null;
        }

        static bool Valid(GhostRun run)
        {
            return run != null && run.time != null && run.time.Count >= 2 && run.position != null && run.position.Count == run.time.Count
                   && run.euler != null && run.euler.Count == run.time.Count;
        }

        void Save()
        {
            _saved = true;
            _recording.duration = _game != null ? _game.PlayTime : (_recording.time.Count > 0 ? _recording.time[_recording.time.Count - 1] : 0f);
            _recording.score = RunScore.Instance != null ? RunScore.Instance.Total : 0;
            var design = _kiwi.Design;
            if (design != null) { _recording.wingPoints = (Vector2[])design.points.Clone(); _recording.wood = design.wood; _recording.metal = design.metal; _recording.fabric = design.fabric; }
            if (!Valid(_recording)) return;
            // only a faster escape takes the rival's place
            if (Rival != null && Rival.duration > 0f && _recording.duration >= Rival.duration) return;
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(_recording));
                StoredNewBest = true;
            }
            catch (Exception e) { Debug.LogWarning("[GhostRival] The run could not be stored: " + e.Message); }
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (!_settings.ghostEnabled || _game == null || _kiwi == null) return;
            var state = _game.CurrentState;
            float clock = _game.PlayTime;

            if (state == GameManager.State.Ending && !_saved) Save();

            if (state == GameManager.State.Play && !_saved && clock >= _nextSample)
            {
                _nextSample = clock + SampleSeconds;
                _recording.time.Add(clock);
                _recording.position.Add(_kiwi.transform.position);
                _recording.euler.Add(_kiwi.transform.eulerAngles);
                _recording.tuck.Add(_kiwi.Tuck);
                _recording.air.Add(_kiwi.CurrentMode == KiwiController.Mode.Air || _kiwi.CurrentMode == KiwiController.Mode.WallRun);
            }

            Playback(clock, state);
        }

        void Playback(float clock, GameManager.State state)
        {
            var run = Rival;
            if (run == null) return;
            // the rival flies while the game is being played; in the ending it is out of the way
            bool show = state == GameManager.State.Play || state == GameManager.State.Paused || state == GameManager.State.Designing;
            float first = run.time[0], last = run.time[run.time.Count - 1];
            RivalFinished = clock > last;
            if (!show || clock < first || RivalFinished)
            {
                if (_visual != null && _visual.activeSelf) _visual.SetActive(false);
                return;
            }
            if (_visual == null && !Build(run)) { Rival = null; return; }
            if (!_visual.activeSelf) _visual.SetActive(true);

            // where the rival was at this moment of its run
            if (_cursor >= run.time.Count - 1 || run.time[_cursor] > clock) _cursor = 0;
            while (_cursor < run.time.Count - 2 && run.time[_cursor + 1] <= clock) _cursor++;
            float t0 = run.time[_cursor], t1 = run.time[_cursor + 1];
            float k = t1 > t0 ? Mathf.Clamp01((clock - t0) / (t1 - t0)) : 0f;
            Vector3 position = Vector3.Lerp(run.position[_cursor], run.position[_cursor + 1], k);
            Quaternion rotation = Quaternion.Slerp(Quaternion.Euler(run.euler[_cursor]), Quaternion.Euler(run.euler[_cursor + 1]), k);
            _visual.transform.SetPositionAndRotation(position, rotation);

            bool air = run.air.Count > _cursor && run.air[_cursor];
            float tuck = run.tuck.Count > _cursor + 1 ? Mathf.Lerp(run.tuck[_cursor], run.tuck[_cursor + 1], k) : 0f;
            if (_look != null)
            {
                _look.flying = Mathf.MoveTowards(_look.flying, air ? 1f : 0f, Time.deltaTime * 4f);
                float speed = (run.position[_cursor + 1] - run.position[_cursor]).magnitude / Mathf.Max(0.01f, t1 - t0);
                _look.run = air ? 0f : Mathf.Clamp01(speed / 6f);
            }
            if (_rig != null) _rig.UpdatePose(tuck, 0f, Time.deltaTime);
            HeightLead = position.y - _kiwi.transform.position.y;
        }

        // a kiwi that is only a picture, like the one in the game's ending
        bool Build(GhostRun run)
        {
            GameObject prefab = _game.player1VisualPrefab;
            if (prefab == null) return false;
            _visual = Instantiate(prefab);
            _visual.name = "[Moves] Rival (" + Label + ")";
            foreach (var collider in _visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var t in _visual.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;   // not seen by probes or the camera's collision
            _look = KiwiLook.Apply(_visual.transform);
            if (_look != null) _look.flying = 1f;

            var right = FindDeep(_visual.transform, "WingPivot_R");
            var left = FindDeep(_visual.transform, "WingPivot_L");
            if (right != null && left != null && run.wingPoints != null && run.wingPoints.Length >= 2)
            {
                _rig = _visual.AddComponent<WingRig>();
                _rig.rightPivot = right; _rig.leftPivot = left;
                _rig.wingMaterial = _game.wingMaterial;
                _rig.Build(new WingDesign { points = (Vector2[])run.wingPoints.Clone(), wood = run.wood, metal = run.metal, fabric = run.fabric });
            }
            return true;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform child in t)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
