using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>Which footstep AudioEvent to use per ground surface (matched by Physics Material name or tag).</summary>
    [CreateAssetMenu(menuName = "Game Audio/Footstep Surface Set", fileName = "FootstepSurfaces", order = 2)]
    public class FootstepSurfaceSet : ScriptableObject
    {
        [Serializable]
        public class Surface
        {
            [Tooltip("Just a label for you.")]
            public string label = "Grass";
            [Tooltip("Physics Material name on the ground collider (e.g. 'Grass'). Empty = not used.")]
            public string physicsMaterialName = "";
            [Tooltip("Tag on the ground object (e.g. 'Wood'). Empty = not used. Material name is checked first.")]
            public string tag = "";
            public AudioEvent audioEvent;
        }

        [Tooltip("Used when nothing matches.")]
        public AudioEvent defaultEvent;
        public List<Surface> surfaces = new List<Surface>();

        /// <summary>Pick the event for a surface. Material name wins over tag; falls back to defaultEvent.</summary>
        public AudioEvent Resolve(string physicsMaterialName, string objectTag)
        {
            string mat = CleanMaterialName(physicsMaterialName);
            if (!string.IsNullOrEmpty(mat))
                foreach (var s in surfaces)
                    if (s != null && s.audioEvent != null && !string.IsNullOrEmpty(s.physicsMaterialName)
                        && string.Equals(s.physicsMaterialName.Trim(), mat, StringComparison.OrdinalIgnoreCase))
                        return s.audioEvent;

            if (!string.IsNullOrEmpty(objectTag))
                foreach (var s in surfaces)
                    if (s != null && s.audioEvent != null && !string.IsNullOrEmpty(s.tag)
                        && string.Equals(s.tag.Trim(), objectTag, StringComparison.OrdinalIgnoreCase))
                        return s.audioEvent;

            return defaultEvent;
        }

        /// <summary>Unity appends " (Instance)" to runtime material copies; strip it.</summary>
        public static string CleanMaterialName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            const string suffix = " (Instance)";
            while (name.EndsWith(suffix, StringComparison.Ordinal)) name = name.Substring(0, name.Length - suffix.Length);
            return name.Trim();
        }
    }
}
