using System.Collections.Generic;
using UnityEngine;

namespace Antjam.UI
{
    /// <summary>
    /// Ana menü arka planı: kiwi ağaçlı bir yamaç boyunca aşağı süzülür.
    /// Yamaç parçaları (tile) sürekli yamaç yukarı akar ve sarılır → sonsuz düşüş.
    /// Yükseklik gürültüsü periyodik olduğu için parçalar dikişsiz birleşir.
    /// </summary>
    public class MenuSlopeBackground : MonoBehaviour
    {
        [Tooltip("Yamacın eğimi (derece). Kiwi bu açıyla sol-aşağı süzülür.")]
        public float slopeAngle = 24f;
        public float speed = 14f;
        [Tooltip("Yamaç yüzeyinin kiwinin ne kadar altından geçtiği (m)")]
        public float clearance = 2.2f;
        public int tileCount = 5;
        public float tileLength = 40f;
        [Tooltip("Kameranın arkasına da uzanır: sinematikte kamera dönünce zemin görünsün")]
        public float depthNear = -70f, depthFar = 70f;
        public int treesPerTile = 26;
        public Vector2 treeHeight = new Vector2(3.5f, 8f);
        public Material groundMaterial, trunkMaterial, leafMaterial;
        public GameObject[] treePrefabs;
        public int speedLines = 14;

        [Tooltip("Akış çarpanı: sinematikte 0'a çekilir, kiwi gerçekten hareket eder")]
        public float flow = 1f;

        readonly List<Transform> tiles = new List<Transform>();
        Vector3 d, n;                 // yamaç yukarı yönü, yüzey normali

        /// <summary>Yamaç yukarı yönü (dünya).</summary>
        public Vector3 Uphill => d;
        /// <summary>Yamaç yüzeyinin normali (dünya).</summary>
        public Vector3 Normal => n;
        /// <summary>Yamacın ortalama düzleminden bir nokta (dünya).</summary>
        public Vector3 PlanePoint => transform.position - n * clearance;
        float period;
        Transform[] lines;
        float[] lineSpeed;

        void Start()
        {
            float s = slopeAngle * Mathf.Deg2Rad;
            d = new Vector3(Mathf.Cos(s), Mathf.Sin(s), 0f);
            n = new Vector3(-Mathf.Sin(s), Mathf.Cos(s), 0f);
            period = tileCount * tileLength;

            groundMaterial = groundMaterial != null ? groundMaterial : Mat(0.62f, 0.05f);
            trunkMaterial = trunkMaterial != null ? trunkMaterial : Mat(0.25f, 0.1f);
            leafMaterial = leafMaterial != null ? leafMaterial : Mat(0.3f, 0.02f);
            if ((treePrefabs == null || treePrefabs.Length == 0) && Core.ArtLibrary.HasTrees(out var lib)) treePrefabs = lib;

            var rnd = new System.Random(11);
            for (int k = 0; k < tileCount; k++)
            {
                var tile = new GameObject("SlopeTile_" + k).transform;
                tile.SetParent(transform, false);
                float u0 = (k - tileCount * 0.5f) * tileLength;
                tile.localPosition = Vector3.zero;
                BuildTile(tile, u0, rnd);
                tiles.Add(tile);
            }
            BuildSpeedLines();
        }

        float Height(float u, float w)
        {
            float f = 2f * Mathf.PI / period;
            return 1.4f * Mathf.Sin(u * f * 3f + w * 0.12f)
                 + 0.7f * Mathf.Sin(u * f * 7f + w * 0.27f + 1.3f)
                 + 0.35f * Mathf.Sin(u * f * 13f - w * 0.4f)
                 + Mathf.Max(0f, w - 8f) * 0.06f; // arkaya doğru tepeler yükselir
        }

        /// <summary>(Emir) Dünya noktasının yamaç zemininden yüksekliği (yüzey normali boyunca, m). Negatif = zeminin içinde.</summary>
        public float HeightAboveGround(Vector3 world)
        {
            if (tiles.Count == 0) return 999f;
            // Bütün parçalar aynı kaydırılır ve gürültü periyodik: ilk parçanın konumu yeterli
            Vector3 local = transform.InverseTransformPoint(world) - tiles[0].localPosition;
            float u = Vector3.Dot(local, d), w = local.z;
            return Vector3.Dot(local, n) - (-clearance + Height(u, w));
        }

