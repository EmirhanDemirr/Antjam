using System;
using Antjam.Level;
using Antjam.Wind;
using Antjam.Wings;
using UnityEngine;

namespace Antjam.Flight
{
    /// <summary>
    /// Kiwi'nin tüm hareketi: yerde yürüme, suda yüzme, havada parametrik aerodinamik uçuş.
    /// Lift/Drag = 0.5 * rho * V² * S * C, V = oyuncu hızı - rüzgâr (bağıl hava hızı).
    /// Yönelim (pitch/roll/yaw) arcade olarak inputtan gelir, kuvvetler fiziksel hesaplanır.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class KiwiController : MonoBehaviour
    {
        public enum Mode { Ground, Water, Air, Scripted, Frozen }

        [Header("Referanslar")]
        public WingRig wingRig;

        [Header("Gövde")]
        public float bodyMass = 2.2f;
        [Tooltip("Gövdenin Cd*A değeri (m²)")]
        public float bodyDragArea = 0.05f;

        [Header("Yürüme / yüzme")]
        public float walkSpeed = 3.4f;
        public float turnSpeed = 170f;
        public float jumpSpeed = 4.5f;
        public float swimSpeed = 2.2f;
        public float landingMaxSpeed = 8f;

        [Header("Uçuş kontrolü (arcade)")]
        public float pitchRate = 80f;
        public float maxPitchUp = 55f;
        public float maxPitchDown = 75f;
        public float maxRoll = 55f;
        public float rollRate = 150f;
        [Tooltip("Yatışın ürettiği dönüş hızı (derece/sn)")]
        public float yawFromBank = 75f;
        [Tooltip("Burnun hava akışına kendiliğinden hizalanma hızı")]
        public float autoTrimRate = 18f;
        public float stallAngle = 16f;
        public float maxSpeed = 45f;
        [Tooltip("Yanal kaymayı sönümleyen salma etkisi (1/sn)")]
        public float sideslipDamping = 2f;

        [Header("Oyun dengesi çarpanları")]
        public float liftMultiplier = 1f;
        public float dragMultiplier = 1f;

        [Header("Kanat çırpma")]
        public int maxFlaps = 3;
        public float flapRechargePerSecond = 0.12f;
        public float flapCooldown = 0.35f;

        [Header("Hasar")]
        public float impactDamageThreshold = 9f;
        public float impactDamagePerMs = 9f;
        public float turbulenceWear = 4f;

        // ---------------- Durum (HUD, ses, kamera okur) ----------------
        public Mode CurrentMode { get; private set; } = Mode.Ground;
        public bool InputEnabled { get; set; } = true;

        /// <summary>Klavye yerine dışarıdan input (otopilot, test, AI rakip, tutorial demo).</summary>
        public bool UseExternalInput { get; set; }
        /// <summary>x: A/D (roll / dönüş), y: W/S (+1 = W)</summary>
        public Vector2 ExternalMove { get; set; }
        public bool ExternalTuck { get; set; }
        public void ExternalFlap() { flapQueued = true; jumpQueued = true; }
        public WingDesign Design { get; private set; }
        public WingStats Stats { get; private set; }
        public bool HasWings => Design != null && !WingsBroken;
        public bool WingsBroken { get; private set; }
        public float WingHP { get; private set; }
        public float Flaps { get; private set; }
        public Vector3 Wind { get; private set; }
        public Vector3 RelativeAir { get; private set; }
        public float Airspeed { get; private set; }
        public float AngleOfAttack { get; private set; }
        public float Turbulence { get; private set; }
        public bool Stalled { get; private set; }
        public float Tuck { get; private set; }
        public float Roll => roll;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Vector3 Velocity => rb.linearVelocity;
        public Rigidbody Body => rb;

        public event Action<float> HardImpact;  // çarpma hızı
        public event Action Splashed;
        public event Action WingsBrokeEvent;

        Rigidbody rb;
        float yaw, pitch, roll;
        float airLockout;    // zıpladıktan hemen sonra yere basma kontrolünü atla
        float flapCooldownTimer;
        bool flapQueued, jumpQueued;
        bool grounded;
        Vector3 groundNormal = Vector3.up;
        bool wasInWater;
        Quaternion scriptedRotation = Quaternion.identity;
        Vector2 moveInput;
        float pitchInput, rollInput;
        const int GroundMask = ~(1 << 2); // Ignore Raycast hariç

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.mass = bodyMass;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            yaw = transform.eulerAngles.y;

            var col = GetComponent<Collider>();
            if (col != null) col.material = new PhysicsMaterial("Kiwi") { dynamicFriction = 0.2f, staticFriction = 0.2f, bounciness = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
        }

        // ---------------- Dışarıdan kullanılanlar ----------------
        public void EquipWings(WingDesign design)
        {
            Design = design;
            WingsBroken = false;
            if (design != null)
            {
                Stats = design.Compute(bodyMass);
                WingHP = Stats.maxHP;
                rb.mass = Stats.totalMass;
            }
            else rb.mass = bodyMass;
            Flaps = maxFlaps;
            if (wingRig != null) wingRig.Build(design);
        }

        /// <summary>Tasarım ekranında canlı önizleme: sadece görsel.</summary>
        public void PreviewWings(WingDesign design)
        {
            if (wingRig != null) wingRig.Build(design);
        }

        public void RepairWings()
        {
            if (Design == null) return;
            WingsBroken = false;
            WingHP = Stats.maxHP;
            if (wingRig != null) wingRig.Build(Design);
        }

        public void Teleport(Vector3 pos, float newYaw)
        {
            rb.position = pos;
            transform.position = pos;
            if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
            yaw = newYaw; pitch = 0; roll = 0;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            rb.rotation = transform.rotation;
            CurrentMode = Mode.Ground;
        }

        public void SetFrozen(bool frozen)
        {
            rb.isKinematic = frozen;
            CurrentMode = frozen ? Mode.Frozen : Mode.Ground;
            if (!frozen) rb.linearVelocity = Vector3.zero;
        }

        /// <summary>Sinematikler için: input ve aerodinamik kapalı, sadece yerçekimi + gövde direnci.</summary>
        public void SetScripted(bool scripted)
        {
            rb.isKinematic = false;
            CurrentMode = scripted ? Mode.Scripted : Mode.Air;
            scriptedRotation = transform.rotation;
        }

        public void SetScriptedRotation(Quaternion q) { scriptedRotation = q; }

        public void SetYaw(float newYaw) { yaw = newYaw; }

        // ---------------- Input (Update) ----------------
        void Update()
        {
            bool canInput = InputEnabled && CurrentMode != Mode.Scripted && CurrentMode != Mode.Frozen;
            if (canInput)
            {
                bool tuckKey;
                if (UseExternalInput)
                {
                    moveInput = ExternalMove;
                    tuckKey = ExternalTuck;
                }
                else
                {
                    moveInput = new Vector2(Axis(KeyCode.D, KeyCode.A, KeyCode.RightArrow, KeyCode.LeftArrow),
                                            Axis(KeyCode.W, KeyCode.S, KeyCode.UpArrow, KeyCode.DownArrow));
                    if (Input.GetKeyDown(KeyCode.Space)) { flapQueued = true; jumpQueued = true; }
                    tuckKey = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                }
                pitchInput = -moveInput.y;     // S burun yukarı, W burun aşağı
                rollInput = moveInput.x;
                float tuckTarget = tuckKey ? 1f : 0f;
                Tuck = Mathf.MoveTowards(Tuck, CurrentMode == Mode.Air ? tuckTarget : 0f, Time.deltaTime * 4f);
            }
            else
            {
                moveInput = Vector2.zero; pitchInput = 0; rollInput = 0;
                Tuck = Mathf.MoveTowards(Tuck, 0f, Time.deltaTime * 4f);
            }

            if (wingRig != null) wingRig.UpdatePose(Tuck, CurrentMode == Mode.Air ? Turbulence : 0f, Time.deltaTime);
        }

        static float Axis(KeyCode pos, KeyCode neg, KeyCode pos2, KeyCode neg2)
        {
            float v = 0;
            if (Input.GetKey(pos) || Input.GetKey(pos2)) v += 1;
            if (Input.GetKey(neg) || Input.GetKey(neg2)) v -= 1;
            return v;
        }

        // ---------------- Fizik ----------------
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (CurrentMode == Mode.Frozen) return;

            Vector3 pos = rb.position;
            float turb = 0f;
            Wind = WindField.Instance != null ? WindField.Instance.Sample(pos, out turb) : Vector3.zero;
            Turbulence = turb;
            flapCooldownTimer -= dt;
            airLockout -= dt;

            if (CurrentMode == Mode.Scripted)
            {
                ApplyBodyDrag(rb.linearVelocity);
                rb.MoveRotation(scriptedRotation);
                CheckWater(pos);
                return;
            }

            UpdateGrounded(pos);
            bool inWater = CheckWater(pos);

            if (inWater && !(grounded && Lake.DepthAt(pos) < 0.25f)) CurrentMode = Mode.Water;
            else if (grounded && airLockout <= 0f && (CurrentMode != Mode.Air || rb.linearVelocity.magnitude < landingMaxSpeed)) CurrentMode = Mode.Ground;
            else if (!grounded) CurrentMode = Mode.Air;

            switch (CurrentMode)
            {
                case Mode.Ground: GroundStep(dt); break;
                case Mode.Water: WaterStep(dt); break;
                case Mode.Air: AirStep(dt); break;
            }

            if (rb.linearVelocity.magnitude > maxSpeed) rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
            rb.MoveRotation(Quaternion.Euler(-pitch, yaw, -roll));
            flapQueued = false;
            jumpQueued = false;
        }

