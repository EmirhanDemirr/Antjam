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
            PlaceBenchSupplies();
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
            BuildReeds(p, Random.Range(2, 4), 1f, 3);
        }

        Harvestable BuildReeds(Vector3 p, int clumps, float scale, int uses)
        {
            var root = new GameObject("ReedBundle").transform;
            root.SetParent(transform, false);
            root.position = p;
            // Kamış kümesi: sivri yapraklar + koyu koçanlı saplar (göldeki düz sazlardan ayırt edilsin)
            if (headMat == null) headMat = Mat(new Color(0.42f, 0.25f, 0.13f), 0.12f, 0f);

            for (int i = 0; i < clumps; i++)
            {
                LowPolyProps.Cattail(Random.Range(0, LowPolyProps.CattailVariants), out var leafMesh, out var headMesh);
                var clump = new GameObject("Cattail").transform;
                clump.SetParent(root, false);
                clump.localPosition = i == 0 ? Vector3.zero : new Vector3(Random.Range(-0.5f, 0.5f), 0, Random.Range(-0.5f, 0.5f));
                clump.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                clump.localScale = Vector3.one * scale * (i == 0 ? Random.Range(1.9f, 2.3f) : Random.Range(1.3f, 1.8f));
                Part(clump, leafMesh, reedMat);
                Part(clump, headMesh, headMat);
            }

            var hv = root.gameObject.AddComponent<Harvestable>();
            hv.kind = Harvestable.Kind.Reed;
            hv.yieldAmount = 1;
            hv.uses = uses;
            hv.regrowTime = 45f;
            hv.radius = 2f;
            return hv;
        }

        // ------------------------------------------------------------ (Emir) checkpoint ikmali
        /// <summary>
        /// Başlangıç dışındaki her tezgâhın platformuna küçük birer ağaç, hurda ve saz: yukarıda yeni kanat yapmak isteyen
        /// oyuncu dibe inmeden biraz malzeme bulsun. Her biri 1 birim verir ve bir süre sonra yeniden çıkar.
        /// </summary>
        void PlaceBenchSupplies()
        {
            Level.Workbench first = null;
            foreach (var wb in Level.Workbench.All)
                if (wb != null && (first == null || wb.order < first.order)) first = wb;

            foreach (var wb in Level.Workbench.All)
            {
                if (wb == null || wb == first) continue;
                var spots = new List<Vector3>();
                Vector3 c = wb.transform.position;
                Vector3 front = wb.SpawnPosition; front.y = c.y;
                // Tezgâhın E alanının hemen dışında, platformun üstünde zemin ara (önü, yani doğma noktası boş kalsın)
                for (int ring = 0; ring < 3 && spots.Count < 3; ring++)
                {
                    float rad = wb.interactRadius + 0.8f + ring * 1.2f;
                    for (int i = 0; i < 12 && spots.Count < 3; i++)
                    {
                        float a = (i * 30f + ring * 15f) * Mathf.Deg2Rad;
                        Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
                        if ((new Vector2(p.x - front.x, p.z - front.z)).sqrMagnitude < 2.5f * 2.5f) continue;
                        if (!Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 8f, Mask, QueryTriggerInteraction.Ignore)) continue;
                        if (hit.normal.y < 0.75f || Mathf.Abs(hit.point.y - c.y) > 1.5f) continue;
                        bool close = false;
                        foreach (var s in spots) if ((s - hit.point).sqrMagnitude < 2.2f * 2.2f) close = true;
                        if (!close) spots.Add(hit.point);
                    }
                }
                if (spots.Count > 0) PlaceLogs(spots[0]);
                if (spots.Count > 1) PlaceScrap(spots[1], false).yieldAmount = 1;
                if (spots.Count > 2) BuildReeds(spots[2], 1, 0.7f, 1);
            }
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

        /// <summary>(Emir) Hurda gibi yerden alınan küçük kütük yığını: 1 odun.</summary>
        Harvestable PlaceLogs(Vector3 p)
        {
            var root = new GameObject("LogPile").transform;
            root.SetParent(transform, false);
            root.position = p;
            root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            // İki kütük yan yana, biri üstlerinde çapraz
            Vector3[] pos = { new Vector3(-0.14f, 0.1f, 0f), new Vector3(0.14f, 0.1f, 0f), new Vector3(0f, 0.27f, 0.02f) };
            float[] yaw = { 0f, 4f, 70f };
            for (int i = 0; i < pos.Length; i++)
            {
                var log = Prim(PrimitiveType.Cylinder, root, pos[i], new Vector3(0.2f, 0.36f, 0.2f));
                log.transform.localRotation = Quaternion.Euler(0f, yaw[i], 90f);
                log.GetComponent<Renderer>().sharedMaterial = trunkMat;
            }
            var hv = root.gameObject.AddComponent<Harvestable>();
            hv.kind = Harvestable.Kind.Tree;
            hv.pickup = true;
            hv.yieldAmount = 1;
            hv.regrowTime = 70f;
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

        static Material Mat(Color tint, float gloss, float metallic)
        {
            var m = new Material(Shader.Find("Standard")) { color = tint };
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metallic);
            return m;
        }
    }
}
