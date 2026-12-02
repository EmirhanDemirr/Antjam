using UnityEngine;

namespace Antjam.Wings
{
    /// <summary>Kiwi üzerindeki iki kanadın görseli: mesh üretimi, çırpma, katlama, titreşim.</summary>
    public class WingRig : MonoBehaviour
    {
        public Transform rightPivot;
        public Transform leftPivot;
        public Material wingMaterial;
        [Tooltip("Kanatların gövdeye göre hafif yukarı açısı (derece)")]
        public float dihedral = 6f;
        public float flapAmplitude = 55f;
        public float flapDuration = 0.35f;

        [Header("İnşa animasyonu (kanat takılınca)")]
        [Tooltip("Bir kanadın omuzdan uca kadar oluşma süresi (sn)")]
        public float buildDuration = 1.1f;
        [Tooltip("Sol kanat sağdan bu kadar sonra başlar (sn)")]
        public float buildStagger = 0.15f;
        [Tooltip("İnşa sırasında kanadın hafif titremesi (derece)")]
        public float buildWobble = 8f;

        [Header("Yerde / yürürken (Emir)")]
        [Tooltip("Kapalıysa kanatlar yerde de havadaki gibi açık durur (eski davranış)")]
        public bool groundAnimation = true;
        [Tooltip("Yerde kanatların geriye toplanması (derece)")]
        public float groundFold = 32f;
        [Tooltip("Yerde kanatların aşağı sarkması (derece)")]
        public float groundDroop = 14f;
        [Tooltip("Yerde kanat açıklığı (1 = tam)")]
        [Range(0.4f, 1f)] public float groundSpan = 0.85f;
        [Tooltip("Adımlarla kanatların inip kalkması (derece)")]
        public float walkBob = 7f;
        [Tooltip("Adımlarla kanatların öne-arkaya salınması (derece)")]
        public float walkSway = 4f;
        [Tooltip("Dururken nefes alır gibi hafif hareket (derece) ve hızı (Hz)")]
        public float idleBreath = 2.5f, idleBreathRate = 0.45f;

        float groundTarget, groundW, runTarget, runW, walkCadence = 10f, walkPhase;

        MeshFilter rightMf, leftMf;
        MeshRenderer rightMr, leftMr;
        Material instMat, instMatL; // sağ / sol: yazı sol kanatta aynalı basılır (Emir)
        Texture2D paintTexR, paintTexL;
        Mesh rightMesh, leftMesh;
        float flapTimer;
        bool broken;
        float buildTime = -1f; // < 0: animasyon yok

        public bool IsBuilding => buildTime >= 0f;

        public bool HasWings { get; private set; }

        void EnsureObjects()
        {
            if (rightMf != null) return;
            instMat = wingMaterial != null ? new Material(wingMaterial) : null;
            rightMf = CreateWingObject(rightPivot, "WingMesh_R", out rightMr);
            leftMf = CreateWingObject(leftPivot, "WingMesh_L", out leftMr);
            if (instMat != null)
            {
                instMatL = new Material(instMat);
                leftMr.sharedMaterial = instMatL;
            }
        }

        /// <summary>Boya/yazı dokusunu üretip iki kanadın malzemesine verir.</summary>
        void ApplyPaint(WingDesign design)
        {
            paintTexR = WingPaint.BuildTexture(design, false, paintTexR);
            paintTexL = WingPaint.BuildTexture(design, true, paintTexL);
            Setup(instMat, paintTexR);
            Setup(instMatL, paintTexL);

            void Setup(Material m, Texture2D tex)
            {
                if (m == null) return;
                m.color = Color.white; // renk dokuda (boyasız yerler malzeme rengi)
                if (m.HasProperty("_MainTex")) m.mainTexture = tex;
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", design.metal * 0.85f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f + design.metal * 0.55f);
                // Siyah-beyaz filtre opak geometriden sonra çalışır: kanat ondan sonra çizilirse boyalar renkli kalır
                m.renderQueue = WingPaint.KeepColorsInBW ? 3000 : -1;
            }
        }

        void OnDestroy()
        {
            if (paintTexR != null) Destroy(paintTexR);
            if (paintTexL != null) Destroy(paintTexL);
            if (instMat != null) Destroy(instMat);
            if (instMatL != null) Destroy(instMatL);
        }

        MeshFilter CreateWingObject(Transform parent, string name, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = instMat;
            return mf;
        }

        public void Build(WingDesign design)
        {
            EnsureObjects();
            if (design == null) { SetVisible(false); HasWings = false; return; }

            var poly = design.GetPolygon();
            if (rightMesh == null) rightMesh = new Mesh { name = "Wing_R" };
            if (leftMesh == null) leftMesh = new Mesh { name = "Wing_L" };
            WingMeshBuilder.Build(poly, false, 0.025f, rightMesh);
            WingMeshBuilder.Build(poly, true, 0.025f, leftMesh);
            rightMf.sharedMesh = rightMesh;
            leftMf.sharedMesh = leftMesh;

            ApplyPaint(design);
            broken = false;
            HasWings = true;
            SetVisible(true);
        }

        public void SetVisible(bool v)
        {
            if (rightMr != null) rightMr.enabled = v;
            if (leftMr != null) leftMr.enabled = v;
        }

        public void SetBroken(bool b)
        {
            broken = b;
            if (instMat != null && b) instMat.color *= 0.55f;
            if (instMatL != null && b) instMatL.color *= 0.55f;
        }

        public void TriggerFlap()
        {
            flapTimer = flapDuration;
            // Kuşun kendi kanatları da çırpsın (kemikli model): bir çırpış patlaması
            if (bodyLook == null) bodyLook = GetComponentInChildren<Core.KiwiLook>();
            if (bodyLook != null) bodyLook.Flap(0.5f);
        }
        Core.KiwiLook bodyLook;

