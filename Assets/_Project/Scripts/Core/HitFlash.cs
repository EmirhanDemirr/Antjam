using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Hasar geri bildirimi: kökün altındaki bütün görünür modeller (kuş gövdesi, takılı kanatlar) anlık bembeyaz yanar.
    /// Şiddete göre bir ya da iki kısa yanıp sönme. Malzemeler geçici değiştirilir, sonra aynen geri konur.
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        public Transform root;
        [Tooltip("Tek yanma süresi (sn)")]
        public float flashTime = 0.07f;
        [Tooltip("İki yanma arası (sn)")]
        public float gapTime = 0.05f;

        static Material white;
        readonly List<(Renderer r, Material[] mats)> saved = new List<(Renderer, Material[])>();
        Coroutine running;

        public static Material White
        {
            get
            {
                if (white == null)
                    white = new Material(Shader.Find("Sprites/Default")) { name = "HitFlashWhite", color = Color.white, hideFlags = HideFlags.DontSave };
                return white;
            }
        }

        /// <summary>severity 0..1: güçlü darbede iki kez yanar.</summary>
        public void Flash(float severity)
        {
            if (!isActiveAndEnabled) return;
            if (running != null) { StopCoroutine(running); Restore(); }
            running = StartCoroutine(FlashRoutine(severity >= 0.6f ? 2 : 1));
        }

        IEnumerator FlashRoutine(int blinks)
        {
            for (int b = 0; b < blinks; b++)
            {
                Apply();
                yield return new WaitForSeconds(flashTime);
                Restore();
                if (b < blinks - 1) yield return new WaitForSeconds(gapTime);
            }
            running = null;
        }

        void Apply()
        {
            saved.Clear();
            var t = root != null ? root : transform;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is TrailRenderer || r is LineRenderer || r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                saved.Add((r, mats));
                var w = new Material[mats.Length];
                for (int i = 0; i < w.Length; i++) w[i] = White;
                r.sharedMaterials = w;
            }
        }

        void Restore()
        {
            foreach (var (r, mats) in saved)
                if (r != null) r.sharedMaterials = mats;
            saved.Clear();
        }

        void OnDisable()
        {
            if (running != null) { StopCoroutine(running); running = null; }
            Restore();
        }
    }
}
