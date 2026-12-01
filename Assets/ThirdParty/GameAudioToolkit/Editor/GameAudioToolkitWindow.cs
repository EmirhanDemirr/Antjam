using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    /// <summary>Window > Game Audio Toolkit: event list with diagnostics, preview, bulk creation from clips, library sync.</summary>
    public class GameAudioToolkitWindow : EditorWindow
    {
        class Row { public AudioEvent evt; public string path; public List<AudioDiagnostic> issues; }

        List<Row> _rows = new List<Row>();
        List<AudioEventAssetCreator.PlannedEvent> _plan;
        Vector2 _scroll, _planScroll;
        bool _onlyProblems;
        string _search = "";

        [MenuItem("Window/Game Audio Toolkit")]
        public static void Open() { GetWindow<GameAudioToolkitWindow>("Game Audio Toolkit").Show(); }

        void OnEnable() { Refresh(); }
        void OnProjectChange() { Refresh(); Repaint(); }

        void Refresh()
        {
            var events = AssetDatabase.FindAssets("t:" + nameof(AudioEvent))
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(p => new { p, e = AssetDatabase.LoadAssetAtPath<AudioEvent>(p) })
                .Where(x => x.e != null).ToList();
            bool mixerExpected = events.Any(x => x.e.mixerGroup != null);
            _rows = events.Select(x => new Row { evt = x.e, path = x.p, issues = AudioEventDiagnostics.Check(x.e, mixerExpected) })
                          .OrderBy(r => r.path).ToList();
        }

        void OnGUI()
        {
            DrawCreateSection();
            EditorGUILayout.Space();
            DrawLibrarySection();
            EditorGUILayout.Space();
            DrawEventList();
        }

        void DrawCreateSection()
        {
            EditorGUILayout.LabelField("Create AudioEvents from clips", EditorStyles.boldLabel);
            var selected = Selection.GetFiltered<AudioClip>(SelectionMode.Assets);
            EditorGUILayout.LabelField($"Selected AudioClips in Project window: {selected.Length}", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(selected.Length == 0))
            {
                if (GUILayout.Button("Create AudioEvent(s) from selected clips…"))
                    _plan = AudioEventAssetCreator.Plan(selected);
            }

            if (_plan == null) return;
            EditorGUILayout.HelpBox("Planned (grouped by name: footstep_grass_01..05 → footstep_grass). Nothing is created until you confirm.", MessageType.Info);
            _planScroll = EditorGUILayout.BeginScrollView(_planScroll, GUILayout.MaxHeight(150));
            foreach (var p in _plan)
                EditorGUILayout.LabelField((p.alreadyExists ? "[exists, skip] " : "") + p.assetPath, $"{p.clips.Count} clip(s)");
            EditorGUILayout.EndScrollView();
            int toCreate = _plan.Count(p => !p.alreadyExists);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(toCreate == 0))
                {
                    if (GUILayout.Button($"Create {toCreate} asset(s)")
                        && EditorUtility.DisplayDialog("Create AudioEvents", $"Create {toCreate} AudioEvent asset(s) next to their clips?\n(Asset creation can't be undone with Ctrl+Z; delete the assets to revert.)", "Create", "Cancel"))
                    {
                        var created = AudioEventAssetCreator.Create(_plan);
                        _plan = null;
                        Refresh();
                        if (created.Count > 0) { Selection.objects = created.ToArray(); EditorGUIUtility.PingObject(created[0]); }
                    }
                }
                if (GUILayout.Button("Cancel", GUILayout.Width(70))) _plan = null;
            }
        }

        void DrawLibrarySection()
        {
            EditorGUILayout.LabelField("String-id library (GameAudio.Play(\"id\"))", EditorStyles.boldLabel);
            var lib = FindLibrary();
            if (lib != null)
            {
                EditorGUILayout.ObjectField("Library", lib, typeof(AudioEventLibrary), false);
                if (GUILayout.Button("Add all AudioEvents to library (id = asset name)"))
                {
                    Undo.RecordObject(lib, "Add AudioEvents to library");
                    foreach (var r in _rows) if (!lib.Contains(r.evt.name)) lib.Add(r.evt.name, r.evt);
                    EditorUtility.SetDirty(lib);
                    AssetDatabase.SaveAssets();
                }
            }
            else if (GUILayout.Button("Create GameAudioLibrary (in a Resources folder)…"))
            {
                // Any folder named "Resources" works (e.g. Assets/<YourFolder>/Resources), so a team member
                // can keep the library inside their own folder.
                var path = EditorUtility.SaveFilePanelInProject("Create GameAudioLibrary",
                    AudioEventLibrary.DefaultResourcesName, "asset",
                    "Save inside a folder named 'Resources' and keep the name GameAudioLibrary. All AudioEvents are added (id = asset name).");
                if (string.IsNullOrEmpty(path))
                {
                    // cancelled
                }
                else if (!path.Contains("/Resources/") || System.IO.Path.GetFileNameWithoutExtension(path) != AudioEventLibrary.DefaultResourcesName)
                {
                    EditorUtility.DisplayDialog("Create library",
                        "The library must be named GameAudioLibrary and be inside a folder called 'Resources', otherwise GameAudio.Play(\"id\") can't find it.\n\n" + path, "OK");
                }
                else
                {
                    lib = CreateInstance<AudioEventLibrary>();
                    foreach (var r in _rows) lib.Add(r.evt.name, r.evt);
                    AssetDatabase.CreateAsset(lib, path);
                    AssetDatabase.SaveAssets();
                    EditorGUIUtility.PingObject(lib);
                }
                GUIUtility.ExitGUI(); // a modal file dialog was shown: end this IMGUI pass cleanly
            }
        }

        static AudioEventLibrary FindLibrary()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(AudioEventLibrary)))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Resources/") && System.IO.Path.GetFileNameWithoutExtension(path) == AudioEventLibrary.DefaultResourcesName)
                    return AssetDatabase.LoadAssetAtPath<AudioEventLibrary>(path);
            }
            return null;
        }

        void DrawEventList()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"AudioEvents in project ({_rows.Count})", EditorStyles.boldLabel);
                if (GUILayout.Button("Refresh", GUILayout.Width(70))) Refresh();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                _search = EditorGUILayout.TextField("Search", _search);
                _onlyProblems = GUILayout.Toggle(_onlyProblems, "Only problems", GUILayout.Width(110));
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var r in _rows)
            {
                if (r.evt == null) continue;
                if (!string.IsNullOrEmpty(_search) && r.evt.name.IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                bool hasProblem = r.issues.Any(i => i.severity != DiagnosticSeverity.Info);
                if (_onlyProblems && !hasProblem) continue;

                using (new EditorGUILayout.HorizontalScope())
                {
                    string icon = r.issues.Any(i => i.severity == DiagnosticSeverity.Error) ? "✖ " : hasProblem ? "⚠ " : "✔ ";
                    if (GUILayout.Button(icon + r.evt.name, EditorStyles.label)) { Selection.activeObject = r.evt; EditorGUIUtility.PingObject(r.evt); }
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"{r.evt.ValidClipCount} clips{(r.evt.loop ? ", loop" : "")}", EditorStyles.miniLabel);
                    using (new EditorGUI.DisabledScope(r.evt.ValidClipCount == 0))
                        if (GUILayout.Button("▶", GUILayout.Width(26))) EditorAudioPreview.Play(r.evt);
                }
                foreach (var i in r.issues)
                    EditorGUILayout.LabelField("    " + i.severity + ": " + i.message, EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();
            if (GUILayout.Button("■ Stop preview")) EditorAudioPreview.Stop();
        }

        void OnSelectionChange() { Repaint(); }
    }
}
