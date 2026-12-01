using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Girdabın oyduğu dev çukuru prosedürel üretir: huni şeklinde duvar, göllü taban, üst kenar.
    /// Editörde de görünür (sahneye kaydedilmez, her açılışta yeniden üretilir).
    /// Parametreyi değiştirip bileşene sağ tık → Regenerate.
    /// </summary>
    [ExecuteAlways]
    public class PitGenerator : MonoBehaviour
    {
        [Header("Boyutlar (m)")]
        public float height = 220f;
        public float bottomRadius = 48f;
        public float topRadius = 95f;
        [Tooltip("Yarıçapın yüksekliğe göre büyüme eğrisi üssü")]
        public float flare = 1.6f;

        [Header("Taban ve göl")]
        public float lakeRadius = 22f;
        public float lakeDepth = 4f;
        public float shoreHeight = 0.6f;

        [Header("Duvar dokusu")]
        public float noiseAmplitude = 5f;
        public float noiseScale = 0.04f;
        public int seed = 7;
        public int segments = 72;
        public int rings = 48;

        [Header("Materyaller")]
        public Material wallMaterial;
        public Material floorMaterial;

        [Header("Detaylar (kaya, saz, ağaç, hurda)")]
        public bool decorate = true;
        [Range(0f, 2f)] public float decorDensity = 1f;
        [Tooltip("Boş bırakılırsa çalışma anında basit materyaller üretilir")]
        public Material decorRock, decorWood, decorFoliage, decorMetal, decorReed;

        GameObject generated;

        void OnEnable() { Generate(); }

        void OnDisable() { Clear(); }

        [ContextMenu("Regenerate")]
        public void Generate()
        {
            Clear();
            generated = new GameObject("_Generated") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            generated.transform.SetParent(transform, false);
            CreatePart("Wall", BuildWall(), wallMaterial);
            CreatePart("Floor", BuildFloor(), floorMaterial);
            CreatePart("Rim", BuildRim(), floorMaterial);

            if (decorate)
            {
                var mats = new PitDecorator.Materials
                {
                    rock = decorRock != null ? decorRock : (wallMaterial != null ? wallMaterial : RuntimeMat("Rock", 0.38f, 0.05f)),
                    wood = decorWood != null ? decorWood : RuntimeMat("DeadWood", 0.22f, 0.1f),
                    foliage = decorFoliage != null ? decorFoliage : RuntimeMat("Foliage", 0.3f, 0.02f),
                    metal = decorMetal != null ? decorMetal : RuntimeMat("Scrap", 0.5f, 0.45f, 0.7f),
                    reed = decorReed != null ? decorReed : RuntimeMat("Reed", 0.55f, 0.05f),
                };
                PitDecorator.Build(this, generated.transform, mats, decorDensity);
            }
        }

        static Material RuntimeMat(string name, float gray, float gloss, float metallic = 0f)
        {
            var m = new Material(Shader.Find("Standard")) { name = name, hideFlags = HideFlags.DontSave, enableInstancing = true };
            m.color = new Color(gray, gray, gray);
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        void Clear()
        {
            if (generated == null) return;
            if (Application.isPlaying) Destroy(generated); else DestroyImmediate(generated);
            generated = null;
        }

        void CreatePart(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            go.transform.SetParent(generated.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>Verilen açı (radyan) ve yükseklikte duvarın merkeze uzaklığı.</summary>
        public float WallRadius(float angle, float h)
        {
            float t = Mathf.Clamp01(h / height);
            float r = Mathf.Lerp(bottomRadius, topRadius, Mathf.Pow(t, flare));
            float nx = Mathf.Cos(angle) * 3f + seed * 13.1f, nz = Mathf.Sin(angle) * 3f + seed * 7.3f;
            float n = Mathf.PerlinNoise(nx + h * noiseScale, nz) - 0.5f;
            float n2 = Mathf.PerlinNoise(nx * 3f, h * noiseScale * 4f + nz) - 0.5f;
            return r + (n * 2f + n2 * 0.6f) * noiseAmplitude;
        }

        /// <summary>Merkezden r uzaklıkta taban yüksekliği (yerel).</summary>
        public float FloorHeight(float r)
        {
            if (r < lakeRadius)
            {
                float t = r / lakeRadius;
                return Mathf.Lerp(-lakeDepth, -0.4f, t * t);
            }
            float s = Mathf.Clamp01((r - lakeRadius) / 7f);
            return Mathf.Lerp(-0.4f, shoreHeight, Mathf.SmoothStep(0, 1, s)) + Mathf.Max(0, r - bottomRadius + 6f) * 0.25f;
        }

        Mesh BuildWall()
        {
            int cols = segments + 1, rows = rings + 1;
            var v = new Vector3[cols * rows];
            var uv = new Vector2[v.Length];
            for (int y = 0; y < rows; y++)
            {
                float h = -2f + (height + 2f) * y / rings;
                for (int x = 0; x < cols; x++)
                {
                    float a = (x % segments) * Mathf.PI * 2f / segments;
                    float r = WallRadius(a, h);
                    v[y * cols + x] = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                    uv[y * cols + x] = new Vector2(x / (float)segments * 8f, h / 20f);
                }
            }
            var t = new int[segments * rings * 6];
            int i = 0;
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < segments; x++)
                {
                    int a = y * cols + x, b = a + 1, c = a + cols, d = c + 1;
                    // içe bakan yüzler
                    t[i++] = a; t[i++] = b; t[i++] = c;
                    t[i++] = b; t[i++] = d; t[i++] = c;
                }
            return MakeMesh("PitWall", v, uv, t);
        }

        Mesh BuildFloor()
        {
            const int radial = 40;
            int cols = segments + 1;
            float maxR = bottomRadius + noiseAmplitude * 2f + 4f;
            var v = new Vector3[1 + radial * cols];
            var uv = new Vector2[v.Length];
            v[0] = new Vector3(0, FloorHeight(0), 0);
            for (int ri = 0; ri < radial; ri++)
            {
                float r = maxR * Mathf.Pow((ri + 1f) / radial, 0.8f);
                for (int x = 0; x < cols; x++)
                {
                    float a = (x % segments) * Mathf.PI * 2f / segments;
                    float bump = r > lakeRadius + 6f ? (Mathf.PerlinNoise(Mathf.Cos(a) * r * 0.1f + 3, Mathf.Sin(a) * r * 0.1f + 9) - 0.5f) * 0.8f : 0f;
                    int idx = 1 + ri * cols + x;
                    v[idx] = new Vector3(Mathf.Cos(a) * r, FloorHeight(r) + bump, Mathf.Sin(a) * r);
                    uv[idx] = new Vector2(v[idx].x / 6f, v[idx].z / 6f);
                }
            }
            var t = new System.Collections.Generic.List<int>();
            for (int x = 0; x < segments; x++) { t.Add(0); t.Add(1 + x + 1); t.Add(1 + x); }
            for (int ri = 0; ri < radial - 1; ri++)
                for (int x = 0; x < segments; x++)
                {
                    int a = 1 + ri * cols + x, b = a + 1, c = a + cols, d = c + 1;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(b); t.Add(d); t.Add(c);
                }
            return MakeMesh("PitFloor", v, uv, t.ToArray());
        }

        Mesh BuildRim()
        {
            int cols = segments + 1;
            var v = new Vector3[cols * 2];
            var uv = new Vector2[v.Length];
            for (int x = 0; x < cols; x++)
            {
                float a = (x % segments) * Mathf.PI * 2f / segments;
                float r = WallRadius(a, height);
                v[x] = new Vector3(Mathf.Cos(a) * r, height, Mathf.Sin(a) * r);
                v[x + cols] = new Vector3(Mathf.Cos(a) * (r + 120f), height + 2f, Mathf.Sin(a) * (r + 120f));
                uv[x] = new Vector2(x, 0); uv[x + cols] = new Vector2(x, 10);
            }
            var t = new int[segments * 6];
            int i = 0;
            for (int x = 0; x < segments; x++)
            {
                int a = x, b = x + 1, c = x + cols, d = c + 1;
                t[i++] = a; t[i++] = b; t[i++] = c;
                t[i++] = b; t[i++] = d; t[i++] = c;
            }
            return MakeMesh("PitRim", v, uv, t);
        }

        static Mesh MakeMesh(string name, Vector3[] v, Vector2[] uv, int[] t)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = v;
            m.uv = uv;
            m.triangles = t;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