        void UpdateGrounded(Vector3 pos)
        {
            grounded = Physics.SphereCast(pos + Vector3.up * 0.1f, 0.28f, Vector3.down, out RaycastHit hit, 0.32f, GroundMask, QueryTriggerInteraction.Ignore)
                       && Vector3.Angle(hit.normal, Vector3.up) < 50f;
            groundNormal = grounded ? hit.normal : Vector3.up;
        }

        bool CheckWater(Vector3 pos)
        {
            bool inWater = Lake.IsInWater(pos);
            if (inWater && !wasInWater && rb.linearVelocity.y < -3f) Splashed?.Invoke();
            wasInWater = inWater;
            return inWater;
        }

        void GroundStep(float dt)
        {
            yaw += moveInput.x * turnSpeed * dt;
            pitch = Mathf.MoveTowards(pitch, 0, 180f * dt);
            roll = Mathf.MoveTowards(roll, 0, 180f * dt);
            if (Design != null) Flaps = maxFlaps;

            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 v = rb.linearVelocity;
            Vector3 desired = Vector3.ProjectOnPlane(fwd * (moveInput.y * walkSpeed), groundNormal);
            Vector3 horiz = new Vector3(v.x, 0, v.z);
            horiz = Vector3.MoveTowards(horiz, new Vector3(desired.x, 0, desired.z), 25f * dt);
            rb.linearVelocity = new Vector3(horiz.x, v.y, horiz.z);

            if (jumpQueued)
            {
                airLockout = 0.3f;
                CurrentMode = Mode.Air;
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, jumpSpeed, rb.linearVelocity.z);
                if (HasWings)
                {
                    rb.AddForce((Vector3.up * 0.6f + fwd * 0.8f).normalized * Stats.flapImpulse, ForceMode.Impulse);
                    pitch = 10f;
                    if (wingRig != null) wingRig.TriggerFlap();
                }
            }
        }

        void WaterStep(float dt)
        {
            yaw += moveInput.x * turnSpeed * dt;
            pitch = Mathf.MoveTowards(pitch, 0, 120f * dt);
            roll = Mathf.Sin(Time.time * 2f) * 6f;

            Vector3 v = rb.linearVelocity;
            float targetY = Lake.SurfaceY - 0.08f;
            float vy = Mathf.Lerp(v.y, (targetY - rb.position.y) * 4f, 6f * dt);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 horiz = Vector3.MoveTowards(new Vector3(v.x, 0, v.z), fwd * (moveInput.y * swimSpeed), 6f * dt);
            rb.linearVelocity = new Vector3(horiz.x, vy, horiz.z);
            // yerçekimini dengele
            rb.AddForce(-Physics.gravity * rb.mass);
        }

        void AirStep(float dt)
        {
            Vector3 v = rb.linearVelocity;
            Vector3 relV = v - Wind;
            RelativeAir = relV;
            Airspeed = relV.magnitude;
            bool wings = HasWings;

            // --- Yönelim (arcade) ---
            if (wings)
            {
                float agi = Mathf.Lerp(0.6f, 1.4f, Stats.agility);
                pitch += pitchInput * pitchRate * agi * dt;
                if (Mathf.Approximately(pitchInput, 0f) && Airspeed > 1f)
                {
                    float pathPitch = Mathf.Asin(Mathf.Clamp(relV.y / Airspeed, -1f, 1f)) * Mathf.Rad2Deg;
                    pitch = Mathf.MoveTowards(pitch, pathPitch + 4f, autoTrimRate * dt);
                }
                if (Stalled) pitch = Mathf.MoveTowards(pitch, -35f, 45f * dt);
                pitch = Mathf.Clamp(pitch, -maxPitchDown, maxPitchUp);

                roll = Mathf.MoveTowards(roll, rollInput * maxRoll, rollRate * agi * dt);
                yaw += yawFromBank * Mathf.Sin(roll * Mathf.Deg2Rad) * Mathf.Clamp01(Airspeed / 6f) * dt;
            }
            else
            {
                // Kanatsız: çaresizce yuvarlan
                pitch = Mathf.MoveTowards(pitch, -50f, 60f * dt);
                roll = Mathf.Sin(Time.time * 3f) * 25f;
                yaw += moveInput.x * 60f * dt;
            }

            Quaternion rot = Quaternion.Euler(-pitch, yaw, -roll);
            Vector3 fwd = rot * Vector3.forward, up = rot * Vector3.up, right = rot * Vector3.right;
            Vector3 force = Vector3.zero;

            if (Airspeed > 0.1f)
            {
                Vector3 dir = relV / Airspeed;
                float q = 0.5f * WingStats.AirDensity * Airspeed * Airspeed;
                force += -dir * (q * bodyDragArea);

                if (wings)
                {
                    float aoa = Mathf.Atan2(-Vector3.Dot(relV, up), Vector3.Dot(relV, fwd));
                    AngleOfAttack = aoa * Mathf.Rad2Deg;
                    float S = Stats.area * (1f - 0.75f * Tuck);
                    float cl = Stats.LiftCoefficient(aoa, stallAngle * Mathf.Deg2Rad, out bool stalled);
                    Stalled = stalled && Airspeed > 2f;
                    float cd = Stats.DragCoefficient(cl, aoa) * (1f - 0.5f * Tuck);

                    Vector3 liftDir = Vector3.Cross(dir, right).normalized;
                    force += liftDir * (q * S * cl * liftMultiplier);
                    force += -dir * (q * S * cd * dragMultiplier);

                    // Yanal kayma sönümü (dikey stabilizatör gibi)
                    force += -right * (Vector3.Dot(relV, right) * sideslipDamping * rb.mass);
                }
                else Stalled = false;
            }
            rb.AddForce(force);

            // --- Kanat çırpma ---
            if (wings)
            {
                if (flapQueued && Flaps >= 1f && flapCooldownTimer <= 0f)
                {
                    rb.AddForce((up * 0.85f + fwd * 0.35f).normalized * Stats.flapImpulse, ForceMode.Impulse);
                    Flaps -= 1f;
                    flapCooldownTimer = flapCooldown;
                    if (wingRig != null) wingRig.TriggerFlap();
                }
                Flaps = Mathf.Min(maxFlaps, Flaps + flapRechargePerSecond * dt);

                // Türbülans aşınması
                if (Turbulence > 0.6f) Damage((Turbulence - 0.6f) * turbulenceWear * dt * (1f - Design.metal * 0.6f));
            }
        }

        void ApplyBodyDrag(Vector3 v)
        {
            Vector3 relV = v - Wind;
            float s = relV.magnitude;
            if (s < 0.1f) return;
            rb.AddForce(-relV / s * (0.5f * WingStats.AirDensity * s * s * bodyDragArea));
        }

        void Damage(float amount)
        {
            if (Design == null || WingsBroken) return;
            WingHP -= amount;
            if (WingHP <= 0f)
            {
                WingHP = 0f;
                WingsBroken = true;
                if (wingRig != null) wingRig.SetBroken(true);
                WingsBrokeEvent?.Invoke();
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (CurrentMode == Mode.Scripted || CurrentMode == Mode.Frozen) return;
            float impact = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
            if (impact > impactDamageThreshold)
            {
                Damage((impact - impactDamageThreshold) * impactDamagePerMs);
                HardImpact?.Invoke(impact);
            }
        }
    }
}
