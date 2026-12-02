using System.Collections.Generic;
using Antjam.Survival;
using UnityEngine;

namespace Antjam.Cosmetics
{
    public enum Slot { Head, Eyes, Face, Neck }

    /// <summary>
    /// Kiwi aksesuarları: tezgâhta malzemeyle yapılır, kafaya takılır.
    /// Modeller koddan kurulur (doku yok); birim uzay: x sağ, y yukarı, z ileri (gaga yönü).
    /// Yerleşim "L" biriminde: Bone_Head → Bone_HeadTop2 (gaga ucu) uzaklığı. Kiwi.fbx kafası Maya'da ölçüldü:
    /// kafatası x ±0.43, tepe y 0.75, ense z -0.45, gaga kökü z ≈ 0.4 (y ≈ 0), boğaz y ≈ -0.45.
    /// </summary>
    public class CosmeticItem
    {
        public string id, name;
        public Slot slot;
        public int wood, metal, fabric;
        public Vector3 pos, euler;      // kafa çapasında, L biriminde
        public float scale;
        public System.Action<CosmeticModel> build;

        public bool Affordable(Inventory inv)
            => inv != null && inv.Get(Resource.Wood) >= wood && inv.Get(Resource.Metal) >= metal && inv.Get(Resource.Fabric) >= fabric;

        public void Pay(Inventory inv)
        {
            if (inv == null || Inventory.Unlimited) return;
            inv.Add(Resource.Wood, -wood); inv.Add(Resource.Metal, -metal); inv.Add(Resource.Fabric, -fabric);
        }
    }

    /// <summary>Bir aksesuarın renkli parçaları (her renk ayrı mesh + malzeme).</summary>
    public class CosmeticModel
    {
        public readonly List<(MeshBuilder mb, Color color, float gloss, float metal)> parts = new List<(MeshBuilder, Color, float, float)>();
        public MeshBuilder Part(Color c, float gloss = 0.3f, float metal = 0f)
        {
            var mb = new MeshBuilder();
            parts.Add((mb, c, gloss, metal));
            return mb;
        }
    }

    public static class CosmeticCatalog
    {
        public static readonly List<CosmeticItem> All = new List<CosmeticItem>
        {
            new CosmeticItem { id = "sunglasses", name = "Güneş Gözlüğü", slot = Slot.Eyes, metal = 1, fabric = 1,
                pos = new Vector3(0f, 0.34f, 0.47f), euler = new Vector3(4f, 0f, 0f), scale = 0.85f, build = Aviators },
            new CosmeticItem { id = "heartglasses", name = "Kalp Gözlük", slot = Slot.Eyes, fabric = 2,
                pos = new Vector3(0f, 0.34f, 0.47f), euler = new Vector3(4f, 0f, 0f), scale = 0.85f, build = HeartGlasses },
            new CosmeticItem { id = "tophat", name = "Silindir Şapka", slot = Slot.Head, fabric = 3,
                pos = new Vector3(0f, 0.62f, -0.03f), euler = new Vector3(-6f, 0f, 6f), scale = 0.85f, build = TopHat },
            new CosmeticItem { id = "cap", name = "Kep", slot = Slot.Head, wood = 1, fabric = 2,
                pos = new Vector3(0f, 0.41f, -0.03f), euler = new Vector3(-6f, 0f, 0f), scale = 0.98f, build = Cap },
            new CosmeticItem { id = "crown", name = "Taç", slot = Slot.Head, metal = 2,
                pos = new Vector3(0f, 0.6f, -0.02f), euler = new Vector3(-4f, 0f, 3f), scale = 0.88f, build = Crown },
            new CosmeticItem { id = "mustache", name = "Bıyık", slot = Slot.Face, fabric = 1,
                // gaga kökünün üstü (Kiwi.fbx: z 0.5'te gaga y -0.07..0.11, x ±0.09): orta kalın kısım gaganın sırtına oturur
                pos = new Vector3(0f, 0.085f, 0.5f), euler = new Vector3(-6f, 0f, 0f), scale = 0.6f, build = Mustache },
            new CosmeticItem { id = "bowtie", name = "Papyon", slot = Slot.Neck, wood = 1, fabric = 1,
                pos = new Vector3(0f, -0.43f, 0.36f), euler = new Vector3(15f, 0f, 0f), scale = 0.55f, build = BowTie },
        };

