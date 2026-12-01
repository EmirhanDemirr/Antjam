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

        MeshFilter rightMf, leftMf;
        MeshRenderer rightMr, leftMr;
        Material instMat;
        Mesh rightMesh, leftMesh;
        float flapTimer;
        bool broken;

        public bool HasWings { get; private set; }

        void EnsureObjects()
        {
            if (rightMf != null) return;
            instMat = wingMaterial != null ? new Material(wingMaterial) : null;
            rightMf = CreateWingObject(rightPivot, "WingMesh_R", out rightMr);
            leftMf = CreateWingObject(leftPivot, "WingMesh_L", out leftMr);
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

            if (instMat != null)
            {
                instMat.color = design.BlendedColor();
                if (instMat.HasProperty("_Metallic")) instMat.SetFloat("_Metallic", design.metal * 0.85f);
                if (instMat.HasProperty("_Glossiness")) instMat.SetFloat("_Glossiness", 0.15f + design.metal * 0.55f);
            }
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
        }

        public void TriggerFlap() { flapTimer = flapDuration; }

        /// <param name="tuck01">Shift ile kanat katlama</param>
        /// <param name="turbulence">0..1 titreşim</param>
        public void UpdatePose(float tuck01, float turbulence, float deltaTime)
        {
            if (rightPivot == null || leftPivot == null) return;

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
            float fold = tuck01 * 70f;

            float rz = dihedral + flap + flutterR - tuck01 * 10f;
            float lz = dihedral + flap + flutterL - tuck01 * 10f;
            if (broken) lz = -55f + flutterL * 2f;

            rightPivot.localRotation = Quaternion.Euler(0f, fold, rz);
            leftPivot.localRotation = Quaternion.Euler(0f, -fold, -lz);
        }
    }
}