        /// <summary>Kanatları omuzdan uca doğru, parça parça oluşuyormuş gibi büyütür.</summary>
        public void PlayBuildAnimation()
        {
            if (!HasWings) return;
            buildTime = 0f;
            ApplyBuild(rightMf, 0f);
            ApplyBuild(leftMf, 0f);
        }

        /// <param name="t">0..1 ilerleme</param>
        static void ApplyBuild(MeshFilter mf, float t)
        {
            if (mf == null) return;
            // Açıklık (omuzdan uca): hafif taşmayla yerine oturur
            float span = EaseOutBack(t);
            // Kalınlık ve kiriş biraz önden gelir: önce iskelet, sonra yüzey dolar gibi
            float chord = Mathf.SmoothStep(0.25f, 1f, Mathf.Clamp01(t * 1.4f));
            float thick = Mathf.SmoothStep(0.2f, 1f, Mathf.Clamp01(t * 1.8f));
            mf.transform.localScale = new Vector3(Mathf.Max(0.001f, span), thick, chord);
        }

        static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.4f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        /// <summary>İnşa animasyonunu ilerletir; titreşim açısını döndürür (sağ, sol).</summary>
        Vector2 TickBuild(float deltaTime)
        {
            if (buildTime < 0f) return Vector2.zero;
            buildTime += deltaTime;
            float d = Mathf.Max(0.05f, buildDuration);
            float tr = Mathf.Clamp01(buildTime / d);
            float tl = Mathf.Clamp01((buildTime - buildStagger) / d);
            ApplyBuild(rightMf, tr);
            ApplyBuild(leftMf, tl);

            // Oluşurken küçük "tak-tak" titremeleri, sona doğru söner
            float wr = Mathf.Sin(buildTime * 38f) * buildWobble * (1f - tr) * tr;
            float wl = Mathf.Sin(buildTime * 38f + 1.3f) * buildWobble * (1f - tl) * tl;

            if (tr >= 1f && tl >= 1f) buildTime = -1f;
            return new Vector2(wr, wl);
        }

        /// <param name="tuck01">Shift ile kanat katlama</param>
        /// <param name="turbulence">0..1 titreşim</param>
        /// <summary>
        /// Yerdeki hareketi bildirir (her kare, UpdatePose'dan önce). Modelden bağımsızdır: sadece kanat pivotlarını oynatır.
        /// </summary>
        /// <param name="onGround">Yerde ya da suda (kanatlar toplansın)</param>
        /// <param name="run01">Yürüme/koşma hızı 0..1</param>
        /// <param name="cadence">Adım hızı (rad/sn); gövde animasyonuyla aynı ritim</param>
        public void SetGroundMotion(bool onGround, float run01, float cadence)
        {
            groundTarget = onGround && groundAnimation ? 1f : 0f;
            runTarget = Mathf.Clamp01(run01);
            walkCadence = cadence;
        }

        public void UpdatePose(float tuck01, float turbulence, float deltaTime)
        {
            if (rightPivot == null || leftPivot == null) return;

            // Yerde: kanatlar hafif toplanıp sarkar, adımlarla inip kalkar, dururken nefes alır gibi oynar
            groundW = Mathf.MoveTowards(groundW, groundTarget, deltaTime * 3f);
            runW = Mathf.Lerp(runW, runTarget * groundTarget, 1f - Mathf.Exp(-6f * deltaTime));
            walkPhase += deltaTime * walkCadence * runW;
            float g = Mathf.SmoothStep(0f, 1f, groundW);
            float breath = Mathf.Sin(Time.time * idleBreathRate * Mathf.PI * 2f) * idleBreath * (1f - runW);
            float bobR = Mathf.Sin(walkPhase) * walkBob * runW;
            float bobL = Mathf.Sin(walkPhase + 0.5f) * walkBob * runW; // hafif gecikme: daha canlı
            float sway = Mathf.Cos(walkPhase) * walkSway * runW;
            float groundZR = g * (-groundDroop + bobR + breath);
            float groundZL = g * (-groundDroop + bobL + breath);
            float groundY = g * (groundFold + sway);

            Vector2 buildWob = TickBuild(deltaTime);
            float flap = 0f;
            if (flapTimer > 0f)
            {
                flapTimer -= deltaTime;
                float p = 1f - Mathf.Clamp01(flapTimer / flapDuration);
                flap = Mathf.Sin(p * Mathf.PI * 2f) * flapAmplitude;
            }
            float t = Time.time;
            float flutterR = (Mathf.PerlinNoise(t * 11f, 0.3f) - 0.5f) * 2f * turbulence * 10f;
            float flutterL = (Mathf.PerlinNoise(t * 11f, 7.1f) - 0.5f) * 2f * turbulence * 10f;
            // Kapama: kanat geriye süpürülür, gövdeye yatar ve katlanarak kısalır
            float fold = tuck01 * 82f;
            float flapMul = 1f - tuck01;

            float rz = (dihedral + flap + flutterR + buildWob.x + groundZR) * flapMul - tuck01 * 18f;
            float lz = (dihedral + flap + flutterL + buildWob.y + groundZL) * flapMul - tuck01 * 18f;
            if (broken) lz = -55f + flutterL * 2f;
            fold += groundY * flapMul;

            rightPivot.localRotation = Quaternion.Euler(0f, fold, rz);
            leftPivot.localRotation = Quaternion.Euler(0f, -fold, -lz);
            float span = Mathf.Lerp(1f, 0.45f, tuck01) * Mathf.Lerp(1f, groundSpan, g);
            rightPivot.localScale = new Vector3(span, 1f, 1f);
            leftPivot.localScale = new Vector3(span, 1f, 1f);
        }
    }
}
