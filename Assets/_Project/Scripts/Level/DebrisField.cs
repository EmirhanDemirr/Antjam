using Antjam.Wind;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>Girdapta sürüklenen enkaz parçaları. Rüzgârın teğetsel hızıyla döner; çarpınca kanada hasar verir.</summary>
    public class DebrisField : MonoBehaviour
    {
        public int count = 36;
        public float minHeight = 30f, maxHeight = 210f;
        public float minRadius = 22f, maxRadius = 60f;
        public Vector2 sizeRange = new Vector2(0.6f, 2.8f);
        public float speedMultiplier = 0.8f;
        public Material material;
        public int seed = 3;

        struct Piece { public Rigidbody rb; public float angle, radius, height, bobPhase, spin; public Vector3 spinAxis; }
        Piece[] pieces;

        void Start()
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            pieces = new Piece[count];
            for (int i = 0; i < count; i++)
            {
                var go = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                go.name = "Debris_" + i;
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(R(sizeRange.x, sizeRange.y), R(sizeRange.x, sizeRange.y) * 0.4f, R(sizeRange.x, sizeRange.y));
                if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
                var rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                pieces[i] = new Piece
                {
                    rb = rb,
                    angle = R(0, Mathf.PI * 2),
                    radius = R(minRadius, maxRadius),
                    height = R(minHeight, maxHeight),
                    bobPhase = R(0, 10),
                    spin = R(20, 90),
                    spinAxis = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized,
                };
                go.transform.position = PositionOf(pieces[i]);
            }
        }

        Vector3 PositionOf(in Piece p)
        {
            return transform.position + new Vector3(Mathf.Cos(p.angle) * p.radius, p.height + Mathf.Sin(Time.time * 0.6f + p.bobPhase) * 1.5f, Mathf.Sin(p.angle) * p.radius);
        }

        void FixedUpdate()
        {
            if (pieces == null) return;
            var field = WindField.Instance;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < pieces.Length; i++)
            {
                ref Piece p = ref pieces[i];
                Vector3 pos = PositionOf(p);
                // Açının artış yönü = (-sin a, 0, cos a). Rüzgârın bu yöndeki bileşeni açısal hızı verir.
                float along = 8f;
                if (field != null)
                {
                    Vector3 w = field.Sample(pos);
                    along = Vector3.Dot(w, new Vector3(-Mathf.Sin(p.angle), 0f, Mathf.Cos(p.angle)));
                }
                p.angle += along * speedMultiplier / Mathf.Max(1f, p.radius) * dt;
                p.rb.MovePosition(PositionOf(p));
                p.rb.MoveRotation(p.rb.rotation * Quaternion.AngleAxis(p.spin * dt, p.spinAxis));
            }
        }
    }
}