        /// <summary>(Emir) a→b doğrusuna radius'tan yakın ağaçları gizler (sinematikte kiwi/kamera içlerinden geçmesin).</summary>
        public int HideTreesNear(Vector3 a, Vector3 b, float radius)
        {
            int hidden = 0;
            float len = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len));
            float r2 = radius * radius;
            foreach (var tile in tiles)
                foreach (Transform t in tile)
                {
                    if (t.name != "Tree" || !t.gameObject.activeSelf) continue;
                    bool near = false;
                    foreach (var r in t.GetComponentsInChildren<Renderer>())
                    {
                        var bounds = r.bounds;
                        for (int i = 0; i <= steps && !near; i++)
                            if (bounds.SqrDistance(Vector3.Lerp(a, b, i / (float)steps)) < r2) near = true;
                        if (near) break;
                    }
                    if (near) { t.gameObject.SetActive(false); hidden++; }
                }
            return hidden;
        }

        Vector3 Surface(float u, float w)
        {
            return -n * clearance + d * u + Vector3.forward * w + n * Height(u, w);
        }

        void BuildTile(Transform tile, float u0, System.Random rnd)
        {
            const int su = 40, sw = 44;
            var verts = new Vector3[(su + 1) * (sw + 1)];
            var uv = new Vector2[verts.Length];
            for (int j = 0; j <= sw; j++)
            {
                // Kiwinin çevresinde (w≈0) sık, uzakta seyrek satırlar
                float s = j / (float)sw * 2f - 1f;
                float w = s < 0f ? depthNear * Mathf.Pow(-s, 1.6f) : depthFar * Mathf.Pow(s, 1.6f);
                for (int i = 0; i <= su; i++)
                {
                    float u = u0 + tileLength * i / su;
                    verts[j * (su + 1) + i] = Surface(u, w);
                    uv[j * (su + 1) + i] = new Vector2(u * 0.1f, w * 0.1f);
                }
            }
            var tris = new int[su * sw * 6];
            int t = 0;
            for (int j = 0; j < sw; j++)
                for (int i = 0; i < su; i++)
                {
                    int a = j * (su + 1) + i, b = a + 1, c = a + su + 1, e = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = e;
                }
            var mesh = new Mesh { name = "Slope", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris;
            mesh.RecalculateNormals();
            var ground = new GameObject("Ground");
            ground.transform.SetParent(tile, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            ground.AddComponent<MeshRenderer>().sharedMaterial = groundMaterial;

            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int k = 0; k < treesPerTile; k++)
            {
                // Çoğu kiwinin arkasında; 1-2 tanesi ön planda bulanık; birkaçı kameranın arkasında (sinematikte görünür)
                float w = k < 2 ? R(-1.9f, -1.2f) : k < 8 ? R(depthNear * 0.8f, -6f) : R(2f, depthFar * 0.7f);
                float u = u0 + R(0f, tileLength);
                Vector3 p = Surface(u, w);
                // Ön plandakiler alçak: kadrajın altından bulanık geçip kiwiyi kapatmasın
                float h = R(treeHeight.x, treeHeight.y) * (k < 2 ? 0.45f : 1f);
                Transform tree = treePrefabs != null && treePrefabs.Length > 0 && treePrefabs[0] != null
                    ? Core.ArtLibrary.SpawnTree(treePrefabs[rnd.Next(treePrefabs.Length)], tile, p, Quaternion.Euler(0, R(0, 360), 0), h, false, HideFlags.None).transform
                    : Level.LowPolyPine.Spawn(tile, p + Vector3.down * 0.1f, Quaternion.Euler(0, R(0, 360), 0), h, rnd.Next(Level.LowPolyPine.Variants), trunkMaterial, leafMaterial, false).transform;
                tree.name = "Tree";
            }
        }

        void BuildSpeedLines()
        {
            lines = new Transform[speedLines];
            lineSpeed = new float[speedLines];
            var mat = Mat(1f, 0f);
            for (int i = 0; i < speedLines; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.LookRotation(Vector3.forward, n);
                go.transform.localScale = new Vector3(Random.Range(1.5f, 4f), 0.015f, 0.015f);
                lines[i] = go.transform;
                lineSpeed[i] = speed * Random.Range(1.6f, 2.6f);
                PlaceLine(i, Random.Range(-25f, 25f));
            }
        }

        void PlaceLine(int i, float u)
        {
            lines[i].localPosition = d * u + n * Random.Range(-1.5f, 3.5f) + Vector3.forward * Random.Range(-1.2f, 6f);
        }

        void Update()
        {
            float du = speed * flow * Time.deltaTime;
            for (int k = 0; k < tiles.Count; k++)
            {
                var tile = tiles[k];
                tile.localPosition += d * du;
                // Parçanın başlangıcı sağ sınırı geçince bir periyot geri sar (gürültü periyodik → dikişsiz)
                float u0 = (k - tileCount * 0.5f) * tileLength;
                float start = u0 + Vector3.Dot(tile.localPosition, d);
                if (start > period * 0.5f) tile.localPosition -= d * period;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i].localPosition += d * lineSpeed[i] * flow * Time.deltaTime;
                if (Vector3.Dot(lines[i].localPosition, d) > 25f) PlaceLine(i, -25f);
            }
        }

        static Material Mat(float gray, float gloss)
        {
            var m = new Material(Shader.Find("Standard")) { color = new Color(gray, gray, gray) };
            m.SetFloat("_Glossiness", gloss);
            return m;
        }
    }
}
