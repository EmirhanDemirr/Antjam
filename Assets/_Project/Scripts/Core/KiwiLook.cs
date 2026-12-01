using UnityEngine;

namespace Antjam.Core
{
    /// <summary>Animates the legs and feet of the authored kiwi model.</summary>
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

        void LateUpdate()
        {
            // Uçarken bacaklar geriye uzanır (gövdenin arkasında yatay)
            // Koşu: bacaklar zıt fazda ileri-geri savrulur
            runPhase += Time.deltaTime * runCadence * (run > 0.01f ? 1f : 0f);
            float swing = Mathf.Sin(runPhase) * 45f * run;
            Pose(legL, legLRest, legLPos, swing);
            Pose(legR, legRRest, legRPos, -swing);
            Pose(footL, footLRest, footLPos, swing);
            Pose(footR, footRRest, footRPos, -swing);
        }

        void Pose(Transform tr, Quaternion restRot, Vector3 restPos, float swingDeg)
        {
            if (tr == null) return;
            // Kalçadan (bacağın üstünden) dönen salınım
            Vector3 hip = new Vector3(restPos.x, -0.18f, 0.02f);
            Quaternion rotation = Quaternion.Euler(Mathf.Lerp(swingDeg, 80f, flying), 0f, 0f);
            tr.localPosition = hip + rotation * (restPos - hip);
            tr.localRotation = rotation * restRot;
        }
    }
}
