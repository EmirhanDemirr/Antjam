using UnityEngine;

namespace Antjam.Core
{
    /// <summary>
    /// Kiwi modelinin prosedÃ¼rel animasyonu (koÅŸu, uÃ§uÅŸ pozu, kanat Ã§Ä±rpma, kafa sallanmasÄ±).
    /// Ä°ki mod:
    ///  - Kemikli (Birdie): "Birdie/Armature" altÄ±nda Bone_* kemikleri varsa onlarÄ± dÃ¶ndÃ¼rÃ¼r (SkinnedMesh).
    ///  - Eski parÃ§a model: doÄŸrudan Ã§ocuk Leg_L/Leg_R/Foot_L/Foot_R parÃ§alarÄ±nÄ± kalÃ§adan dÃ¶ndÃ¼rÃ¼r.
    /// KiwiController / KiwiNPC flying ve run deÄŸerlerini yazar.
    /// </summary>
    public class KiwiLook : MonoBehaviour
    {
        [Range(0f, 1f)] public float flying;
        [Tooltip("KoÅŸma animasyonu ÅŸiddeti (0..1), KiwiController yazar")]
        [Range(0f, 1f)] public float run;
        public float runCadence = 10f;
        float runPhase, idlePhase;

        [Header("Kanat Ã§Ä±rpma / sÃ¼zÃ¼lme")]
        [Tooltip("Bacaklar animasyonlansÄ±n mÄ± (kapalÄ±ysa sahnedeki/elle verilen bacak pozu korunur)")]
        public bool animateLegs = true;
        [Tooltip("UÃ§arken kendiliÄŸinden Ã§Ä±rp-sÃ¼zÃ¼l dÃ¶ngÃ¼sÃ¼ (NPC'ler, menÃ¼). KapalÄ±ysa sadece Flap() Ã§aÄŸrÄ±lÄ±nca Ã§Ä±rpar (oyuncu: Space).")]
        public bool autoFlapCycle = true;
        [Tooltip("Saniyedeki kanat Ã§Ä±rpÄ±ÅŸÄ±")]
        public float flapRate = 3.4f;
        [Tooltip("Ã‡Ä±rpÄ±ÅŸ genliÄŸi (derece)")]
        public float flapAngle = 50f;
        [Tooltip("DÃ¶ngÃ¼: kaÃ§ saniye Ã§Ä±rpar / kaÃ§ saniye sÃ¼zÃ¼lÃ¼r")]
        public Vector2 flapBurst = new Vector2(1.0f, 1.6f), glideTime = new Vector2(2.2f, 3.6f);

        float flapTimer, flapAmount, flapPhase, cycleWait = 0.5f;
        /// <summary>KanadÄ±n aÅŸaÄŸÄ± vuruÅŸunda 0..1 (gÃ¶vde kaldÄ±rma efekti iÃ§in). SÃ¼zÃ¼lÃ¼rken 0.</summary>
        public float Lift { get; private set; }
        /// <summary>0 = tamamen sÃ¼zÃ¼lÃ¼yor, 1 = tam Ã§Ä±rpÄ±yor</summary>
        public float FlapAmount => flapAmount;

        /// <summary>Bir Ã§Ä±rpÄ±ÅŸ patlamasÄ± baÅŸlat (oyuncunun Space'i, sekme vb.)</summary>
        public void Flap(float seconds = 0.45f)
        {
            flapTimer = Mathf.Max(flapTimer, seconds);
            if (flapAmount < 0.2f) flapPhase = 0f; // yukarÄ±dan baÅŸla: ilk vuruÅŸ aÅŸaÄŸÄ±
        }

        // --- eski parÃ§a model
        Transform legL, legR, footL, footR;
        Quaternion legLRest, legRRest, footLRest, footRRest;
        Vector3 legLPos, legRPos, footLPos, footRPos;

