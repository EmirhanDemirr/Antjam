using System;
using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Cosmetics
{
    /// <summary>
    /// Bir kiwinin taktığı aksesuarlar. Bone_Head altına bir "çapa" kurar: ekseni gaga yönü (ileri) + kiwinin yukarısı,
    /// ölçeği L (kafa → gaga ucu). Çapa dinlenme pozundan (bindpose) hesaplanır, böylece animasyon/menü pozu sapıtmaz.
    /// </summary>
    public class KiwiCosmetics : MonoBehaviour
    {
        public Transform Anchor { get; private set; }
        public float L { get; private set; }
        readonly Dictionary<Slot, (CosmeticItem item, GameObject go)> worn = new Dictionary<Slot, (CosmeticItem, GameObject)>();

        public bool IsWearing(string id)
        {
            foreach (var w in worn.Values) if (w.item.id == id) return true;
            return false;
        }

        public void Wear(CosmeticItem item)
        {
            if (item == null || !EnsureAnchor()) return;
            Remove(item.slot);
            var go = CosmeticCatalog.Spawn(item, Anchor, gameObject.layer);
            go.transform.localPosition = item.pos * L;
            go.transform.localRotation = Quaternion.Euler(item.euler);
            go.transform.localScale = Vector3.one * (item.scale * L);
            worn[item.slot] = (item, go);
        }

        public void Remove(Slot slot)
        {
            if (!worn.TryGetValue(slot, out var w)) return;
            if (w.go != null) Destroy(w.go);
            worn.Remove(slot);
        }

        public void RemoveAll()
        {
            foreach (var s in new List<Slot>(worn.Keys)) Remove(s);
        }

        /// <summary>Kafanın ortası (portre kamerası için).</summary>
        public Vector3 HeadCenter => Anchor != null ? Anchor.TransformPoint(new Vector3(0f, 0.25f, 0f) * L) : transform.position;

        bool EnsureAnchor()
        {
            if (Anchor != null) return true;
            var head = Deep(transform, "Bone_Head");
            var tip = Deep(transform, "Bone_HeadTop2");
            Transform parent = head != null ? head : transform;
            Vector3 up = transform.up;
            Quaternion worldRot; float l;

            var smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (head != null && tip != null && smr != null && smr.sharedMesh != null && TryRest(smr, head, tip, out Quaternion localRot, out l))
            {
                Anchor = MakeAnchor(parent);
                Anchor.localRotation = localRot;
                L = l;
                return true;
            }
            if (head != null && tip != null)
            {
                Vector3 f = Vector3.ProjectOnPlane(tip.position - head.position, up);
                worldRot = Quaternion.LookRotation(f.sqrMagnitude > 1e-6f ? f : transform.forward, up);
                l = Vector3.Distance(tip.position, head.position);
            }
            else
            {
                // kemiksiz eski model: boyun üstüne kaba yerleşim
                var r = GetComponentInChildren<Renderer>();
                float h = r != null ? r.bounds.size.y : 1f;
                l = h / 2.67f;
                worldRot = Quaternion.LookRotation(transform.forward, up);
                parent = transform;
            }
            Anchor = MakeAnchor(parent);
            if (head == null) Anchor.position = transform.position + up * (l * 1.9f);
            Anchor.rotation = worldRot;
            L = l;
            return true;
        }

        Transform MakeAnchor(Transform parent)
        {
            var a = new GameObject("CosmeticAnchor") { layer = gameObject.layer }.transform;
            a.SetParent(parent, false);
            var s = parent.lossyScale;
            a.localScale = new Vector3(1f / Mathf.Max(1e-5f, s.x), 1f / Mathf.Max(1e-5f, s.y), 1f / Mathf.Max(1e-5f, s.z));
            return a;
        }

        /// <summary>Bindpose'tan kafa ve gaga ucunun dinlenme konumu → çapanın kafa kemiğine göre yerel dönüşü.</summary>
        bool TryRest(SkinnedMeshRenderer smr, Transform head, Transform tip, out Quaternion localRot, out float l)
        {
            localRot = Quaternion.identity; l = 0f;
            var bones = smr.bones;
            var bp = smr.sharedMesh.bindposes;
            int hi = Array.IndexOf(bones, head), ti = Array.IndexOf(bones, tip);
            if (hi < 0 || ti < 0 || bp == null || bp.Length != bones.Length) return false;
            Matrix4x4 hr = bp[hi].inverse, tr = bp[ti].inverse;          // kemik → mesh uzayı (dinlenme)
            Vector3 ph = hr.GetColumn(3), pt = tr.GetColumn(3);
            Vector3 upM = smr.transform.InverseTransformDirection(transform.up).normalized;
            Vector3 f = Vector3.ProjectOnPlane(pt - ph, upM);
            if (f.sqrMagnitude < 1e-8f) return false;
            Quaternion rm = Quaternion.LookRotation(f, upM);
            Quaternion headRest = Quaternion.LookRotation(hr.GetColumn(2), hr.GetColumn(1));
            localRot = Quaternion.Inverse(headRest) * rm;
            l = smr.transform.TransformVector(pt - ph).magnitude;
            return l > 1e-5f;
        }

        static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = Deep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }
    }

    /// <summary>Oyuncunun gardırobu: yapılmış aksesuarlar + takılı olanlar (PlayerPrefs'te kalıcı).</summary>
    public static class Wardrobe
    {
        const string OwnedKey = "antjam.cos.owned", WornKey = "antjam.cos.worn";
        static HashSet<string> owned;
        static Dictionary<Slot, string> wornIds;
        public static event Action Changed;

        static void Load()
        {
            if (owned != null) return;
            owned = new HashSet<string>(Split(PlayerPrefs.GetString(OwnedKey, "")));
            wornIds = new Dictionary<Slot, string>();
            foreach (var id in Split(PlayerPrefs.GetString(WornKey, "")))
            {
                var it = CosmeticCatalog.Get(id);
                if (it != null && owned.Contains(id)) wornIds[it.slot] = id;
            }
        }

        static IEnumerable<string> Split(string s)
        {
            foreach (var p in s.Split(',')) if (!string.IsNullOrEmpty(p)) yield return p;
        }

        static void Save()
        {
            PlayerPrefs.SetString(OwnedKey, string.Join(",", owned));
            PlayerPrefs.SetString(WornKey, string.Join(",", wornIds.Values));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static bool Owns(string id) { Load(); return owned.Contains(id); }
        public static bool Wears(string id) { Load(); var it = CosmeticCatalog.Get(id); return it != null && wornIds.TryGetValue(it.slot, out var w) && w == id; }

        public static void Unlock(string id) { Load(); owned.Add(id); Save(); }

        /// <summary>Takılıysa çıkarır, değilse takar (aynı yuvadakini değiştirir). Takıldıysa true.</summary>
        public static bool Toggle(string id)
        {
            Load();
            var it = CosmeticCatalog.Get(id);
            if (it == null) return false;
            bool on = !(wornIds.TryGetValue(it.slot, out var w) && w == id);
            if (on) wornIds[it.slot] = id; else wornIds.Remove(it.slot);
            Save();
            return on;
        }

        public static void ApplyTo(KiwiCosmetics k)
        {
            Load();
            if (k == null) return;
            k.RemoveAll();
            foreach (var id in wornIds.Values) k.Wear(CosmeticCatalog.Get(id));
        }
    }
}