        public static CosmeticItem Get(string id)
        {
            foreach (var i in All) if (i.id == id) return i;
            return null;
        }

        // ------------------------------------------------------------ model önbelleği
        static readonly Dictionary<string, List<(Mesh mesh, Material mat)>> cache = new Dictionary<string, List<(Mesh, Material)>>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static List<(Mesh mesh, Material mat)> Parts(CosmeticItem item)
        {
            if (cache.TryGetValue(item.id, out var list)) return list;
            var model = new CosmeticModel();
            item.build(model);
            list = new List<(Mesh, Material)>();
            int k = 0;
            foreach (var p in model.parts)
                if (!p.mb.Empty) list.Add((p.mb.ToMesh(item.id + "_" + k++), Mat(p.color, p.gloss, p.metal)));
            cache[item.id] = list;
            return list;
        }

        static Material Mat(Color c, float gloss, float metal)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + gloss.ToString("0.00") + metal.ToString("0.00");
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            var sh = Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Diffuse");
            m = new Material(sh) { name = "Cosmetic_" + key, color = c, hideFlags = HideFlags.DontSave };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            mats[key] = m;
            return m;
        }

        /// <summary>Aksesuarı (birim boyutta) verilen ebeveynin altına kurar.</summary>
        public static GameObject Spawn(CosmeticItem item, Transform parent, int layer)
        {
            var root = new GameObject("Cosmetic_" + item.id) { layer = layer };
            root.transform.SetParent(parent, false);
            foreach (var (mesh, mat) in Parts(item))
            {
                var go = new GameObject(mesh.name) { layer = layer };
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            }
            return root;
        }

        static Matrix4x4 M(Vector3 p, Vector3 e, float s = 1f) => Matrix4x4.TRS(p, Quaternion.Euler(e), Vector3.one * s);
        static Matrix4x4 M(Vector3 p, Vector3 e, Vector3 s) => Matrix4x4.TRS(p, Quaternion.Euler(e), s);
        static readonly Matrix4x4 I = Matrix4x4.identity;

        // ------------------------------------------------------------ gözlükler
        static readonly Color Gold = new Color(0.98f, 0.76f, 0.3f);

        static List<Vector2> AviatorLens()
        {
            var o = new List<Vector2>();
            for (int i = 0; i < 44; i++)
            {
                float t = i / 44f * Mathf.PI * 2f, c = Mathf.Cos(t), s = Mathf.Sin(t);
                float x = 0.2f * c, y = 0.155f * s;
                if (s < 0f) { y *= 1f + 0.45f * Mathf.Max(0f, c); x += 0.02f * Mathf.Max(0f, c) * -s; }   // dışa-aşağı damla
                else y *= 0.84f;
                o.Add(new Vector2(x, y));
            }
            return o;
        }

        static List<Vector2> HeartShape(float scale)
        {
            var o = new List<Vector2>();
            const int n = 60;
            for (int i = n - 1; i >= 0; i--)          // parametrik kalp saat yönünde: ters çevir → CCW
            {
                float t = i / (float)n * Mathf.PI * 2f;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                o.Add(new Vector2(x, y + 2.5f) * scale);
            }
            return o;
        }

        static List<Vector2> Highlight() => new List<Vector2>
        {
            new Vector2(-0.12f, -0.03f), new Vector2(-0.085f, -0.03f), new Vector2(0.0f, 0.085f), new Vector2(-0.035f, 0.085f),
        };