        // --- kemikli model
        bool boneMode;
        Transform bLegL, bLegR, bShinL, bShinR, bFootL, bFootR, bWingL, bWingR, bHead, bSpine;
        Quaternion rLegL, rLegR, rShinL, rShinR, rFootL, rFootR, rWingL, rWingR, rHead, rSpine;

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
            var model = t.Find("Birdie");
            var arm = model != null ? Deep(model, "Armature") : null;
            if (arm != null)
            {
                boneMode = true;
                modelRoot = model;
                bLegL = Deep(arm, "Bone_Leg_L"); bLegR = Deep(arm, "Bone_Leg_R");
                bShinL = Deep(arm, "Bone_Shin_L"); bShinR = Deep(arm, "Bone_Shin_R");
                bFootL = Deep(arm, "Bone_Foot_L"); bFootR = Deep(arm, "Bone_Foot_R");
                bWingL = Deep(arm, "Bone_Wing_L"); bWingR = Deep(arm, "Bone_Wing_R");
                bHead = Deep(arm, "Bone_Head"); bSpine = Deep(arm, "Bone_Spine");
                bNeck = Deep(arm, "Bone_Neck");
                // Gaga ucu: Maya'da eklenen Bone_HeadTop2 (yoksa kafa Ã¶nÃ¼)
                bBeakTip = Deep(arm, "Bone_HeadTop2");
                Rest(bLegL, ref rLegL); Rest(bLegR, ref rLegR); Rest(bShinL, ref rShinL); Rest(bShinR, ref rShinR);
                Rest(bFootL, ref rFootL); Rest(bFootR, ref rFootR); Rest(bWingL, ref rWingL); Rest(bWingR, ref rWingR);
                Rest(bHead, ref rHead); Rest(bSpine, ref rSpine);
                // Kanat hangi tarafta? (Maya'dan gelen FBX'te L/R aynalanmÄ±ÅŸ olabilir) KaldÄ±rma yÃ¶nÃ¼ buna gÃ¶re
                if (bWingL != null) sideL = model.InverseTransformPoint(bWingL.position).x < 0f ? -1f : 1f;
                if (bWingR != null) sideR = model.InverseTransformPoint(bWingR.position).x < 0f ? -1f : 1f;
                idlePhase = Random.Range(0f, 10f);
                return;
            }
            legL = t.Find("Leg_L"); legR = t.Find("Leg_R"); footL = t.Find("Foot_L"); footR = t.Find("Foot_R");
            Remember(legL, ref legLRest, ref legLPos); Remember(legR, ref legRRest, ref legRPos);
            Remember(footL, ref footLRest, ref footLPos); Remember(footR, ref footRRest, ref footRPos);
        }

        static Transform Deep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = Deep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        Transform modelRoot;
        float sideL = -1f, sideR = 1f;
        // Her kemiÄŸin dinlenme yÃ¶nÃ¼ model uzayÄ±nda: dÃ¶ndÃ¼rmeler model eksenlerinde (saÄŸ/ileri) yapÄ±lÄ±r,
        // bÃ¶ylece Maya'da eklem yÃ¶nleri (joint orient) nasÄ±l ayarlanmÄ±ÅŸ olursa olsun animasyon doÄŸru eksende dÃ¶ner.
        readonly System.Collections.Generic.Dictionary<Transform, Quaternion> basis = new System.Collections.Generic.Dictionary<Transform, Quaternion>();

        void Rest(Transform tr, ref Quaternion rot)
        {
            if (tr == null) return;
            rot = tr.localRotation;
            basis[tr] = Quaternion.Inverse(modelRoot != null ? modelRoot.rotation : transform.rotation) * tr.rotation;
        }

        /// <summary>KemiÄŸi dinlenme pozundan, model uzayÄ±ndaki q kadar dÃ¶ndÃ¼rÃ¼r.</summary>
        void Apply(Transform tr, Quaternion rest, Quaternion q)
        {
            if (tr == null) return;
            var b = basis.TryGetValue(tr, out var v) ? v : Quaternion.identity;
            tr.localRotation = rest * (Quaternion.Inverse(b) * q * b);
        }

        static void Remember(Transform tr, ref Quaternion rot, ref Vector3 pos)
        {
            if (tr == null) return;
            rot = tr.localRotation;
            pos = tr.localPosition;
        }

        // Optimizasyon (görünürlük / uzaklık)
        const float FarLod = 35f;
        SkinnedMeshRenderer skin;
        float stepDt;
        int lodSalt;
        void Awake() { lodSalt = Random.Range(0, 2); }

