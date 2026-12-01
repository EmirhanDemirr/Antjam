using UnityEngine;

namespace Antjam.Wind
{
    /// <summary>
    /// Rüzgârı görünür yapar: hedefin çevresinde partiküller doğurur ve her kare
    /// hızlarını rüzgâr alanından alır. Oyuncu rüzgârın yönünü buradan okur.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class WindParticles : MonoBehaviour
    {
        public Transform follow;
        public float radius = 28f;
        public int maxParticles = 450;
        public float lifetime = 2.2f;
        // Kırmızı sadece kiwiye ait (sanat yönü): akımlar tonla ayrılır
        public Color upColor = new Color(1f, 1f, 1f, 0.7f);
        public Color downColor = new Color(0.08f, 0.08f, 0.08f, 0.6f);
        public Color calmColor = new Color(0.7f, 0.7f, 0.7f, 0.25f);

        ParticleSystem ps;
        ParticleSystem.Particle[] buffer;

        void Awake()
        {
            ps = GetComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = maxParticles;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = 0.12f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.rateOverTime = maxParticles / lifetime;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.12f;
            r.lengthScale = 2f;

            buffer = new ParticleSystem.Particle[maxParticles];
        }

        void LateUpdate()
        {
            if (follow != null) transform.position = follow.position;
            var field = WindField.Instance;
            if (field == null) return;
            if (ps == null) ps = GetComponent<ParticleSystem>();
            if (buffer == null || buffer.Length < ps.main.maxParticles) buffer = new ParticleSystem.Particle[ps.main.maxParticles];

            int n = ps.GetParticles(buffer);
            for (int i = 0; i < n; i++)
            {
                Vector3 w = field.Sample(buffer[i].position);
                buffer[i].velocity = w;
                float up = Mathf.Clamp(w.y / 5f, -1f, 1f);
                Color c = up >= 0 ? Color.Lerp(calmColor, upColor, up) : Color.Lerp(calmColor, downColor, -up);
                buffer[i].startColor = c;
            }
            ps.SetParticles(buffer, n);
        }
    }
}
