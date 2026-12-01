using UnityEngine;

namespace Antjam.Flight
{
    /// <summary>BoostFx'in şok halkası: hızla genişler, itkinin karşı yönüne biraz kayar ve söner.</summary>
    public class BoostRing : MonoBehaviour
    {
        Material mat;
        Color color;
        float size, duration, t;
        Vector3 drift;

        public void Init(Material m, Color c, float maxSize, float dur, Vector3 driftVelocity)
        {
            mat = m; color = c; size = maxSize; duration = Mathf.Max(0.05f, dur); drift = driftVelocity;
            Apply();
        }

        void Update()
        {
            t += Time.deltaTime;
            transform.position += drift * Time.deltaTime;
            Apply();
            if (t >= duration) Destroy(gameObject);
        }

        void Apply()
        {
            float k = Mathf.Clamp01(t / duration);
            float e = 1f - (1f - k) * (1f - k) * (1f - k); // hızlı başla, yavaşla
            transform.localScale = Vector3.one * Mathf.Lerp(0.25f, size, e);
            var c = color;
            c.a = 0.85f * (1f - k);
            if (mat != null) mat.color = c;
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }
}
