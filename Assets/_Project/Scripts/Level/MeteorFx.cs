using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Meteor / alev topu efekti: parlayan çekirdek, alevli kuyruk, duman izi ve turuncu ışık.
    /// Bağlandığı obje hareket ettikçe kuyruk arkasında kalır.
    /// Intensity (0..1) tüm efektin görünürlüğünü belirler; 0'dan 1'e çıkarılarak yavaşça tutuşturulabilir.
    /// Efekt saydam olduğu için StylePostFX'in siyah-beyaz filtresinden etkilenmez, renkli görünür.
    /// </summary>
    public class MeteorFx : MonoBehaviour
    {
        [Range(0f, 1f)] public float intensity = 1f;
        [Tooltip("Efektin genel boyutu")]
        public float scale = 1f;
        [Tooltip("Efektin gücü: alev/duman opaklığı, ışık, kuyruk kalınlığı ve uzunluğu (1 = eski hali)")]
        public float strength = 1.5f;

        [Header("Renkler")]
        public Color coreColor = new Color(1f, 0.92f, 0.55f);
        public Color flameColor = new Color(1f, 0.5f, 0.08f);
        public Color tailColor = new Color(0.75f, 0.12f, 0.03f);
        public Color smokeColor = new Color(0.35f, 0.35f, 0.35f);

        [Header("Işık")]
        public float lightIntensity = 2.5f;
        public float lightRange = 10f;

        Transform root, glowT;
        TrailRenderer fire, smoke;
        Material fireMat, smokeMat, glowMat;
        Light glowLight;
        Vector3 lastPos;
        bool built;
        float noiseSeed;

        static Texture2D softTex, stripTex;

        /// <summary>İz için: sadece enine yumuşak (kenarları sönük), boyuna düz.</summary>
        static Texture2D StripTexture()
        {
            if (stripTex != null) return stripTex;
            const int w = 4, h = 64;
            stripTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "MeteorStrip",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h * 2f - 1f;
                float a = Mathf.Exp(-v * v * 3.5f) * (1f - Mathf.SmoothStep(0.7f, 1f, Mathf.Abs(v)));
                for (int x = 0; x < w; x++) px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            stripTex.SetPixels(px);
            stripTex.Apply();
            return stripTex;
        }

        /// <summary>Bir objeye meteor efekti ekler (kendi alt objesi olarak).</summary>
        public static MeteorFx Attach(Transform target, float intensity, float scale = 1f)
        {
            var go = new GameObject("MeteorFx");
            go.transform.SetParent(target, false);
            var fx = go.AddComponent<MeteorFx>();
            fx.intensity = intensity;
            fx.scale = scale;
            return fx;
        }

        void Start() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            noiseSeed = Random.value * 100f;
            root = transform;
            lastPos = root.position;
            var shader = Shader.Find("Sprites/Default"); // build'e her zaman dahil

            // Alevli kuyruk: sıcak beyaz-sarı baş, turuncu gövde, koyu kırmızı uç
            fireMat = new Material(shader) { name = "MeteorFire", mainTexture = StripTexture() };
            fire = CreateTrail("FireTail", fireMat, 0.7f);
            fire.numCapVertices = 4;

            // Duman izi: alevden daha uzun ve geniş, gri (dünyanın siyah-beyazına uyar)
            smokeMat = new Material(shader) { name = "MeteorSmoke", mainTexture = StripTexture() };
            smoke = CreateTrail("SmokeTail", smokeMat, 1.6f);

            // Parlayan çekirdek (kameraya dönük hale)
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "MeteorGlow";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            glowT = q.transform;
            glowMat = new Material(shader) { name = "MeteorGlow", mainTexture = SoftTexture() };
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = glowMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            glowLight = root.gameObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.shadows = LightShadows.None;
            glowLight.renderMode = LightRenderMode.ForcePixel;

            Apply();
        }

        TrailRenderer CreateTrail(string name, Material m, float time)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = m;
            tr.time = time;
            tr.minVertexDistance = 0.25f;
            tr.alignment = LineAlignment.View;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.8f), new Keyframe(1f, 0f));
            return tr;
        }

        /// <summary>Işınlanma vb. sonrası eski konumdan uzun çizgi çekilmesin.</summary>
        public void ClearTrails()
        {
            if (fire != null) fire.Clear();
            if (smoke != null) smoke.Clear();
        }

        void LateUpdate()
        {
            if (!built) return;

            if ((root.position - lastPos).sqrMagnitude > 30f * 30f) ClearTrails();
            lastPos = root.position;

            // Alevin titremesi
            float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 9f, noiseSeed);
            Apply(flicker);

            var cam = Camera.main;
            if (cam != null && glowT != null)
                glowT.rotation = Quaternion.LookRotation(glowT.position - cam.transform.position, cam.transform.up);
        }

        void Apply(float flicker = 1f)
        {
            float k = Mathf.Clamp01(intensity);
            bool on = k > 0.01f;
            float s = Mathf.Max(0f, strength);
            float size = Mathf.Lerp(1f, s, 0.5f); // güç 1,5 → boyut 1,25

            fire.emitting = on;
            fire.time = 0.7f * size;
            fire.widthMultiplier = 1.3f * scale * size * Mathf.Lerp(0.4f, 1f, k);
            fire.colorGradient = Gradient3(coreColor, flameColor, tailColor, 0.95f * s * k * flicker);

            smoke.emitting = on;
            smoke.time = 1.6f * size;
            smoke.widthMultiplier = 2.2f * scale * size * Mathf.Lerp(0.4f, 1f, k);
            var sg = new Gradient();
            sg.SetKeys(
                new[] { new GradientColorKey(smokeColor, 0f), new GradientColorKey(smokeColor * 0.6f, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(Mathf.Clamp01(0.35f * s * k), 0.25f), new GradientAlphaKey(0f, 1f) });
            smoke.colorGradient = sg;

            glowT.localScale = Vector3.one * 3.2f * scale * size * Mathf.Lerp(0.6f, 1f, k) * flicker;
            var gc = Color.Lerp(flameColor, coreColor, 0.45f);
            gc.a = Mathf.Clamp01(0.85f * s * k);
            glowMat.color = gc;
            glowT.gameObject.SetActive(on);

            glowLight.enabled = on;
            glowLight.color = flameColor;
            glowLight.range = lightRange * scale * size;
            glowLight.intensity = lightIntensity * s * k * flicker;
        }

        static Gradient Gradient3(Color a, Color b, Color c, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.3f), new GradientColorKey(c, 0.75f) },
                new[] { new GradientAlphaKey(Mathf.Clamp01(alpha), 0f), new GradientAlphaKey(Mathf.Clamp01(alpha * 0.8f), 0.35f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        void OnDestroy()
        {
            if (fireMat != null) Destroy(fireMat);
            if (smokeMat != null) Destroy(smokeMat);
            if (glowMat != null) Destroy(glowMat);
        }

        static Texture2D SoftTexture()
        {
            if (softTex != null) return softTex;
            const int size = 64;
            softTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "MeteorSoft",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Exp(-r * r * 4f) * (1f - Mathf.SmoothStep(0.6f, 1f, r));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            softTex.SetPixels(px);
            softTex.Apply();
            return softTex;
        }
    }
}
