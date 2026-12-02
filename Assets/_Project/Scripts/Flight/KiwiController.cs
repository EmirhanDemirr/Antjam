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
        public enum Mode { Ground, Water, Air, Scripted, Frozen, WallRun }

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

        [Header("Koşu (yerde Shift)")]
        public float sprintSpeed = 9.5f;
        [Tooltip("Yürüme hızının üstünde kademeli hızlanma (m/s²)")]
        public float sprintAccel = 5.5f;
        [Tooltip("Tam koşuda öne eğilme (derece)")]
        public float sprintLean = 14f;
        [Tooltip("Bu orandan hızlı koşarken zıplamak = havalanma itişi")]
        [Range(0f, 1f)] public float launchMinFraction = 0.65f;
        [Tooltip("Tam hızda havalanırken ek dikey hız (m/s)")]
        public float launchUpBoost = 4.5f;
        public float launchPitch = 18f;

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

        [Header("Kanat kapama (Shift)")]
        [Tooltip("Kapanma / açılma hızı (1/sn)")]
        public float foldSpeed = 9f, unfoldSpeed = 7f;
        [Tooltip("Tam kapalıyken kalan kanat alanı oranı")]
        [Range(0f, 1f)] public float foldedAreaFactor = 0.15f;
        [Tooltip("Tam kapalıyken kanat sürüklemesi oranı")]
        [Range(0f, 1f)] public float foldedDragFactor = 0.35f;
        [Tooltip("Kanatlar kapalıyken izin verilen azami hız")]
        public float foldedMaxSpeed = 58f;
        [Tooltip("Hızlıyken Shift bırakılınca hız vektörünün yukarı döndüğü açı (derece) — engelin üstünden fırlama")]
        public float unfoldPopAngle = 14f;
        public float unfoldPopMinSpeed = 12f;

        [Header("Duvar koşusu (parkur)")]
        public bool wallRunEnabled = true;
        [Tooltip("Duvarı algılama mesafesi (gövde yüzeyinden, m)")]
        public float wallDetectDistance = 0.55f;
        [Tooltip("Duvara yapışmak için gereken en düşük yatay hız")]
        public float wallRunMinSpeed = 2.5f;
        [Tooltip("Zıpladıktan sonra bu süre içinde duvar yakalanabilir (kanat açıkken)")]
        public float wallRunJumpWindow = 1.2f;
        public float wallRunAccel = 7f;
        public float wallRunMaxSpeed = 17f;
        [Tooltip("Duvarda kalınabilecek en uzun süre; zamanla aşağı kayma artar")]
        public float wallRunMaxTime = 2.6f;
        public float wallRunSlide = 4f;
        public float wallJumpOut = 6.5f, wallJumpUp = 6f;
        [Range(0f, 1f)] public float wallJumpKeepSpeed = 0.9f;

        [Header("Hasar")]
        public float impactDamageThreshold = 9f;
        public float impactDamagePerMs = 9f;
        public float turbulenceWear = 4f;

        // ---------------- Durum (HUD, ses, kamera okur) ----------------
        public Mode CurrentMode { get; private set; } = Mode.Ground;
        /// <summary>Oyuncu kontrolü açık mı. Sersemlemişken (Stun) false döner; ayarlanan değer sersemlikten bağımsız saklanır.</summary>
        public bool InputEnabled { get => inputEnabled && stunTimer <= 0f; set => inputEnabled = value; }
        bool inputEnabled = true;

        // ---------------- Sersemleme (engele yavaş çarpınca) ----------------
        float stunTimer, stunDuration;
        public bool IsStunned => stunTimer > 0f;
        /// <summary>0..1, sersemliğin kalan oranı</summary>
        public float Stun01 => stunDuration > 0f ? Mathf.Clamp01(stunTimer / stunDuration) : 0f;
        public event Action<float> Stunned;

        /// <summary>Kiwi kısa süre kontrolsüz kalır (yalpalar), sonra oyuncu toparlar.</summary>
        public void Stun(float seconds)
        {
            if (seconds <= 0f) return;
            stunDuration = Mathf.Max(seconds, stunTimer);
            stunTimer = stunDuration;
            Stunned?.Invoke(seconds);
            RaiseHurt(0.7f);
        }

        /// <summary>Klavye yerine dışarıdan input (otopilot, test, AI rakip, tutorial demo).</summary>
        public bool UseExternalInput { get; set; }
        /// <summary>x: A/D (roll / dönüş), y: W/S (+1 = W)</summary>
        public Vector2 ExternalMove { get; set; }
        public bool ExternalTuck { get; set; }
        public void ExternalFlap() { flapQueued = true; jumpQueued = true; }

        /// <summary>Kamera her kare yazar. Doluysa yerde/suda hareket kameraya göre olur (W = kameranın baktığı yön).</summary>
        public float? CameraYaw { get; set; }
        /// <summary>Geliştirici hilesi (F5, DevCheats): kanat hasar almaz, çırpma hakkı azalmaz.</summary>
        public static bool UnlimitedWings = false;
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
        /// <summary>Kanatlar fiilen kapalı mı (HUD, ses, kamera için)</summary>
        public bool Folded => Tuck > 0.6f && CurrentMode == Mode.Air;
        public float Roll => roll;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Vector3 Velocity => rb.linearVelocity;
        public Rigidbody Body => rb;

        public event Action<float> HardImpact;  // çarpma hızı
        public event Action Splashed;
        public event Action WingsBrokeEvent;
        public event Action UnfoldPopped;
        public event Action WallJumped;
        /// <summary>Koşudan havalanma (0..1 güç)</summary>
        public event Action<float> Launched;
        /// <summary>Başka bir kiwiye çarptı (nokta, hız)</summary>
        public event Action<Vector3, float> Bonked;
        /// <summary>Kötü bir şey oldu (sert çarpma/düşme, bonk, sersemleme, kanat hasarı): 0..1 şiddet. Görsel geri bildirim için.</summary>
        public event Action<float> Hurt;
        float lastHurtTime = -10f;
        void RaiseHurt(float severity)
        {
            if (Time.time - lastHurtTime < 0.25f) return; // aynı çarpışmadan art arda gelmesin
            lastHurtTime = Time.time;
            Hurt?.Invoke(Mathf.Clamp01(severity));
        }
        /// <summary>Space ile güç alındığında (zıplama, kanat çırpma, duvardan sekme, suda atılma):
        /// itkinin dünya yönü ve göreli gücü (≈1 tipik çırpma). Efektler için.</summary>
        public event Action<Vector3, float> Boosted;

        [Header("Suda atılma (Space)")]
        public float waterDashSpeed = 7f;
        public float waterDashCooldown = 0.7f;
        float waterDashTimer;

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
        bool tuckHeld, unfoldPopQueued;
        bool sprintHeld, foldSuppressed;
        float lastJumpTime = -10f, wallCooldown, wallRunTime, wallRunSpeed, wallSide;
        Vector3 wallNormal, wallRunDir;
        Core.KiwiLook look;
        float runPhaseSpeed;
        BoxCollider wingCollider;
        Transform visualRoot;
        Vector3 visualBaseScale = Vector3.one;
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

            var physMat = new PhysicsMaterial("Kiwi") { dynamicFriction = 0.2f, staticFriction = 0.2f, bounciness = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
            var col = GetComponent<Collider>();
            if (col != null) col.material = physMat;

            // Açık kanatların çarpışma kutusu: kapatınca küçülür, dar aralıktan geçilir
            wingCollider = gameObject.AddComponent<BoxCollider>();
            wingCollider.material = physMat;
            wingCollider.enabled = false;

            visualRoot = transform.Find("Visual");
            // Hasar alınca kuş anlık beyaz yanar (kötü bir şey olduğu bir bakışta anlaşılsın)
            var flash = gameObject.AddComponent<Core.HitFlash>();
            flash.root = visualRoot != null ? visualRoot : transform;
            Hurt += flash.Flash;
            if (visualRoot != null)
            {
                visualBaseScale = visualRoot.localScale;
                look = Core.KiwiLook.Apply(visualRoot);
                // Oyuncu: kendiliğinden çırpmaz, süzülür; Space ile çırpınca (WingRig.TriggerFlap) kanatlar çırpar
                if (look != null) look.autoFlapCycle = false;
            }
        }

        void UpdateWingCollider()
        {
            bool on = HasWings && CurrentMode == Mode.Air && Tuck < 0.85f;
            wingCollider.enabled = on;
            if (!on) return;
            float span = Mathf.Lerp(Stats.span, 0.6f, Tuck);
            float chord = Mathf.Clamp(Stats.area / Mathf.Max(0.1f, Stats.span), 0.2f, 0.9f);
            wingCollider.size = new Vector3(span, 0.08f, chord);
            wingCollider.center = new Vector3(0f, 0.16f, -Tuck * 0.15f);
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
            if (wingRig != null)
            {
                wingRig.Build(design);
                // Tezgâhta craft edilince kanat kolda anında belirmesin, oluşarak gelsin
                if (design != null) wingRig.PlayBuildAnimation();
            }
        }

        /// <summary>Tasarım ekranında canlı önizleme: sadece görsel.</summary>
        public void PreviewWings(WingDesign design)
        {
            if (wingRig != null) wingRig.Build(design);
        }

        /// <summary>Önizlemeden sonra kanadın gerçek durumunu (kırık mı) yeniden çizer.</summary>
        public void RefreshWingVisual()
        {
            if (wingRig == null) return;
            wingRig.Build(Design);
            if (WingsBroken) wingRig.SetBroken(true);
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
            rb.useGravity = true;
            wallCooldown = 0.3f;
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
            rb.useGravity = true;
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
                // Shift: yerde koşu, havada kanat kapama. Koşarken zıplayınca Shift bırakılana kadar kanat kapanmaz.
                sprintHeld = tuckKey;
                if (!tuckKey) foldSuppressed = false;
                bool foldKey = tuckKey && !foldSuppressed;
                // Duvar koşusunda kanatlar toplanır (duvara sürtmesin)
                bool wantFold = (foldKey && CurrentMode == Mode.Air && HasWings) || CurrentMode == Mode.WallRun;
                // Hızlı dalıştan kanat açınca yukarı fırla
                if (tuckHeld && !foldKey && Tuck > 0.5f && Airspeed > unfoldPopMinSpeed) unfoldPopQueued = true;
                tuckHeld = foldKey;
                Tuck = Mathf.MoveTowards(Tuck, wantFold ? 1f : 0f, Time.deltaTime * (wantFold ? foldSpeed : unfoldSpeed));
            }
            else
            {
                moveInput = Vector2.zero; pitchInput = 0; rollInput = 0;
                tuckHeld = false;
                Tuck = Mathf.MoveTowards(Tuck, 0f, Time.deltaTime * unfoldSpeed);
            }

            if (wingRig != null)
            {
                // Yerde/suda kanatlar toplanıp adımlarla hafifçe oynar (Emir)
                bool surface = CurrentMode == Mode.Ground || CurrentMode == Mode.Water; // tezgâhta (Frozen) önizleme için açık kalır
                float hsW = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
                wingRig.SetGroundMotion(surface, hsW / 6f, Mathf.Lerp(8f, 22f, Mathf.Clamp01(hsW / wallRunMaxSpeed)));
                wingRig.UpdatePose(Tuck, CurrentMode == Mode.Air ? Turbulence : 0f, Time.deltaTime);
            }
            // Kanat kapalıyken gövde de toplanır: daha küçük ve aerodinamik
            float bodyTuck = CurrentMode == Mode.WallRun ? 0f : Tuck;
            if (visualRoot != null)
                visualRoot.localScale = Vector3.Scale(visualBaseScale, Vector3.Lerp(Vector3.one, new Vector3(0.82f, 0.82f, 1.12f), bodyTuck));

            if (look != null)
            {
                bool flyingPose = CurrentMode == Mode.Air || CurrentMode == Mode.Scripted;
                look.flying = Mathf.MoveTowards(look.flying, flyingPose ? 1f : 0f, Time.deltaTime * 4f);
                float hs = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
                bool running = CurrentMode == Mode.Ground || CurrentMode == Mode.WallRun || CurrentMode == Mode.Water;
                look.run = running ? Mathf.Clamp01(hs / 6f) : 0f;
                look.runCadence = Mathf.Lerp(8f, 22f, Mathf.Clamp01(hs / wallRunMaxSpeed));
            }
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
            waterDashTimer -= dt;
            if (stunTimer > 0f && CurrentMode != Mode.Air) stunTimer = 0f; // yere/suya inince sersemlik biter
            stunTimer -= dt;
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

            wallCooldown -= dt;
            if (inWater && !(grounded && Lake.DepthAt(pos) < 0.25f)) { if (CurrentMode == Mode.WallRun) ExitWallRun(); CurrentMode = Mode.Water; }
            else if (CurrentMode == Mode.WallRun && !(grounded && airLockout <= 0f)) { /* duvarda kal */ }
            else if (grounded && airLockout <= 0f && (CurrentMode != Mode.Air || rb.linearVelocity.magnitude < landingMaxSpeed))
            {
                if (CurrentMode == Mode.WallRun) ExitWallRun();
                CurrentMode = Mode.Ground;
            }
            else if (!grounded) CurrentMode = Mode.Air;

            switch (CurrentMode)
            {
                case Mode.Ground: GroundStep(dt); break;
                case Mode.Water: WaterStep(dt); break;
                case Mode.Air: AirStep(dt); break;
                case Mode.WallRun: WallRunStep(dt); break;
            }
            if (CurrentMode != Mode.Ground) SprintFactor = Mathf.MoveTowards(SprintFactor, 0f, dt * 3f);

            float speedCap = Mathf.Lerp(maxSpeed, foldedMaxSpeed, Tuck);
            if (rb.linearVelocity.magnitude > speedCap) rb.linearVelocity = rb.linearVelocity.normalized * speedCap;
            rb.MoveRotation(Quaternion.Euler(-pitch, yaw, -roll));
            UpdateWingCollider();
            unfoldPopQueued = false;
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

        /// <summary>Yerde/suda istenen hareket yönü ve hızı (0..1). Kiwiyi o yöne döndürür.</summary>
        Vector3 SteerOnSurface(float dt)
        {
            if (CameraYaw.HasValue)
            {
                Vector3 local = new Vector3(moveInput.x, 0f, moveInput.y);
                float amount = Mathf.Clamp01(local.magnitude);
                if (amount < 0.01f) return Vector3.zero;
                Vector3 dir = Quaternion.Euler(0, CameraYaw.Value, 0) * local.normalized;
                float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, turnSpeed * 2.5f * dt);
                return dir * amount;
            }
            // Kamera yoksa (otopilot/test): tank kontrol
            yaw += moveInput.x * turnSpeed * dt;
            return Quaternion.Euler(0, yaw, 0) * Vector3.forward * moveInput.y;
        }

        void GroundStep(float dt)
        {
            roll = Mathf.MoveTowards(roll, 0, 180f * dt);
            if (Design != null) Flaps = maxFlaps;

            Vector3 move = SteerOnSurface(dt);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 v = rb.linearVelocity;
            Vector3 horiz = new Vector3(v.x, 0, v.z);
            float hs = horiz.magnitude;

            // Koşu: Shift basılı ve hareket varsa yürüme hızının üstüne kademeli hızlan
            bool sprint = sprintHeld && move.sqrMagnitude > 0.01f;
            float targetSpeed = sprint ? sprintSpeed : walkSpeed;
            Vector3 desired = Vector3.ProjectOnPlane(move * targetSpeed, groundNormal);
            Vector3 desiredFlat = new Vector3(desired.x, 0, desired.z);
            // Yürüme hızına kadar çabuk, üstünde yavaş yavaş hızlan; bırakınca çabuk yavaşla
            float accel = (sprint && hs >= walkSpeed - 0.3f && desiredFlat.magnitude > hs) ? sprintAccel : 25f;
            horiz = Vector3.MoveTowards(horiz, desiredFlat, accel * dt);
            rb.linearVelocity = new Vector3(horiz.x, v.y, horiz.z);

            SprintFactor = Mathf.Clamp01(Mathf.InverseLerp(walkSpeed, sprintSpeed, horiz.magnitude));
            LaunchReady = HasWings && horiz.magnitude >= sprintSpeed * launchMinFraction;
            pitch = Mathf.MoveTowards(pitch, -sprintLean * SprintFactor, 180f * dt); // hızlandıkça öne eğil

            if (jumpQueued)
            {
                airLockout = 0.3f;
                lastJumpTime = Time.time;
                CurrentMode = Mode.Air;
                if (sprintHeld) foldSuppressed = true; // koşu Shift'i havada kanadı kapatmasın

                float launch = Mathf.InverseLerp(sprintSpeed * launchMinFraction, sprintSpeed, horiz.magnitude);
                float up = jumpSpeed * (HasWings ? 1f : 1f + 0.2f * launch);
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, up, rb.linearVelocity.z);
                if (HasWings)
                {
                    Vector3 jumpDir = (Vector3.up * 0.6f + fwd * 0.8f).normalized;
                    rb.AddForce(jumpDir * Stats.flapImpulse, ForceMode.Impulse);
                    pitch = Mathf.Lerp(10f, launchPitch, launch);
                    if (launch > 0f)
                    {
                        // Koşudan havalanma: hız havaya taşınır + ek yükseliş itişi
                        rb.linearVelocity += Vector3.up * launchUpBoost * launch;
                        Launched?.Invoke(launch);
                    }
                    if (wingRig != null) wingRig.TriggerFlap();
                    Boosted?.Invoke(jumpDir, Stats.flapImpulse / 14f);
                }
                else Boosted?.Invoke(Vector3.up, 0.45f);
            }
        }

        /// <summary>0 = yürüyüş, 1 = tam koşu (HUD, kamera, animasyon)</summary>
        public float SprintFactor { get; private set; }
        /// <summary>Şu an zıplarsa koşudan havalanma itişi alır mı</summary>
        public bool LaunchReady { get; private set; }

        void WaterStep(float dt)
        {
            pitch = Mathf.MoveTowards(pitch, 0, 120f * dt);
            roll = Mathf.Sin(Time.time * 2f) * 6f;

            Vector3 move = SteerOnSurface(dt);
            Vector3 v = rb.linearVelocity;
            float targetY = Lake.SurfaceY - 0.08f;
            float vy = Mathf.Lerp(v.y, (targetY - rb.position.y) * 4f, 6f * dt);
            // Shift: suda da hafifçe hızlan
            float swim = swimSpeed * (sprintHeld ? 1.4f : 1f);
            Vector3 horiz = Vector3.MoveTowards(new Vector3(v.x, 0, v.z), move * swim, 6f * dt);

            // Space: suda uçamazsın ama ileri atılırsın (sadece yatay; hız birkaç saniyede yüzme hızına döner)
            if (jumpQueued && waterDashTimer <= 0f)
            {
                Vector3 dashDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                horiz += dashDir * waterDashSpeed;
                waterDashTimer = waterDashCooldown;
                Boosted?.Invoke(dashDir, 0.7f);
            }
            rb.linearVelocity = new Vector3(horiz.x, vy, horiz.z);
            // yerçekimini dengele
            rb.AddForce(-Physics.gravity * rb.mass);
        }

        // ---------------- Duvar koşusu ----------------
        /// <summary>Gövdenin yanında / önünde dik bir yüzey var mı?</summary>
        bool ProbeWall(Vector3 dir, out RaycastHit hit)
        {
            if (Physics.SphereCast(rb.position, 0.25f, dir, out hit, 0.36f - 0.25f + wallDetectDistance, GroundMask, QueryTriggerInteraction.Ignore))
                return Mathf.Abs(hit.normal.y) < 0.5f;
            return false;
        }

        bool TryStartWallRun()
        {
            if (!wallRunEnabled || wallCooldown > 0f) return false;
            Vector3 v = rb.linearVelocity;
            Vector3 hv = new Vector3(v.x, 0f, v.z);
            if (hv.magnitude < wallRunMinSpeed) return false;
            // Kanat açıkken süzülürken duvara yapışmasın: zıplamadan hemen sonra, kanat kapalıyken ya da kanatsızken
            bool allowed = !HasWings || Tuck > 0.5f || Time.time - lastJumpTime < wallRunJumpWindow;
            if (!allowed) return false;

            Vector3 f = hv.normalized;
            Vector3 r = Vector3.Cross(Vector3.up, f);
            RaycastHit hit;
            float side;
            if (ProbeWall(r, out hit)) side = 1f;
            else if (ProbeWall(-r, out hit)) side = -1f;
            else if (ProbeWall(f, out hit)) side = Vector3.Dot(hit.normal, r) < 0f ? 1f : -1f; // önden: duvar hangi taraftaysa
            else return false;

            Vector3 nrm = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            Vector3 along = Vector3.ProjectOnPlane(hv, nrm);
            if (along.magnitude < wallRunMinSpeed * 0.5f) return false; // dümdüz duvara koşuyor

            wallNormal = nrm;
            wallRunDir = along.normalized;
            wallRunSpeed = Mathf.Max(along.magnitude, walkSpeed + 2f);
            wallSide = side;
            wallRunTime = 0f;
            rb.useGravity = false;
            CurrentMode = Mode.WallRun;
            return true;
        }

        void WallRunStep(float dt)
        {
            wallRunTime += dt;
            Airspeed = rb.linearVelocity.magnitude;
            if (!ProbeWall(-wallNormal, out RaycastHit hit)) { ExitWallRun(); return; }

            // Duvarın kıvrımını takip et
            Vector3 nrm = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            wallNormal = Vector3.Slerp(wallNormal, nrm, 0.5f).normalized;
            wallRunDir = Vector3.ProjectOnPlane(wallRunDir, wallNormal).normalized;

            wallRunSpeed = Mathf.MoveTowards(wallRunSpeed, wallRunMaxSpeed, wallRunAccel * dt);
            float t01 = wallRunTime / wallRunMaxTime;
            float vy = Mathf.MoveTowards(rb.linearVelocity.y, -wallRunSlide * t01 * t01, 18f * dt);
            rb.linearVelocity = wallRunDir * wallRunSpeed + Vector3.up * vy - wallNormal * 1.5f;

            yaw = Mathf.Atan2(wallRunDir.x, wallRunDir.z) * Mathf.Rad2Deg;
            pitch = Mathf.MoveTowards(pitch, 0f, 120f * dt);
            float awayRoll = -Vector3.Dot(Vector3.Cross(Vector3.up, wallRunDir), wallNormal) * 22f; // duvardan dışarı yat
            roll = Mathf.MoveTowards(roll, -awayRoll, 160f * dt);
            if (Design != null) Flaps = Mathf.Min(maxFlaps, Flaps + flapRechargePerSecond * 2f * dt);

            if (jumpQueued) { WallJump(); return; }
            if (wallRunTime > wallRunMaxTime) ExitWallRun();
        }

        void WallJump()
        {
            Vector3 v = wallRunDir * wallRunSpeed * wallJumpKeepSpeed + wallNormal * wallJumpOut + Vector3.up * wallJumpUp;
            ExitWallRun();
            rb.linearVelocity = v;
            airLockout = 0.25f;
            lastJumpTime = -10f; // aynı sıçramayla hemen yeniden yapışmasın
            if (wingRig != null && HasWings) wingRig.TriggerFlap();
            WallJumped?.Invoke();
            Boosted?.Invoke(v.normalized, 0.8f);
        }

        void ExitWallRun()
        {
            rb.useGravity = true;
            wallCooldown = 0.45f;
            if (CurrentMode == Mode.WallRun) CurrentMode = Mode.Air;
        }

        public bool IsWallRunning => CurrentMode == Mode.WallRun;
        public float WallRunSpeed => wallRunSpeed;

        void AirStep(float dt)
        {
            if (TryStartWallRun()) { WallRunStep(dt); return; }

            Vector3 v = rb.linearVelocity;
            Vector3 relV = v - Wind;
            RelativeAir = relV;
            Airspeed = relV.magnitude;
            bool wings = HasWings;

            // --- Yönelim (arcade) ---
            if (wings)
            {
                // Kapalı kanatla daha çevik: engel arasından sıyrılmak için
                float agi = Mathf.Lerp(0.6f, 1.4f, Stats.agility) * WingStats.M(Stats.agilityMul) * (1f + 0.4f * Tuck); // malzeme: kumaş çevik, metal hantal (Emir)
                pitch += pitchInput * pitchRate * agi * dt;
                if (Mathf.Approximately(pitchInput, 0f) && Airspeed > 1f)
                {
                    float pathPitch = Mathf.Asin(Mathf.Clamp(relV.y / Airspeed, -1f, 1f)) * Mathf.Rad2Deg;
                    pitch = Mathf.MoveTowards(pitch, pathPitch + 4f, autoTrimRate * dt);
                }
                if (Stalled) pitch = Mathf.MoveTowards(pitch, -35f, 45f * dt);
                if (IsStunned)
                {
                    // Sersem: burun düşer, kiwi iki yana yalpalar; süre bittikçe sakinleşir
                    float s = Stun01;
                    pitch = Mathf.MoveTowards(pitch, -25f, 70f * dt);
                    roll = Mathf.Sin(Time.time * 13f) * 40f * s;
                    yaw += Mathf.Sin(Time.time * 7f) * 60f * s * dt;
                }
                pitch = Mathf.Clamp(pitch, -maxPitchDown, maxPitchUp);

                if (!IsStunned) roll = Mathf.MoveTowards(roll, rollInput * maxRoll, rollRate * agi * dt);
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
                    float S = Stats.area * Mathf.Lerp(1f, foldedAreaFactor, Tuck);
                    float cl = Stats.LiftCoefficient(aoa, stallAngle * Mathf.Deg2Rad, out bool stalled);
                    Stalled = stalled && Airspeed > 2f;
                    float cd = Stats.DragCoefficient(cl, aoa) * Mathf.Lerp(1f, foldedDragFactor, Tuck);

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
                // Kanat açılınca fırlama: hız korunur, yönü yukarı kırılır (enerji korunumlu "zoom")
                if (unfoldPopQueued)
                {
                    float k = Mathf.Clamp01((Airspeed - unfoldPopMinSpeed) / 20f + 0.4f);
                    rb.linearVelocity = Quaternion.AngleAxis(-unfoldPopAngle * k, right) * rb.linearVelocity;
                    pitch = Mathf.Min(pitch + unfoldPopAngle * k, maxPitchUp);
                    if (wingRig != null) wingRig.TriggerFlap();
                    UnfoldPopped?.Invoke();
                }

                if (flapQueued && !IsStunned && Flaps >= 1f && flapCooldownTimer <= 0f && Tuck < 0.5f)
                {
                    Vector3 flapDir = (up * 0.85f + fwd * 0.35f).normalized;
                    rb.AddForce(flapDir * Stats.flapImpulse, ForceMode.Impulse);
                    if (!UnlimitedWings) Flaps -= 1f;
                    flapCooldownTimer = flapCooldown;
                    if (wingRig != null) wingRig.TriggerFlap();
                    Boosted?.Invoke(flapDir, Stats.flapImpulse / 14f);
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
            if (amount > 0.5f) RaiseHurt(Mathf.InverseLerp(0f, 40f, amount) * 0.6f + 0.4f);
            if (UnlimitedWings) return;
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

            // Başka bir kiwiye çarptık: BONK! İkimiz de savruluruz
            var npc = c.collider.GetComponentInParent<Level.KiwiNPC>();
            if (npc != null)
            {
                float sp = c.relativeVelocity.magnitude;
                if (sp < 2f) return;
                Vector3 v = rb.linearVelocity;
                npc.Bonk(v * 0.8f + Vector3.up * 3f);
                rb.linearVelocity = -v * 0.3f + Vector3.up * Mathf.Min(6f, sp * 0.4f);
                if (CurrentMode == Mode.Air) Damage(sp * 0.6f);
                Bonked?.Invoke(c.GetContact(0).point, sp);
                RaiseHurt(Mathf.InverseLerp(2f, 14f, sp));
                return;
            }
            float impact = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
            if (impact > impactDamageThreshold)
            {
                Damage((impact - impactDamageThreshold) * impactDamagePerMs);
                HardImpact?.Invoke(impact);
                RaiseHurt(Mathf.InverseLerp(impactDamageThreshold, impactDamageThreshold * 3f, impact) * 0.6f + 0.4f);
            }
        }
    }
}
