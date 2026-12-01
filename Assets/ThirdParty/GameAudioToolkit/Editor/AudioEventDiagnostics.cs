using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    public enum DiagnosticSeverity { Info, Warning, Error }

    public struct AudioDiagnostic
    {
        public DiagnosticSeverity severity;
        public string message;
        public AudioDiagnostic(DiagnosticSeverity s, string m) { severity = s; message = m; }
        public override string ToString() { return severity + ": " + message; }
    }

    /// <summary>Static checks for AudioEvents. Pure (no AssetDatabase), so it is unit-testable.</summary>
    public static class AudioEventDiagnostics
    {
        /// <param name="mixerGroupExpected">True when other events in the project use a mixer group.</param>
        public static List<AudioDiagnostic> Check(AudioEvent e, bool mixerGroupExpected)
        {
            var list = new List<AudioDiagnostic>();
            if (e == null) return list;

            int total = e.clips != null ? e.clips.Length : 0;
            int valid = e.ValidClipCount;
            if (total == 0) list.Add(new AudioDiagnostic(DiagnosticSeverity.Error, "No clips assigned."));
            else if (valid < total) list.Add(new AudioDiagnostic(DiagnosticSeverity.Error, $"{total - valid} empty (null) clip slot(s)."));

            if (mixerGroupExpected && e.mixerGroup == null)
                list.Add(new AudioDiagnostic(DiagnosticSeverity.Warning, "No Audio Mixer group, but other events use one (it will bypass your mixer)."));

            bool nameSaysLoop = ClipNameUtility.LooksLikeLoop(e.name);
            int loopNamedClips = 0;
            if (e.clips != null)
                foreach (var c in e.clips)
                    if (c != null && ClipNameUtility.LooksLikeLoop(c.name)) { loopNamedClips++; nameSaysLoop = true; }
            if (nameSaysLoop && !e.loop)
                list.Add(new AudioDiagnostic(DiagnosticSeverity.Warning, "Name contains 'loop' but Loop is off."));
            if (e.loop && !nameSaysLoop && valid > 0)
                list.Add(new AudioDiagnostic(DiagnosticSeverity.Info, "Loop is on but no clip name contains 'loop' — intended?"));

            if (e.volumeMax <= 0f) list.Add(new AudioDiagnostic(DiagnosticSeverity.Warning, "Volume is 0 — this event is silent."));
            if (e.avoidRepeat > 0 && valid > 0 && e.avoidRepeat >= valid && valid > 1)
                list.Add(new AudioDiagnostic(DiagnosticSeverity.Info, $"Avoid Repeat {e.avoidRepeat} >= clip count {valid}; it acts as {valid - 1}."));
            if (e.loop && e.maxVoices == 0)
                list.Add(new AudioDiagnostic(DiagnosticSeverity.Info, "Looping event with unlimited voices — consider Max Voices."));
            return list;
        }
    }
}