        /// <summary>Ortak gözlük iskeleti: sağ cam kurulur, aynalanır; köprü, üst çubuk, saplar.</summary>
        static void Glasses(CosmeticModel m, List<Vector2> lens, Vector3 lensCenter, Color glass, float glassGloss, Color frame, float frameMetal, bool topBar)
        {
            var g = m.Part(glass, glassGloss, 0.2f);
            var f = m.Part(frame, 0.75f, frameMetal);
            var w = m.Part(new Color(1f, 1f, 1f), 0.9f);
            var lm = M(lensCenter, new Vector3(0f, 12f, 0f));
            var mg = g.Mark; var mf = f.Mark; var mw = w.Mark;
            g.Extrude(lens, 0.03f, 0.01f, lm);
            var ring = MeshBuilder.To3(lens);
            for (int i = 0; i < ring.Count; i++) ring[i] *= 1.03f;
            f.Tube(ring, _ => 0.017f, 8, true, lm, 1f, Vector3.forward);
            w.Extrude(Highlight(), 0.004f, 0f, lm * Matrix4x4.Translate(new Vector3(0f, 0f, 0.018f)));
            // menteşe + sap
            Vector3 outer = lm.MultiplyPoint3x4(new Vector3(0.2f, 0.06f, 0f));
            f.Sphere(outer, Vector3.one * 0.024f, 10, I);
            var arm = MeshBuilder.Smooth(new[] { outer, outer + new Vector3(0.045f, 0f, -0.15f), new Vector3(outer.x + 0.07f, outer.y - 0.01f, -0.5f), new Vector3(outer.x + 0.06f, outer.y - 0.09f, -0.6f) }, 6);
            f.Tube(arm, _ => 0.014f, 8, false, I);
            g.MirrorX(mg); f.MirrorX(mf); w.MirrorX(mw);
            // köprü
            float inner = lensCenter.x - 0.19f;
            var bridge = MeshBuilder.Smooth(new[] { new Vector3(inner, 0.06f, 0f), new Vector3(0f, 0.09f, 0.012f), new Vector3(-inner, 0.06f, 0f) }, 8);
            f.Tube(bridge, _ => 0.015f, 8, false, I);
            if (topBar)
            {
                var bar = MeshBuilder.Smooth(new[]
                {
                    new Vector3(-outer.x, 0.125f, outer.z * 0.6f), new Vector3(-lensCenter.x, 0.15f, 0.004f), new Vector3(0f, 0.145f, 0.015f),
                    new Vector3(lensCenter.x, 0.15f, 0.004f), new Vector3(outer.x, 0.125f, outer.z * 0.6f),
                }, 6);
                f.Tube(bar, _ => 0.012f, 8, false, I);
            }
        }

        static void Aviators(CosmeticModel m)
            => Glasses(m, AviatorLens(), new Vector3(0.24f, 0f, 0f), new Color(0.06f, 0.07f, 0.1f), 0.95f, Gold, 0.6f, true);

        static void HeartGlasses(CosmeticModel m)
            => Glasses(m, HeartShape(0.0118f), new Vector3(0.23f, 0f, 0f), new Color(1f, 0.3f, 0.48f), 0.85f, new Color(0.98f, 0.97f, 0.95f), 0f, false);

