using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Sanat kütüphanesi: dış paketlerden seçilen modeller (ağaçlar vb.) tek yerde.
    /// Asset: Assets/_Project/Resources/Antjam/ArtLibrary.asset — sahnelere dokunmadan model değiştirmek için.
    /// </summary>
    [CreateAssetMenu(menuName = "Antjam/Art Library", fileName = "ArtLibrary")]
    public class ArtLibrary : ScriptableObject
    {
        [Tooltip("Çukura, kenara ve menü arka planına dağıtılan ağaç prefab'ları")]
        public GameObject[] trees;

        [Header("Ağaç boyları (m) — kiwi ~0.7 m")]
        public Vector2 floorTreeHeight = new Vector2(7f, 14f);
        public Vector2 rimTreeHeight = new Vector2(8f, 16f);
        public Vector2 wallTreeHeight = new Vector2(4f, 8f);
        public Vector2 menuTreeHeight = new Vector2(4f, 9f);

        static ArtLibrary cached;
        public static ArtLibrary Get()
        {
            if (cached == null) cached = Resources.Load<ArtLibrary>("Antjam/ArtLibrary");
            return cached;
        }

        public static bool HasTrees(out GameObject[] trees)
        {
            var lib = Get();
            trees = lib != null ? lib.trees : null;
            return trees != null && trees.Length > 0 && trees[0] != null;
        }

        /// <summary>Prefab'ı örnekler, boyunu hedef yüksekliğe ölçekler, collider'larını kapatır, gövdeye kapsül ekler.</summary>
        public static GameObject SpawnTree(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, float height, bool trunkCollider, HideFlags flags, bool alignBase = true)
        {
            var go = Object.Instantiate(prefab, parent);
            go.hideFlags = flags;
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                // Dönüşten bağımsız ölç: yerel uzayda boy
                go.transform.localRotation = Quaternion.identity;
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float h = Mathf.Max(0.01f, b.size.y);
                go.transform.localScale *= height / h;
                if (alignBase)
                {
                    // Pivot nerede olursa olsun gövdenin dibi zemine otursun
                    b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    float baseY = parent != null ? parent.TransformPoint(localPos).y : localPos.y;
                    go.transform.position += Vector3.up * (baseY - b.min.y - 0.15f);
                }
                go.transform.localRotation = localRot;
            }
            if (trunkCollider)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                float s = go.transform.lossyScale.y;
                cap.height = height / Mathf.Max(0.0001f, s);
                cap.center = Vector3.up * cap.height * 0.5f;
                cap.radius = height * 0.05f / Mathf.Max(0.0001f, s);
            }
            return go;
        }
    }
}
