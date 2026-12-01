using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Kiwinin karakter detayları (prototip): eğri uzun gaga, iri parlak gözler, uçuşta geriye uzanan bacaklar.
    /// KiwiVisual prefab'ına çalışma anında eklenir; sanatçı gerçek modeli yapınca bu sınıf kaldırılabilir.
    /// </summary>
    public class KiwiLook : MonoBehaviour
    {
        [Range(0f, 1f)] public float flying;
        [Tooltip("Koşma animasyonu şiddeti (0..1), KiwiController yazar")]
        [Range(0f, 1f)] public float run;
        public float runCadence = 10f;
        float runPhase;

        Transform legL, legR, footL, footR;
        Quaternion legLRest, legRRest, footLRest, footRRest;
        Vector3 legLPos, legRPos, footLPos, footRPos;

        static Material highlightMat;

        public static KiwiLook Apply(Transform visual)
        {
            if (visual == null) return null;
            var look = visual.GetComponent<KiwiLook>();
            if (look != null) return look;
            look = visual.gameObject.AddComponent<KiwiLook>();
            look.Build();
            return look;
        }

        void Build()
        {
            var t = transform;
            var beak = t.Find("Beak");
            var eyeL = t.Find("Eye_L");
            var head = t.Find("Head");
            Material beakMat = beak != null ? beak.GetComponent<Renderer>().sharedMaterial : null;
            Material eyeMat = eyeL != null ? eyeL.GetComponent<Renderer>().sharedMaterial : null;
            if (highlightMat == null)
            {
                highlightMat = new Material(Shader.Find("Standard")) { name = "EyeHighlight", color = Color.white };
                highlightMat.SetFloat("_Glossiness", 0.9f);
                highlightMat.EnableKeyword("_EMISSION");
                highlightMat.SetColor("_EmissionColor", Color.white * 0.6f);
            }

            // Eğri gaga: kafanın önünden başlayıp aşağı kıvrılan segmentler
            if (beak != null) beak.gameObject.SetActive(false);
            Vector3 start = new Vector3(0f, 0.17f, 0.46f);
            Vector3 dir = Quaternion.Euler(96f, 0f, 0f) * Vector3.up; // ileri, hafif aşağı
            const int segs = 5;
            for (int i = 0; i < segs; i++)
            {
                float len = 0.1f;
                float thick = Mathf.Lerp(0.05f, 0.022f, i / (float)(segs - 1));
                Vector3 mid = start + dir * len * 0.5f;
                Part(PrimitiveType.Cylinder, "BeakCurve_" + i, mid, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(thick, len * 0.55f, thick), beakMat);
                start += dir * len;
                dir = Quaternion.Euler(9f, 0f, 0f) * dir; // her segmentte biraz daha aşağı
            }

            // İri gözler + parlama
            foreach (var side in new[] { -1f, 1f })
            {
                var old = t.Find(side < 0 ? "Eye_L" : "Eye_R");
                if (old != null) old.gameObject.SetActive(false);
                Vector3 c = new Vector3(side * 0.075f, 0.25f, 0.455f);
                Quaternion face = Quaternion.LookRotation(new Vector3(side * 0.45f, 0.05f, 1f));
                Part(PrimitiveType.Sphere, side < 0 ? "BigEye_L" : "BigEye_R", c, face, new Vector3(0.075f, 0.1f, 0.04f), eyeMat);
                Part(PrimitiveType.Sphere, side < 0 ? "EyeShine_L" : "EyeShine_R", c + face * new Vector3(0.012f, 0.025f, 0.02f), face, new Vector3(0.018f, 0.032f, 0.01f), highlightMat);
            }
            if (head != null) head.localScale = Vector3.one * 0.33f;

            legL = t.Find("Leg_L"); legR = t.Find("Leg_R"); footL = t.Find("Foot_L"); footR = t.Find("Foot_R");
            Remember(legL, ref legLRest, ref legLPos); Remember(legR, ref legRRest, ref legRPos);
            Remember(footL, ref footLRest, ref footLPos); Remember(footR, ref footRRest, ref footRPos);
        }

        static void Remember(Transform tr, ref Quaternion rot, ref Vector3 pos)
        {
            if (tr == null) return;
            rot = tr.localRotation;
            pos = tr.localPosition;
        }

        void Part(PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void LateUpdate()
        {
            // Uçarken bacaklar geriye uzanır (gövdenin arkasında yatay)
            // Koşu: bacaklar zıt fazda ileri-geri savrulur
            runPhase += Time.deltaTime * runCadence * (run > 0.01f ? 1f : 0f);
            float swing = Mathf.Sin(runPhase) * 45f * run;
            Pose(legL, legLRest, legLPos, new Vector3(-0.1f, -0.2f, -0.33f), swing);
            Pose(legR, legRRest, legRPos, new Vector3(0.1f, -0.2f, -0.33f), -swing);
            Pose(footL, footLRest, footLPos, new Vector3(-0.1f, -0.2f, -0.47f), swing);
            Pose(footR, footRRest, footRPos, new Vector3(0.1f, -0.2f, -0.47f), -swing);
        }

        void Pose(Transform tr, Quaternion restRot, Vector3 restPos, Vector3 flyPos, float swingDeg)
        {
            if (tr == null) return;
            // Kalçadan (bacağın üstünden) dönen salınım
            Vector3 hip = new Vector3(restPos.x, -0.18f, 0.02f);
            Quaternion s = Quaternion.Euler(swingDeg, 0f, 0f);
            Vector3 swungPos = hip + s * (restPos - hip);
            tr.localPosition = Vector3.Lerp(swungPos, flyPos, flying);
            tr.localRotation = Quaternion.Slerp(s * restRot, restRot * Quaternion.Euler(-80f, 0f, 0f), flying);
        }
    }
}
