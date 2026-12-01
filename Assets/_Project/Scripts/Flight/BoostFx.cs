using Antjam.Level;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Flight
{
    /// <summary>
    /// Space ile güç alınınca (kanat çırpma, zıplama, duvardan sekme, suda atılma) kiwinin itildiği
    /// tarafta bir hava patlaması gösterir: itkinin tam karşı yönüne genişleyen şok halkası ve
    /// geriye fışkıran hava çizgileri. Oyuncu gücün nereden geldiğini görür.
    /// Suda: halka yerine su sıçraması.
    /// Saydam olduğu için siyah-beyaz filtreden etkilenmez. Oyun açılınca kiwiye kendiliğinden eklenir.
    /// </summary>
    public class BoostFx : MonoBehaviour
    {
        public Color airColor = new Color(0.9f, 0.96f, 1f);
        public Color waterColor = new Color(0.6f, 0.85f, 1f);
        [Tooltip("Efektin kiwiden ne kadar uzakta (itkinin arkasında) doğacağı (m)")]
        public float offset = 0.45f;
        public float ringSize = 2.4f;
        public float ringDuration = 0.35f;

        KiwiController kiwi;
        static Material mat;
        static Texture2D ringTex, dotTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Install();

        static void Install()
        {
            var k = FindAnyObjectByType<KiwiController>();
            if (k != null && k.GetComponent<BoostFx>() == null) k.gameObject.AddComponent<BoostFx>();
        }

        void OnEnable()
        {
            kiwi = GetComponent<KiwiController>();
            if (kiwi != null) kiwi.Boosted += OnBoost;
        }

        void OnDisable()
        {
            if (kiwi != null) kiwi.Boosted -= OnBoost;
        }

        void OnBoost(Vector3 dir, float strength)
        {
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();
            strength = Mathf.Clamp(strength, 0.3f, 2f);
            bool water = kiwi.CurrentMode == KiwiController.Mode.Water || Lake.IsInWater(transform.position + Vector3.down * 0.3f);
            Vector3 at = transform.position - dir * offset;

            if (water) Splash(at, dir, strength);
            else
            {
                Ring(at, dir, strength, airColor);
                Jets(at, -dir, strength, airColor, 16, 0f);
            }
        }

        // ------------------------------------------------------------ Şok halkası
        void Ring(Vector3 at, Vector3 dir, float strength, Color c)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "BoostRing";
            Destroy(q.GetComponent<Collider>());
            q.transform.position = at;
            // Quad'ın yüzü itki yönüne baksın: halka, itkiye dik düzlemde açılır
            q.transform.rotation = Quaternion.LookRotation(dir);
            var mr = q.GetComponent<MeshRenderer>();
            var m = new Material(SharedMat()) { mainTexture = RingTexture() };
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var r = q.AddComponent<BoostRing>();
            r.Init(m, c, ringSize * Mathf.Lerp(0.7f, 1.2f, Mathf.InverseLerp(0.3f, 1.5f, strength)), ringDuration, -dir * 2.5f);
        }

        // ------------------------------------------------------------ Hava / su çizgileri
        void Jets(Vector3 at, Vector3 outDir, float strength, Color c, int count, float gravity)
        {
            var go = new GameObject("BoostJets");
            go.transform.position = at;
            go.transform.rotation = Quaternion.LookRotation(outDir);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f * strength, 14f * strength);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = c;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.15f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = new Material(SharedMat()) { mainTexture = DotTexture() };
            rend.renderMode = ParticleSystemRenderMode.Stretch; // hız yönünde uzayan çizgiler
            rend.velocityScale = 0.06f;
            rend.lengthScale = 2f;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Emit(Mathf.RoundToInt(count * Mathf.Lerp(0.7f, 1.3f, Mathf.InverseLerp(0.3f, 1.5f, strength))));
            ps.Play();
            Destroy(rend.sharedMaterial, 1.5f);
            Destroy(go, 1.5f);
        }

        void Splash(Vector3 at, Vector3 dir, float strength)
        {
            // Suda: kiwinin arkasından geriye ve yukarı su fışkırır
            Vector3 back = (-dir + Vector3.up * 0.6f).normalized;
            Vector3 surface = new Vector3(at.x, Mathf.Max(at.y, Lake.SurfaceY + 0.05f), at.z);
            Jets(surface, back, strength * 0.7f, waterColor, 26, 1.6f);
            Ring(surface, Vector3.up, strength * 0.8f, waterColor); // yüzeyde yayılan halka
        }

        // ------------------------------------------------------------ Kaynaklar
        static Material SharedMat()
        {
            if (mat == null) mat = new Material(Shader.Find("Sprites/Default")) { name = "BoostFx", hideFlags = HideFlags.DontSave };
            return mat;
        }

        static Texture2D RingTexture()
        {
            if (ringTex != null) return ringTex;
            ringTex = Make("BoostRing", 128, r =>
            {
                // İnce, yumuşak kenarlı halka; içi hafif dolu
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.11f, 2f));
                float inner = 0.18f * (1f - Mathf.SmoothStep(0f, 0.7f, r));
                return Mathf.Clamp01(ring + inner) * (1f - Mathf.SmoothStep(0.9f, 1f, r));
            });
            return ringTex;
        }

        static Texture2D DotTexture()
        {
            if (dotTex != null) return dotTex;
            dotTex = Make("BoostDot", 32, r => Mathf.Exp(-r * r * 4f) * (1f - Mathf.SmoothStep(0.7f, 1f, r)));
            return dotTex;
        }

        static Texture2D Make(string name, int size, System.Func<float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha(Mathf.Sqrt(dx * dx + dy * dy)));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }

}
