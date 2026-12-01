using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace GameAudioToolkit
{
    /// <summary>Clip-name helpers: "footstep_grass_03" -> stem "footstep_grass".</summary>
    public static class ClipNameUtility
    {
        static readonly Regex TrailingNumber = new Regex(@"^(?<stem>.*?)[\s_\-\.]*\(?\d+\)?$", RegexOptions.Compiled);
        static readonly Regex TrailingSeparators = new Regex(@"[\s_\-\.]+$", RegexOptions.Compiled);

        /// <summary>Removes a trailing variation number and separators. Names without a number are returned trimmed.</summary>
        public static string GetStem(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return string.Empty;
            string name = clipName.Trim();
            var m = TrailingNumber.Match(name);
            string stem = m.Success ? m.Groups["stem"].Value : name;
            stem = TrailingSeparators.Replace(stem, "");
            return string.IsNullOrEmpty(stem) ? name : stem;
        }

        /// <summary>Groups names by stem (case-insensitive), keeping first-seen order; names inside a group are sorted.</summary>
        public static List<KeyValuePair<string, List<string>>> GroupByStem(IEnumerable<string> names)
        {
            var order = new List<string>();
            var map = new Dictionary<string, List<string>>(System.StringComparer.OrdinalIgnoreCase);
            var displayStem = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var n in names)
            {
                if (string.IsNullOrEmpty(n)) continue;
                string stem = GetStem(n);
                if (!map.TryGetValue(stem, out var list))
                {
                    list = new List<string>();
                    map[stem] = list;
                    displayStem[stem] = stem;
                    order.Add(stem);
                }
                list.Add(n);
            }
            var result = new List<KeyValuePair<string, List<string>>>();
            foreach (var s in order)
            {
                var list = map[s];
                list.Sort(System.StringComparer.OrdinalIgnoreCase);
                result.Add(new KeyValuePair<string, List<string>>(displayStem[s], list));
            }
            return result;
        }

        /// <summary>True if the name suggests a looping sound ("engine_loop", "LoopAmb", "wind-lp" is NOT detected).</summary>
        public static bool LooksLikeLoop(string name)
        {
            return !string.IsNullOrEmpty(name) && name.IndexOf("loop", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
