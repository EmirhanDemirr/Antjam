using System.Collections;
using System.Collections.Generic;
using Antjam.Level;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// Çukur tabanına toplanabilir kaynaklar yerleştirir: kesilebilir çamlar, hurda parçaları, saz kümeleri.
    /// Hurda yağmuru olayı için gökten hurda düşürebilir.
    /// </summary>
    public class ResourceField : MonoBehaviour
    {
        public PitGenerator pit;
        public int trees = 26, scraps = 22, reeds = 18;

        Material trunkMat, leafMat, metalMat, reedMat;
        readonly List<Vector3> blocked = new List<Vector3>();
        const int Mask = ~(1 << 2);

        public static ResourceField Create(PitGenerator pit)
        {
            var f = new GameObject("ResourceField").AddComponent<ResourceField>();
            f.pit = pit;
            return f;
        }

        void Start()
        {
            if (pit == null) { enabled = false; return; }
            trunkMat = Mat(new Color(0.49f, 0.32f, 0.19f), 0.1f, 0f);
            leafMat = Mat(new Color(0.39f, 0.68f, 0.32f), 0.04f, 0f);
            metalMat = Mat(new Color(0.55f, 0.64f, 0.65f), 0.6f, 0.75f);
            reedMat = Mat(new Color(0.84f, 0.71f, 0.34f), 0.05f, 0f);
            if (pit.floorMaterial != null) leafMat.mainTexture = pit.floorMaterial.mainTexture;
            foreach (var wb in Level.Workbench.All) blocked.Add(wb.transform.position);

            for (int i = 0; i < trees; i++) PlaceTree();
            for (int i = 0; i < scraps; i++) PlaceScrap(RandomFloor(LakeR + 4f, pit.bottomRadius - 4f), false);
            for (int i = 0; i < reeds; i++) PlaceReeds();
        }

        float LakeR => pit.lakeRadius;
        Vector3 C => pit.transform.position;

        Vector3 RandomFloor(float rMin, float rMax)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(rMin, rMax);
                Vector3 p = C + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (IsBlocked(p)) continue;
                if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 40f, Mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f)
                    return hit.point;
            }
            return C + Vector3.right * (LakeR + 10f);
        }

        bool IsBlocked(Vector3 p)
        {
            foreach (var b in blocked)
                if ((new Vector2(p.x - b.x, p.z - b.z)).sqrMagnitude < 25f) return true;
            return false;
        }

        void PlaceTree()
        {
            Vector3 p = RandomFloor(LakeR + 8f, pit.bottomRadius - 6f);
            float h = Random.Range(5f, 9f);
            var go = LowPolyPine.Spawn(transform, p, Quaternion.Euler(0, Random.Range(0f, 360f), 0), h, Random.Range(0, LowPolyPine.Variants), trunkMat, leafMat, true);
            go.name = "ChoppablePine";
            var hv = go.AddComponent<Harvestable>();
            hv.kind = Harvestable.Kind.Tree;
            hv.yieldAmount = 3;
            hv.regrowTime = 75f;
            hv.radius = 2.4f;
        }

        void PlaceReeds()
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(LakeR - 0.5f, LakeR + 2.5f);
            Vector3 p = C + new Vector3(Mathf.Cos(a) * r, pit.FloorHeight(r), Mathf.Sin(a) * r);
            if (IsBlocked(p)) return;
            var root = new GameObject("ReedBundle").transform;
            root.SetParent(transform, false);
            root.position = p;
            // Kamış kümesi: sivri yapraklar + koyu koçanlı saplar (göldeki düz sazlardan ayırt edilsin)
            if (headMat == null) headMat = Mat(new Color(0.42f, 0.25f, 0.13f), 0.12f, 0f);
            int clumps = Random.Range(2, 4);
            for (int i = 0; i < clumps; i++)
            {
                LowPolyProps.Cattail(Random.Range(0, LowPolyProps.CattailVariants), out var leafMesh, out var headMesh);
                var clump = new GameObject("Cattail").transform;
                clump.SetParent(root, false);
                clump.localPosition = i == 0 ? Vector3.zero : new Vector3(Random.Range(-0.5f, 0.5f), 0, Random.Range(-0.5f, 0.5f));
                clump.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                clump.localScale = Vector3.one * (i == 0 ? Random.Range(1.9f, 2.3f) : Random.Range(1.3f, 1.8f));
                Part(clump, leafMesh, reedMat);
                Part(clump, headMesh, headMat);
            }

            var hv = root.gameObject.AddComponent<Harvestable>();
            hv.kind = Harvestable.Kind.Reed;
            hv.yieldAmount = 1;
            hv.uses = 3;
            hv.regrowTime = 45f;
            hv.radius = 2f;
        }

        Harvestable PlaceScrap(Vector3 p, bool once)
        {
            var root = new GameObject("Scrap").transform;
            root.SetParent(transform, false);
            root.position = p;
            int kind = Random.Range(0, 3);
            GameObject part;
            if (kind == 0) // dişli
            {
                part = Prim(PrimitiveType.Cylinder, root, new Vector3(0, 0.12f, 0), new Vector3(0.9f, 0.05f, 0.9f));
                part.transform.localRotation = Quaternion.Euler(Random.Range(-25f, 25f), 0, Random.Range(-25f, 25f));
                for (int t = 0; t < 8; t++)
                {
                    var tooth = Prim(PrimitiveType.Cube, part.transform, Quaternion.Euler(0, t * 45f, 0) * Vector3.forward * 0.55f, new Vector3(0.18f, 1f, 0.18f));
                    tooth.transform.localRotation = Quaternion.Euler(0, t * 45f, 0);
                }
            }
            else if (kind == 1) // boru
            {
                part = Prim(PrimitiveType.Cylinder, root, new Vector3(0, 0.15f, 0), new Vector3(0.22f, 0.8f, 0.22f));
                part.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0);
            }
            else // sac + cıvata
            {
                part = Prim(PrimitiveType.Cube, root, new Vector3(0, 0.1f, 0), new Vector3(0.9f, 0.04f, 0.6f));
                part.transform.localRotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), 0);
                Prim(PrimitiveType.Cylinder, root, new Vector3(0.25f, 0.18f, 0.1f), new Vector3(0.12f, 0.1f, 0.12f));
            }
            var hv = root.gameObject.AddComponent<Harvestable>();
            hv.kind = Harvestable.Kind.Scrap;
            hv.yieldAmount = 1;
            hv.regrowTime = once ? 1e9f : 70f;
            hv.radius = 1.8f;
            return hv;
        }

        Material headMat;

        static void Part(Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = metalMat;
            return go;
        }

        /// <summary>Rastgele olay: gökten hurda yağar, yere inince toplanabilir.</summary>
        public void ScrapRain(int count)
        {
            StartCoroutine(ScrapRainRoutine(count));
        }

        IEnumerator ScrapRainRoutine(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 ground = RandomFloor(LakeR + 3f, pit.bottomRadius - 4f);
                var hv = PlaceScrap(ground + Vector3.up * 60f, true);
                StartCoroutine(Drop(hv, ground));
                yield return new WaitForSeconds(0.35f);
            }
        }

        IEnumerator Drop(Harvestable hv, Vector3 ground)
        {
            hv.enabled = false; // inene kadar toplanamaz
            float v = 0f;
            var t = hv.transform;
            while (t.position.y > ground.y)
            {
                v += 25f * Time.deltaTime;
                t.position += Vector3.down * v * Time.deltaTime;
                t.Rotate(200f * Time.deltaTime, 90f * Time.deltaTime, 0f);
                yield return null;
            }
            t.position = ground;
            t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            hv.enabled = true;
        }

        static Material Mat(Color tint, float gloss, float metallic)
        {
            var m = new Material(Shader.Find("Standard")) { color = tint };
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metallic);
            return m;
        }
    }
}
