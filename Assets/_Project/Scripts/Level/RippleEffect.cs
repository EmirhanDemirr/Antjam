using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Kiwi inişi efekti: iniş noktasından tüm çukura yayılan halka dalgaları + su damlası / toz sıçraması.
    /// Tabanda halkalar göl yüzeyini ve zemini takip eder; yüksekte (çıkıntı) havada şok dalgası olarak yayılır.
    /// </summary>
    public class RippleEffect : MonoBehaviour
    {
        public const float WaveSpeed = 26f;
        const int Segments = 128;
        const int Rings = 3;
        const float RingDelay = 0.28f;
        const float MaxRadius = 95f;

        PitGenerator pit;
        Vector3 origin;
        bool conform;
        float age;
        Mesh mesh;
        Vector3[] verts;
        Color[] colors;
        Transform[] drops;
        Vector3[] dropVel;

        public static void Spawn(Vector3 at, bool water, PitGenerator pit, Material ringMat, Material dropMat)
        {
            var go = new GameObject(water ? "Ripple_Water" : "Ripple_Ground");
            var fx = go.AddComponent<RippleEffect>();
            fx.Init(at, water, pit, ringMat, dropMat);
        }

        void Init(Vector3 at, bool water, PitGenerator p, Material ringMat, Material dropMat)
        {
            pit = p;
            origin = at;
            conform = at.y < 4f; // tabanda/gölde: yüzeyi takip et

            int vpr = (Segments + 1) * 2;
            verts = new Vector3[vpr * Rings];
            colors = new Color[verts.Length];
            var tris = new int[Segments * 12 * Rings];
            int t = 0;
            for (int r = 0; r < Rings; r++)
            {
                int b = r * vpr;
                for (int i = 0; i < Segments; i++)
                {
                    int a0 = b + i * 2, a1 = a0 + 1, c0 = a0 + 2, c1 = a0 + 3;
                    // iki yüzlü: üstten ve alttan görünsün
                    tris[t++] = a0; tris[t++] = c0; tris[t++] = a1;
                    tris[t++] = a1; tris[t++] = c0; tris[t++] = c1;
                    tris[t++] = a0; tris[t++] = a1; tris[t++] = c0;
                    tris[t++] = a1; tris[t++] = c1; tris[t++] = c0;
                }
            }
            mesh = new Mesh { name = "Ripple" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(origin, Vector3.one * MaxRadius * 2.5f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ringMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Damla / toz sıçraması
            int n = water ? 16 : 10;
            drops = new Transform[n];
            dropVel = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(d.GetComponent<Collider>());
                d.GetComponent<Renderer>().sharedMaterial = dropMat;
                d.transform.position = at + Vector3.up * 0.2f;
                d.transform.localScale = Vector3.one * (water ? Random.Range(0.08f, 0.18f) : Random.Range(0.15f, 0.35f));
                d.transform.SetParent(transform, true);
                Vector2 c = Random.insideUnitCircle.normalized * Random.Range(1f, 3.5f);
                dropVel[i] = new Vector3(c.x, water ? Random.Range(4f, 8f) : Random.Range(1.5f, 3.5f), c.y);
                drops[i] = d.transform;
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            bool alive = false;

            for (int r = 0; r < Rings; r++)
            {
                float a = age - r * RingDelay;
                float radius = Mathf.Max(0f, a) * WaveSpeed;
                float k = Mathf.Clamp01(radius / MaxRadius);
                float alpha = a > 0f ? (1f - k) * (1f - k) * (r == 0 ? 0.85f : 0.55f) : 0f;
                if (alpha > 0.01f) alive = true;
                float width = Mathf.Lerp(0.35f, 2.6f, k);
                int b = r * (Segments + 1) * 2;
                for (int i = 0; i <= Segments; i++)
                {
                    float ang = i * Mathf.PI * 2f / Segments;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts[b + i * 2] = Point(dir, Mathf.Max(0f, radius - width * 0.5f));
                    verts[b + i * 2 + 1] = Point(dir, radius + width * 0.5f);
                    Color c = new Color(1f, 1f, 1f, alpha);
                    colors[b + i * 2] = c;
                    colors[b + i * 2 + 1] = new Color(1f, 1f, 1f, alpha * 0.25f); // dış kenar yumuşak
                }
            }
            mesh.vertices = verts;
            mesh.colors = colors;

            for (int i = 0; i < drops.Length; i++)
            {
                if (drops[i] == null) continue;
                dropVel[i] += Physics.gravity * Time.deltaTime;
                drops[i].position += dropVel[i] * Time.deltaTime;
                drops[i].localScale *= 1f - Time.deltaTime * 0.9f;
                if (age > 1.3f) { Destroy(drops[i].gameObject); drops[i] = null; }
                else alive = true;
            }

            if (!alive && age > 1f) Destroy(gameObject);
        }

        Vector3 Point(Vector3 dir, float radius)
        {
            Vector3 p = origin + dir * radius;
            if (conform && pit != null)
            {
                Vector3 c = pit.transform.position;
                float rp = new Vector2(p.x - c.x, p.z - c.z).magnitude;
                float floor = c.y + pit.FloorHeight(rp);
                p.y = Mathf.Max(floor, Lake.SurfaceY) + 0.12f;
            }
            return p;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
