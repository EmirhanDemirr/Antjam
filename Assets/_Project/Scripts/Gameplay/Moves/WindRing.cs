using Antjam.Wind;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// A ring of fast air hanging in the updraft: fly through it and be thrown along the way it points
    /// (around the vortex and upward). The rings are placed at runtime in a spiral up the updraft ring of the
    /// WindField, so the level file is not touched; KiwiMovesSettings says how many and where.
    /// </summary>
    public sealed class WindRing : MonoBehaviour
    {
        /// <summary>The way the ring throws.</summary>
        public Vector3 Axis => transform.forward;
        public static int Count { get; private set; }

        KiwiMovesSettings _settings;
        LineRenderer _outer, _inner;
        float _readyAt, _pulse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Count = 0; }

        public static void SpawnAll(KiwiMovesSettings settings)
        {
            var field = WindField.Instance;
            if (field == null || GameObject.Find("[Moves] WindRings") != null) return;
            var root = new GameObject("[Moves] WindRings");
            Count = 0;
            // the heights and the number are given for a pit 220 m deep and follow the pit if it is made deeper
            float tall = Mathf.Max(0.25f, field.pitHeight / 220f);
            int n = Mathf.Max(1, Mathf.RoundToInt(settings.ringCount * tall));
            float radius = field.coreRadius * field.updraftRingFactor;
            for (int i = 0; i < n; i++)
            {
                float k = n == 1 ? 0.5f : i / (float)(n - 1);
                float height = Mathf.Lerp(settings.ringFirstHeight, settings.ringLastHeight, k) * tall;
                float angle = i * 2.2f;   // a little over a third of a turn each: no two rings stacked
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 tangent = Vector3.Cross(Vector3.up, radial) * field.spinDirection;
                Vector3 axis = (tangent + Vector3.up * 0.45f).normalized;
                var go = new GameObject("WindRing_" + i);
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(field.Center + radial * radius + Vector3.up * height, Quaternion.LookRotation(axis));
                go.AddComponent<WindRing>().Init(settings);
                Count++;
            }
        }

        void Init(KiwiMovesSettings settings)
        {
            _settings = settings;
            var trigger = gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(settings.ringRadius * 2f, settings.ringRadius * 2f, 1.6f);
            _outer = Circle("Outer", settings.ringRadius, 0f, 0.28f);
            _inner = Circle("Inner", settings.ringRadius * 0.72f, 1.3f, 0.14f);   // ahead of the outer one: shows the way
        }

        LineRenderer Circle(string name, float radius, float forward, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, forward);
            var line = go.AddComponent<LineRenderer>();
            const int points = 48;
            line.useWorldSpace = false; line.loop = true; line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            line.sharedMaterial = MovesFx.Material;
            line.widthMultiplier = width;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            return line;
        }

        void Update()
        {
            bool ready = Time.time >= _readyAt;
            _pulse = Mathf.MoveTowards(_pulse, 0f, Time.deltaTime * 2.5f);
            float breathe = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f + transform.position.y);
            float alpha = ready ? breathe : 0.18f;
            var color = Color.Lerp(new Color(0.55f, 1f, 0.9f, alpha), new Color(1f, 1f, 1f, 1f), _pulse);
            _outer.startColor = _outer.endColor = color;
            _inner.startColor = _inner.endColor = new Color(color.r, color.g, color.b, color.a * 0.7f);
            _outer.widthMultiplier = 0.28f + 0.5f * _pulse;
            _inner.transform.localPosition = new Vector3(0f, 0f, 1.3f + 0.4f * Mathf.Sin(Time.time * 4f));
        }

        void OnTriggerEnter(Collider other)
        {
            if (Time.time < _readyAt) return;
            var moves = other.GetComponentInParent<KiwiMoves>();
            if (moves == null) return;
            _readyAt = Time.time + _settings.ringCooldown;
            _pulse = 1f;
            moves.RingPassed(this);
        }
    }
}
