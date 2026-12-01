using UnityEditor;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    [CustomEditor(typeof(AudioEvent)), CanEditMultipleObjects]
    public class AudioEventEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var e = (AudioEvent)target;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = e.ValidClipCount > 0;
                if (GUILayout.Button("▶ Preview (random)")) EditorAudioPreview.Play(e);
                GUI.enabled = true;
                if (GUILayout.Button("■ Stop", GUILayout.Width(70))) EditorAudioPreview.Stop();
            }
            if (EditorAudioPreview.LastClip != null) EditorGUILayout.LabelField("Last preview clip", EditorAudioPreview.LastClip.name, EditorStyles.miniLabel);

            foreach (var d in AudioEventDiagnostics.Check(e, false))
                EditorGUILayout.HelpBox(d.message, d.severity == DiagnosticSeverity.Error ? MessageType.Error : d.severity == DiagnosticSeverity.Warning ? MessageType.Warning : MessageType.Info);

            DrawDefaultInspector();
        }
    }
}
