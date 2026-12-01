using UnityEngine;

namespace Antjam.Wind
{
    /// <summary>
    /// Level tasarımcıları için yerel rüzgâr bölgesi (ör. delikli kayadan çıkan akım, dar geçitte itme).
    /// Girdaba eklenir. Bir objeye ekleyip ölçeklendirin; yön objenin "forward" ekseni.
    /// </summary>
    public class WindVolume : MonoBehaviour
    {
        public enum Shape { Sphere, Box }

        public Shape shape = Shape.Sphere;
        [Tooltip("Objenin forward yönündeki rüzgâr hızı (m/s).")]
        public float strength = 8f;
        [Tooltip("Kenarlara doğru yumuşak geçiş oranı (0 = sert kenar).")]
        [Range(0f, 1f)] public float falloff = 0.5f;

        void OnEnable() { WindField.Register(this); }
        void OnDisable() { WindField.Unregister(this); }

        public Vector3 Evaluate(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            float d; // 0 merkez, 1 kenar
            if (shape == Shape.Sphere)
                d = local.magnitude / 0.5f;
            else
                d = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) / 0.5f;

            if (d >= 1f) return Vector3.zero;
            float w = falloff <= 0f ? 1f : Mathf.Clamp01((1f - d) / falloff);
            return transform.forward * (strength * w);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            if (shape == Shape.Sphere) Gizmos.DrawWireSphere(Vector3.zero, 0.5f);
            else Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * 0.8f);
        }
    }
}
