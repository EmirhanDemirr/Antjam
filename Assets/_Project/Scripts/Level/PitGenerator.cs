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
        [Tooltip("Duvar kat kat geri çekilen kaya katmanlarından oluşur (raf gibi çıkıntılar)")]
        public float strataHeight = 7f;
        [Tooltip("Katman çıkıntısının derinliği (m)")]
        public float strataDepth = 1.5f;
        [Tooltip("Dikey yarıkların derinliği (m)")]
        public float crevices = 1.2f;
        [Tooltip("Duvarda katmanlı kaya shader'ı (Resources/Antjam/M_PitWall) kullan")]
        public bool cliffMaterial = true;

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
            var cliff = cliffMaterial ? Resources.Load<Material>("Antjam/M_PitWall") : null;
            var wall = CreatePart("Wall", BuildWall(), cliff != null ? cliff : wallMaterial);
            if (cliff != null)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_PitBaseY", transform.position.y);
                mpb.SetFloat("_PitHeight", height);
                mpb.SetFloat("_LayerHeight", strataHeight);
                wall.GetComponent<MeshRenderer>().SetPropertyBlock(mpb);
            }
            var floor = BuildFloor();
            CreatePart("Floor", floor, floorMaterial);
            if (decorate && floorMaterial != null) BuildGrass(floor);
            CreatePart("Rim", BuildRim(), floorMaterial);

            if (decorate)
            {
                var mats = new PitDecorator.Materials
                {
                    rock = decorRock != null ? decorRock : (wallMaterial != null ? wallMaterial : RuntimeMat("Rock", new Color(0.70f, 0.61f, 0.47f), 0.05f)),
                    wood = decorWood != null ? decorWood : RuntimeMat("DeadWood", new Color(0.52f, 0.34f, 0.20f), 0.1f),
                    foliage = decorFoliage != null ? decorFoliage : RuntimeMat("Foliage", new Color(0.32f, 0.61f, 0.34f), 0.02f),
                    metal = decorMetal != null ? decorMetal : RuntimeMat("Scrap", Color.gray, 0.45f, 0.7f),
                    reed = decorReed != null ? decorReed : RuntimeMat("Reed", new Color(0.88f, 0.72f, 0.34f), 0.05f),
                };
                PitDecorator.Build(this, generated.transform, mats, decorDensity);
            }
        }

        static Material RuntimeMat(string name, Color tint, float gloss, float metallic = 0f)
        {
            var m = new Material(Shader.Find("Standard")) { name = name, hideFlags = HideFlags.DontSave, enableInstancing = true };
            m.color = tint;
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        readonly System.Collections.Generic.List<Mesh> grassMeshes = new System.Collections.Generic.List<Mesh>();

        void BuildGrass(Mesh floor)
        {
            var random = new System.Random(seed ^ 1951);
            float Sample() => (float)random.NextDouble();
            // Optimizasyon: çimen 16 yön × 3 halka parçaya bölünür; ekran dışındaki parçalar hiç çizilmez (frustum culling)
            const int Sectors = 16, Rings = 3;
            var chunks = new GrassChunk[Sectors * Rings];
            for (int q = 0; q < chunks.Length; q++) chunks[q] = new GrassChunk();
            float maxR = bottomRadius + noiseAmplitude * 2f + 4f;
            var points = floor.vertices;
            var triangles = floor.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                int clusters = Mathf.FloorToInt(area * 7f * decorDensity + Sample());
                for (int j = 0; j < clusters; j++)
                {
                    float u = Sample(), v = Sample();
                    if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                    Vector3 root = a + u * (b - a) + v * (c - a);
                    float radius = new Vector2(root.x, root.z).magnitude;
                    if (radius < lakeRadius + 4.5f || radius > WallRadius(Mathf.Atan2(root.z, root.x), 0f) + 0.3f) continue;
                    float ang01 = (Mathf.Atan2(root.z, root.x) / (Mathf.PI * 2f) + 1f) % 1f;
                    int ring = Mathf.Clamp(Mathf.FloorToInt((radius - lakeRadius) / Mathf.Max(1f, maxR - lakeRadius) * Rings), 0, Rings - 1);
                    var ch = chunks[ring * Sectors + Mathf.Clamp(Mathf.FloorToInt(ang01 * Sectors), 0, Sectors - 1)];
                    var vertices = ch.v; var windWeights = ch.w; var indices = ch.i;
                    for (int k = 0; k < 6; k++)
                    {
                        float angle = Sample() * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        Vector3 side = Vector3.Cross(Vector3.up, dir) * (0.026f + Sample() * 0.032f);
                        Vector3 basePos = root + dir * Sample() * 0.23f - Vector3.up * 0.035f;
                        float h = 0.14f + Sample() * 0.22f;
                        int n = vertices.Count;
                        vertices.Add(basePos - side);
                        vertices.Add(basePos + side);
                        vertices.Add(basePos + (Vector3.up + dir * 0.48f) * h);
                        // UV0.z carries bend weight. The ground uses ordinary two-component UVs.
                        windWeights.Add(Vector3.zero);
                        windWeights.Add(Vector3.zero);
                        windWeights.Add(new Vector3(0f, 0f, h));
                        indices.Add(n);
                        indices.Add(n + 2);
                        indices.Add(n + 1);
                    }
                }
            }
            var root0 = new GameObject("Meadow grass") { hideFlags = HideFlags.DontSave };
            root0.transform.SetParent(generated.transform, false);
            for (int q = 0; q < chunks.Length; q++)
            {
                var ch = chunks[q];
                if (ch.i.Count == 0) continue;
                var mesh = new Mesh { name = "Meadow tufts " + q, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(ch.v);
                mesh.SetUVs(0, ch.w);
                mesh.SetTriangles(ch.i, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                grassMeshes.Add(mesh);
                var grass = new GameObject("Grass_" + q) { hideFlags = HideFlags.DontSave };
                grass.transform.SetParent(root0.transform, false);
                grass.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = grass.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = floorMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        class GrassChunk
        {
            public readonly System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>();
            public readonly System.Collections.Generic.List<Vector3> w = new System.Collections.Generic.List<Vector3>();
            public readonly System.Collections.Generic.List<int> i = new System.Collections.Generic.List<int>();
        }
        void Clear()
        {
            foreach (var gm in grassMeshes) if (gm != null) { if (Application.isPlaying) Destroy(gm); else DestroyImmediate(gm); }
            grassMeshes.Clear();
            if (generated == null) return;
            if (Application.isPlaying) Destroy(generated); else DestroyImmediate(generated);
            generated = null;
        }

        GameObject CreatePart(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            go.transform.SetParent(generated.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>Verilen açı (radyan) ve yükseklikte duvarın merkeze uzaklığı.</summary>
        public float WallRadius(float angle, float h)
        {
            float t = Mathf.Clamp01(h / height);
            float r = Mathf.Lerp(bottomRadius, topRadius, Mathf.Pow(t, flare));
            float nx = Mathf.Cos(angle) * 3f + seed * 13.1f, nz = Mathf.Sin(angle) * 3f + seed * 7.3f;
            float n = Mathf.PerlinNoise(nx + h * noiseScale, nz) - 0.5f;
            float n2 = Mathf.PerlinNoise(nx * 3f, h * noiseScale * 4f + nz) - 0.5f;
            r += (n * 2f + n2 * 0.6f) * noiseAmplitude;

            // Tortul katmanlar: her katmanın altı dışarıda, üstü içeride → üstten bakınca raf gibi basamaklar
            if (strataHeight > 0.5f && strataDepth > 0f && h > 1f)
            {
                float wav = (Mathf.PerlinNoise(Mathf.Cos(angle) * 2f + seed * 3.7f, Mathf.Sin(angle) * 2f + h * 0.01f) - 0.5f) * 0.8f;
                float lw = h / strataHeight + wav;
                float f = lw - Mathf.Floor(lw);
                r += (0.5f - Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, f * 1.15f))) * strataDepth;
            }
            // Dikey yarıklar
            if (crevices > 0f)
            {
                float cv = Mathf.PerlinNoise(angle * 18f + seed * 5.1f, h * 0.02f);
                r += (1f - Mathf.Abs(cv * 2f - 1f)) * crevices - crevices * 0.5f;
            }
            return r;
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
            // Duvar daha sık örülür: katmanlar ve yarıklar görünsün
            int segments = Mathf.Max(this.segments, 160), rings = Mathf.Max(this.rings, 170);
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
