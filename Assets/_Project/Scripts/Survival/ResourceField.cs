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
            trunkMat = Mat(0.24f, 0.1f, 0f);
            leafMat = Mat(0.34f, 0.04f, 0f);
            metalMat = Mat(0.62f, 0.6f, 0.75f);
            reedMat = Mat(0.55f, 0.05f, 0f);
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
            for (int i = 0; i < 9; i++)
            {
                float h = Random.Range(1.1f, 2f);
                var s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(root, false);
                s.transform.localPosition = new Vector3(Random.Range(-0.35f, 0.35f), h * 0.5f, Random.Range(-0.35f, 0.35f));
                s.transform.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), 0, Random.Range(-12f, 12f));
                s.transform.localScale = new Vector3(0.05f, h * 0.5f, 0.05f);
                s.GetComponent<Renderer>().sharedMaterial = reedMat;
            }
            // Tepede lif püskülü: diğer sazlardan ayırt edilsin
            var tuft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(tuft.GetComponent<Collider>());
            tuft.transform.SetParent(root, false);
            tuft.transform.localPosition = Vector3.up * 1.9f;
            tuft.transform.localScale = new Vector3(0.35f, 0.5f, 0.35f);
            tuft.GetComponent<Renderer>().sharedMaterial = Mat(0.85f, 0.02f, 0f);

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

        static Material Mat(float gray, float gloss, float metallic)
        {
            var m = new Material(Shader.Find("Standard")) { color = new Color(gray, gray, gray) };
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metallic);
            return m;
        }
    }
}