        // ------------------------------------------------------------ şapkalar
        static void TopHat(CosmeticModel m)
        {
            var hat = m.Part(new Color(0.1f, 0.09f, 0.1f), 0.4f);
            hat.Lathe(new List<Vector2>
            {
                new Vector2(0.0001f, 0f), new Vector2(0.56f, 0f), new Vector2(0.62f, 0.015f), new Vector2(0.645f, 0.05f), new Vector2(0.63f, 0.08f),
                new Vector2(0.58f, 0.07f), new Vector2(0.45f, 0.06f), new Vector2(0.37f, 0.06f), new Vector2(0.36f, 0.065f),
                new Vector2(0.368f, 0.3f), new Vector2(0.39f, 0.61f), new Vector2(0.39f, 0.61f), new Vector2(0.38f, 0.635f),
                new Vector2(0.3f, 0.645f), new Vector2(0.0001f, 0.65f),
            }, 44, I);
            var band = m.Part(new Color(1f, 0.8f, 0.25f), 0.35f);
            band.Lathe(new List<Vector2> { new Vector2(0.364f, 0.068f), new Vector2(0.381f, 0.074f), new Vector2(0.386f, 0.17f), new Vector2(0.37f, 0.178f) }, 44, I);
            // tüy: bantta, yana ve arkaya yatık
            var feather = m.Part(new Color(0.9f, 0.18f, 0.12f), 0.25f);
            var path = MeshBuilder.Smooth(new[] { new Vector3(0.37f, 0.1f, -0.12f), new Vector3(0.43f, 0.32f, -0.2f), new Vector3(0.42f, 0.56f, -0.3f), new Vector3(0.33f, 0.76f, -0.4f) }, 8);
            feather.Tube(path, t => 0.008f + 0.07f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)), 10, false, I, 0.25f, Vector3.forward);   // yaprak yüzeyi şapkaya yaslı, yandan ince
            var quill = m.Part(new Color(1f, 0.93f, 0.8f), 0.3f);
            quill.Tube(path, t => 0.008f * (1f - t) + 0.002f, 6, false, I);
        }

        static void Cap(CosmeticModel m)
        {
            Color blue = new Color(0.16f, 0.38f, 0.86f);
            var dome = m.Part(blue, 0.25f);
            var prof = new List<Vector2> { new Vector2(0.44f, -0.025f), new Vector2(0.458f, 0f) };
            for (int k = 1; k <= 14; k++) { float a = k / 14f * Mathf.PI * 0.5f; prof.Add(new Vector2(Mathf.Max(0.0001f, 0.458f * Mathf.Cos(a)), 0.37f * Mathf.Sin(a))); }
            dome.Lathe(prof, 44, I);
            dome.Sphere(new Vector3(0f, 0.37f, 0f), new Vector3(0.05f, 0.03f, 0.05f), 12, I);
            // dikiş çizgileri
            var seam = m.Part(blue * 0.75f, 0.2f);
            for (int s = 0; s < 6; s++)
            {
                float ph = (s * 60f + 30f) * Mathf.Deg2Rad;
                var pts = new List<Vector3>();
                for (int k = 0; k <= 12; k++)
                {
                    float a = k / 12f * Mathf.PI * 0.47f;
                    float r = 0.462f * Mathf.Cos(a);
                    pts.Add(new Vector3(r * Mathf.Cos(ph), 0.374f * Mathf.Sin(a), r * Mathf.Sin(ph)));
                }
                seam.Tube(pts, _ => 0.007f, 6, false, I);
            }
            // siperlik: ön yarıda, kubbe kenarından dışa
            var bill = m.Part(new Color(0.13f, 0.31f, 0.74f), 0.25f);
            var outline = new List<Vector2>();
            const int n = 18;
            for (int i = 0; i <= n; i++)
            {
                float x = Mathf.Lerp(0.42f, -0.42f, i / (float)n);
                float yb = Mathf.Sqrt(Mathf.Max(0f, 0.458f * 0.458f - x * x)) * 0.92f;
                outline.Add(new Vector2(x, yb + 0.34f * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / 0.43f) * (x / 0.43f)))));
            }
            for (int i = 1; i < n; i++)
            {
                float x = Mathf.Lerp(-0.42f, 0.42f, i / (float)n);
                outline.Add(new Vector2(x, Mathf.Sqrt(Mathf.Max(0f, 0.458f * 0.458f - x * x)) * 0.92f));
            }
            bill.Extrude(outline, 0.035f, 0.012f, M(new Vector3(0f, 0.01f, 0f), new Vector3(100f, 0f, 0f)));
            // ön arma: beyaz disk + kırmızı kalp
            var lp = M(new Vector3(0f, 0.215f, 0.375f), new Vector3(-41f, 0f, 0f));
            var logo = m.Part(new Color(0.98f, 0.97f, 0.94f), 0.3f);
            logo.Extrude(MeshBuilder.Circle(0.1f, 28), 0.024f, 0.007f, lp);
            var heart = m.Part(new Color(0.9f, 0.12f, 0.1f), 0.4f);
            heart.Extrude(HeartShape(0.0036f), 0.012f, 0.003f, lp * Matrix4x4.Translate(new Vector3(0f, -0.004f, 0.014f)));
        }

        static void Crown(CosmeticModel m)
        {
            var gold = m.Part(new Color(1f, 0.78f, 0.25f), 0.78f, 0.5f);
            gold.Lathe(new List<Vector2>
            {
                new Vector2(0.33f, 0f), new Vector2(0.372f, 0f), new Vector2(0.372f, 0f), new Vector2(0.372f, 0.17f), new Vector2(0.372f, 0.17f),
                new Vector2(0.33f, 0.17f), new Vector2(0.33f, 0.17f), new Vector2(0.33f, 0f),
            }, 48, I);
            gold.Lathe(new List<Vector2> { new Vector2(0.37f, 0f), new Vector2(0.388f, 0.012f), new Vector2(0.388f, 0.035f), new Vector2(0.37f, 0.047f) }, 48, I);
            gold.Lathe(new List<Vector2> { new Vector2(0.37f, 0.123f), new Vector2(0.388f, 0.135f), new Vector2(0.388f, 0.158f), new Vector2(0.37f, 0.17f) }, 48, I);
            var spike = MeshBuilder.Chaikin(new List<Vector2>
            {
                new Vector2(-0.1f, 0f), new Vector2(0.1f, 0f), new Vector2(0.052f, 0.08f), new Vector2(0.014f, 0.2f), new Vector2(-0.014f, 0.2f), new Vector2(-0.052f, 0.08f),
            }, 1);
            var red = m.Part(new Color(0.88f, 0.08f, 0.14f), 0.95f);
            var blue = m.Part(new Color(0.15f, 0.38f, 0.95f), 0.95f);
            var pearl = m.Part(new Color(1f, 0.97f, 0.9f), 0.85f);
            for (int k = 0; k < 5; k++)
            {
                float ang = (90f + k * 72f) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var rot = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(12f, 0f, 0f);
                var sm = Matrix4x4.TRS(outward * 0.352f + Vector3.up * 0.15f, rot, Vector3.one);
                gold.Extrude(spike, 0.03f, 0.008f, sm);
                pearl.Sphere(sm.MultiplyPoint3x4(new Vector3(0f, 0.2f, 0f)), Vector3.one * 0.03f, 12, I);
                var gm = Matrix4x4.TRS(outward * 0.385f + Vector3.up * 0.085f, Quaternion.LookRotation(outward, Vector3.up), Vector3.one);
                (k % 2 == 0 ? red : blue).Sphere(Vector3.zero, new Vector3(0.034f, 0.03f, 0.016f), 12, gm);
            }
        }

        // ------------------------------------------------------------ bıyık + papyon
        static void Mustache(CosmeticModel m)
        {
            var hair = m.Part(new Color(0.2f, 0.11f, 0.06f), 0.15f);
            var mk = hair.Mark;
            var raw = new[]
            {
                new Vector3(0f, 0f), new Vector3(0.07f, -0.025f), new Vector3(0.16f, -0.045f), new Vector3(0.25f, -0.035f),
                new Vector3(0.32f, 0.0f), new Vector3(0.355f, 0.06f), new Vector3(0.34f, 0.11f), new Vector3(0.3f, 0.125f), new Vector3(0.275f, 0.1f),
            };
            var path = MeshBuilder.Smooth(raw, 6);
            for (int i = 0; i < path.Count; i++) { var p = path[i]; p.z = -p.x * p.x * 0.9f; path[i] = p; }
            hair.Tube(path, t => 0.011f + 0.052f * Mathf.Pow(1f - t, 0.8f), 10, false, I, 0.6f, new Vector3(0f, 1f, 0f));
            hair.MirrorX(mk);
        }

        static void BowTie(CosmeticModel m)
        {
            var wing = MeshBuilder.Chaikin(new List<Vector2>
            {
                new Vector2(0.03f, -0.055f), new Vector2(0.12f, -0.085f), new Vector2(0.22f, -0.13f), new Vector2(0.29f, -0.15f),
                new Vector2(0.315f, -0.1f), new Vector2(0.325f, 0f), new Vector2(0.315f, 0.1f), new Vector2(0.29f, 0.15f),
                new Vector2(0.22f, 0.13f), new Vector2(0.12f, 0.085f), new Vector2(0.03f, 0.055f),
            }, 2);
            var cloth = m.Part(new Color(1f, 0.8f, 0.22f), 0.3f);
            var dots = m.Part(new Color(1f, 0.98f, 0.94f), 0.3f);
            var mc = cloth.Mark; var md = dots.Mark;
            var wm = M(Vector3.zero, new Vector3(0f, 10f, 0f));
            cloth.Extrude(wing, 0.07f, 0.025f, wm);
            foreach (var c in new[] { new Vector2(0.13f, 0.025f), new Vector2(0.21f, -0.06f), new Vector2(0.24f, 0.065f) })
                dots.Extrude(MeshBuilder.Circle(0.022f, 16, c), 0.006f, 0f, wm * Matrix4x4.Translate(new Vector3(0f, 0f, 0.036f)));
            cloth.MirrorX(mc); dots.MirrorX(md);
            var knotShape = new List<Vector2>();
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                knotShape.Add(new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.5f) * 0.055f, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.5f) * 0.07f));
            }
            m.Part(new Color(0.92f, 0.64f, 0.12f), 0.3f).Extrude(knotShape, 0.095f, 0.028f, I);
        }
    }
}