        void LateUpdate()
        {
            runPhase += Time.deltaTime * runCadence * (run > 0.01f ? 1f : 0f);
            if (boneMode)
            {
                // Optimizasyon: ekranda görünmüyorsa kemik hesaplama yok; uzaktaysa iki karede bir (geçen süre biriktirilir)
                stepDt += Time.deltaTime;
                if (skin == null) skin = GetComponentInChildren<SkinnedMeshRenderer>();
                if (skin != null && !skin.isVisible && lookWeight <= 0f) return;
                var cam = Camera.main;
                if (cam != null && ((Time.frameCount + lodSalt) & 1) == 1
                    && (cam.transform.position - transform.position).sqrMagnitude > FarLod * FarLod) return;
                AnimateBones();
                stepDt = 0f;
                return;
            }

            // Eski model: uÃ§arken bacaklar geriye uzanÄ±r, koÅŸuda zÄ±t fazda savrulur
            float swing = Mathf.Sin(runPhase) * 45f * run;
            Pose(legL, legLRest, legLPos, swing);
            Pose(legR, legRRest, legRPos, -swing);
            Pose(footL, footLRest, footLPos, swing);
            Pose(footR, footRRest, footRPos, -swing);
        }

        void AnimateBones()
        {
            stepDt = Mathf.Min(stepDt, 0.1f); // uzun süre görünmeyip geri gelince zıplamasın
            idlePhase += stepDt;
            float s = Mathf.Sin(runPhase);
            float swing = s * 38f * run;
            float fly = flying;

            // Bacaklar: koÅŸuda ileri-geri (+x = geriye), uÃ§arken geriye toplanÄ±r; dizler geri giderken bÃ¼kÃ¼lÃ¼r
            if (animateLegs)
            {
                Rot(bLegL, rLegL, Mathf.Lerp(swing, 70f, fly));
                Rot(bLegR, rLegR, Mathf.Lerp(-swing, 70f, fly));
                Rot(bShinL, rShinL, Mathf.Lerp(Mathf.Max(0f, -s) * 40f * run, 25f, fly));
                Rot(bShinR, rShinR, Mathf.Lerp(Mathf.Max(0f, s) * 40f * run, 25f, fly));
                Rot(bFootL, rFootL, Mathf.Lerp(-swing * 0.5f, 40f, fly));
                Rot(bFootR, rFootR, Mathf.Lerp(swing * 0.5f, 40f, fly));
            }

            // --- Ã‡Ä±rp / sÃ¼zÃ¼l
            float dt = stepDt;
            if (autoFlapCycle && fly > 0.5f)
            {
                cycleWait -= dt;
                if (cycleWait <= 0f)
                {
                    float burst = Random.Range(flapBurst.x, flapBurst.y);
                    Flap(burst);
                    cycleWait = burst + Random.Range(glideTime.x, glideTime.y);
                }
            }
            flapTimer -= dt;
            // Patlama bitince bir sonraki yukarÄ± noktada dur: kanatlar yarÄ±m vuruÅŸta donmasÄ±n
            bool wantFlap = flapTimer > 0f || (flapAmount > 0.05f && Mathf.Cos(flapPhase) < 0.7f && flapTimer > -0.4f);
            flapAmount = Mathf.MoveTowards(flapAmount, wantFlap ? 1f : 0f, dt * (wantFlap ? 6f : 2.5f));
            flapPhase += dt * flapRate * Mathf.PI * 2f * Mathf.Lerp(0.5f, 1f, flapAmount);
            float stroke = Mathf.Cos(flapPhase);                 // +1 yukarÄ±da, -1 aÅŸaÄŸÄ±da
            Lift = Mathf.Max(0f, Mathf.Sin(flapPhase)) * flapAmount * fly; // aÅŸaÄŸÄ± vuruÅŸ sÄ±rasÄ±nda
            float glide = (1f - flapAmount) * fly;

            // Kanatlar: yerde gÃ¶vdeye yakÄ±n, hafif nefes; koÅŸarken Ã§Ä±rpÄ±nÄ±r;
            // uÃ§arken aÃ§Ä±k sÃ¼zÃ¼lÃ¼r (hafif titreme, rÃ¼zgÃ¢rda sallanma), Ã§Ä±rparken bÃ¼yÃ¼k yukarÄ±-aÅŸaÄŸÄ± vuruÅŸ
            float breathe = Mathf.Sin(idlePhase * 2.1f) * 3f * (1f - fly);
            float runFlap = Mathf.Sin(runPhase * 2f) * 14f * run;
            float flyFlap = stroke * flapAngle * flapAmount * fly
                          + (Mathf.Sin(idlePhase * 9f) * 1.5f + Mathf.Sin(idlePhase * 1.7f) * 4f) * glide;
            float spread = 45f * fly + 6f * glide; // sÃ¼zÃ¼lÃ¼rken hafif V (dihedral)
            // -x taraftaki kanat negatif, +x taraftaki pozitif z dÃ¶nÃ¼ÅŸÃ¼yle kalkar
            WingRot(bWingL, rWingL, sideL * (spread + breathe + runFlap + flyFlap));
            WingRot(bWingR, rWingR, sideR * (spread + breathe + runFlap + flyFlap));

            // GÃ¶vde/kafa: koÅŸuda sallanÄ±r, uÃ§arken kafa ileri uzanÄ±r
            Apply(bSpine, rSpine, Quaternion.Euler(Mathf.Sin(runPhase * 2f) * 3f * run, 0f, Mathf.Sin(runPhase) * 4f * run));
            float idleLook = 1f - lookWeightNow; // hedefe bakarken boÅŸ boÅŸ etrafa bakma azalÄ±r
            Apply(bHead, rHead, Quaternion.Euler(Mathf.Sin(runPhase * 2f) * 6f * run - 12f * fly * idleLook + Mathf.Sin(idlePhase * 1.3f) * 2f, Mathf.Sin(idlePhase * 0.7f) * 6f * (1f - run) * idleLook, 0f));
            AimHead(dt);
        }

