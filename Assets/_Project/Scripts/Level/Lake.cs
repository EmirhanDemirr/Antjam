using UnityEngine;

namespace Antjam.Level
{
    /// <summary>Çukurun dibindeki göl. Su yüzeyi görseli + "suyun içinde miyim" sorgusu.</summary>
    [ExecuteAlways]
    public class Lake : MonoBehaviour
    {
        public static Lake Instance { get; private set; }

        public float radius = 22f;
        public Material waterMaterial;
        [Tooltip("Gölün tabanı (derinlik sorgusu için PitGenerator'dan alınır)")]
        public PitGenerator pit;

        public static float SurfaceY => Instance != null ? Instance.transform.position.y : -9999f;

        GameObject surface;

        void OnEnable()
        {
            Instance = this;
            BuildSurface();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (surface != null) { if (Application.isPlaying) Destroy(surface); else DestroyImmediate(surface); }
        }

        public static bool IsInWater(Vector3 p)
        {
            var l = Instance;
            if (l == null) return false;
            Vector3 c = l.transform.position;
            float dx = p.x - c.x, dz = p.z - c.z;
            return p.y < c.y && dx * dx + dz * dz < (l.radius + 4f) * (l.radius + 4f);
        }

        /// <summary>Verilen noktada su derinliği (taban PitGenerator profilinden).</summary>
        public static float DepthAt(Vector3 p)
        {
            var l = Instance;
            if (l == null || l.pit == null) return 0f;
            float r = new Vector2(p.x - l.pit.transform.position.x, p.z - l.pit.transform.position.z).magnitude;
            return SurfaceY - l.pit.FloorHeight(r);
        }

        void BuildSurface()
        {
            if (surface != null) return;
            surface = new GameObject("WaterSurface") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            surface.transform.SetParent(transform, false);
            var mf = surface.AddComponent<MeshFilter>();
            var mr = surface.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            const int seg = 64;
            float R = radius + 6f;
            var verts = new Vector3[seg + 1];
            var tris = new int[seg * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * R, 0, Mathf.Sin(a) * R);
                tris[i * 3] = 0;
                tris[i * 3 + 1] = (i + 1) % seg + 1;
                tris[i * 3 + 2] = i + 1;
            }
            // Antjam/Water shader'ı için teğet uzayı: tangent = dünya X, binormal = dünya Z (w = -1)
            var tangents = new Vector4[verts.Length];
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) { tangents[i] = new Vector4(1, 0, 0, -1); normals[i] = Vector3.up; }
            var m = new Mesh { name = "Water", hideFlags = HideFlags.DontSave };
            m.vertices = verts;
            m.triangles = tris;
            m.normals = normals;
            m.tangents = tangents;
            m.RecalculateBounds();
            mf.sharedMesh = m;

            // Göl merkezi ve yarıçapı shader'a (spiral girdap ve kıyı köpüğü için)
            var mpb = new MaterialPropertyBlock();
            float inner = radius, outer = R;
            if (pit != null)
            {
                float waterY = pit.transform.InverseTransformPoint(transform.position).y;
                for (int i = 0; i < 12; i++)
                {
                    float mid = (inner + outer) * 0.5f;
                    if (pit.FloorHeight(mid) < waterY) inner = mid; else outer = mid;
                }
            }
            mpb.SetFloat("_ShoreRadius", outer);
            mpb.SetFloat("_Radius", radius);
            mpb.SetVector("_Center", new Vector4(transform.position.x, transform.position.y, transform.position.z, 1f));
            mr.SetPropertyBlock(mpb);
        }
    }
}