        // ------------------------------------------------ Gagayla hedefe bakma (menÃ¼de fare imleci)
        [Header("Hedefe bakma")]
        [Tooltip("Gaga ucunun dÃ¶neceÄŸi dÃ¼nya noktasÄ±. LookWeight > 0 iken kullanÄ±lÄ±r.")]
        public Vector3 lookTarget;
        [Range(0f, 1f)] public float lookWeight;
        [Tooltip("KafanÄ±n dinlenme pozundan en fazla dÃ¶nÃ¼ÅŸÃ¼ (derece)")]
        public float lookMaxAngle = 20f;
        public float lookSpeed = 10f;
        Transform bNeck, bBeakTip;
        float lookWeightNow;
        Quaternion aimNow = Quaternion.identity;

        void AimHead(float dt)
        {
            lookWeightNow = Mathf.MoveTowards(lookWeightNow, lookWeight, dt * 3f);
            Quaternion want = Quaternion.identity;
            if (bHead != null && lookWeightNow > 0.001f)
            {
                Vector3 pivot = bHead.position;
                Vector3 beakDir = bBeakTip != null ? bBeakTip.position - pivot
                                                   : (modelRoot != null ? modelRoot.forward : transform.forward);
                Vector3 toTarget = lookTarget - pivot;
                if (beakDir.sqrMagnitude > 1e-6f && toTarget.sqrMagnitude > 1e-6f)
                {
                    var full = Quaternion.FromToRotation(beakDir, toTarget);
                    float ang = Quaternion.Angle(Quaternion.identity, full);
                    if (ang > lookMaxAngle) full = Quaternion.Slerp(Quaternion.identity, full, lookMaxAngle / ang);
                    want = Quaternion.Slerp(Quaternion.identity, full, lookWeightNow);
                }
            }
            aimNow = Quaternion.Slerp(aimNow, want, 1f - Mathf.Exp(-lookSpeed * dt));
            if (bHead == null) return;
            // Boyun %50, kafa kalanÄ±: dÃ¶nÃ¼ÅŸ iki eklem arasÄ±nda paylaÅŸÄ±lsÄ±n, deri tek yerde bÃ¼kÃ¼lmesin
            if (bNeck != null)
            {
                var neckPart = Quaternion.Slerp(Quaternion.identity, aimNow, 0.5f);
                bNeck.rotation = neckPart * bNeck.rotation;
                var rest = Quaternion.Inverse(neckPart) * aimNow;
                bHead.rotation = rest * bHead.rotation;
            }
            else bHead.rotation = aimNow * bHead.rotation;
        }

        void Rot(Transform tr, Quaternion rest, float pitch) => Apply(tr, rest, Quaternion.Euler(pitch, 0f, 0f));

        void WingRot(Transform tr, Quaternion rest, float roll) => Apply(tr, rest, Quaternion.Euler(0f, 0f, roll));

        void Pose(Transform tr, Quaternion restRot, Vector3 restPos, float swingDeg)
        {
            if (tr == null) return;
            // KalÃ§adan (bacaÄŸÄ±n Ã¼stÃ¼nden) dÃ¶nen salÄ±nÄ±m
            Vector3 hip = new Vector3(restPos.x, -0.18f, 0.02f);
            Quaternion rotation = Quaternion.Euler(Mathf.Lerp(swingDeg, 80f, flying), 0f, 0f);
            tr.localPosition = hip + rotation * (restPos - hip);
            tr.localRotation = rotation * restRot;
        }
    }
}
