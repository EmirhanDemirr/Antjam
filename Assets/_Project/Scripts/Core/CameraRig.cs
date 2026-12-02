using Antjam.Flight;
using UnityEngine;

namespace Antjam.Core
{
    /// <summary>Üçüncü şahıs kamera: takip, tasarım ekranı önizlemesi, sinematik modlar. Hıza bağlı FOV, yatış ve sarsıntı.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public enum Mode { Follow, Designer, Intro, Ending }

        public KiwiController target;

        [Header("Takip")]
        public float groundDistance = 4.5f, groundHeight = 1.8f;
        public float airDistance = 6.5f, airHeight = 1.3f;
        public float followSharpness = 4f;
        [Tooltip("Kiwi yatışının kameraya yansıma oranı")]
        public float rollFollow = 0.35f;

        [Header("Fare")]
        public float mouseSensitivity = 3f;
        public bool invertY;
        [Tooltip("Yerde kameranın dikey açı sınırları (derece, pozitif = yukarıdan bakar)")]
        public float minPitch = -25f, maxPitch = 70f;
        public float groundPitch = 18f;
        public float groundPivotHeight = 0.7f;
        [Tooltip("Havada fare bırakılınca kameranın arkaya dönmeden önce beklediği süre")]
        public float recenterDelay = 1.5f;
        public float recenterSpeed = 120f;

        [Header("FOV")]
        public float baseFov = 62f, maxFov = 86f;
        public float fovSpeedMin = 6f, fovSpeedMax = 35f;

        [Header("Sarsıntı")]
        public float turbulenceShake = 0.07f;

        [Header("Geçiş (Emir)")]
        [Tooltip("Hava ↔ yer kamerası arasında yumuşak geçiş süresi (sn); 0 = anlık")]
        public float modeBlendTime = 0.7f;
        [Tooltip("Kiwi bir karede hızının açıklayamayacağı kadar yer değiştirirse (kayadan itilme vb.) kamera bu sürede yumuşakça yetişir (sn); 0 = kapalı")]
        public float jumpSmoothTime = 0.25f;
        [Tooltip("Bundan uzun sıçramalar ışınlanma sayılır, kamera doğrudan geçer (m)")]
        public float jumpMaxDistance = 12f;

        [Header("Su çizgisi kamerası")]
        [Tooltip("Yüzerken kamera su seviyesine iner, görüntü su üstü / su altı diye ikiye bölünür")]
        public bool waterlineCamera = true;
        [Tooltip("Kameranın su yüzeyine göre yüksekliği (m); 0 = tam ortadan böler")]
        public float waterlineOffset = 0.02f;
        [Tooltip("Suya girince kameranın dikey açısı (derece; 0 = tam su seviyesinden bakar)")]
        public float waterEntryPitch = 3f;
        float waterCamK;
        bool wasSwimming;

        public Mode CurrentMode { get; private set; } = Mode.Follow;

        Camera cam;
        Vector3 smoothFwd = Vector3.forward;
        float smoothRoll, shake, designerAngle;
        float orbitYaw, orbitPitch, airYawOffset, airPitchOffset, lastMouseTime;
        bool wasAir, orbitInitialized;
        // Hava/yer geçiş harmanı: eski kamera kiwiye göre konumuyla tutulur, kiwi hareket etse de geride kalmaz
        float blendT = 1f;
        Vector3 blendFromOffset, lastOffset;
        Quaternion blendFromRot, lastRot;
        bool hasLast;
        // Ani konum sıçramalarını emen ofset (kiwi kayadan dışarı itilince görüntü zıplamasın)
        Vector3 lastTargetPos, jumpOffset;
        bool hasTargetPos;
        const int Mask = ~(1 << 2);

        /// <summary>Fare sadece imleç kilitliyken kamerayı döndürür (UI tıklamaları kamerayı oynatmasın).</summary>
        Vector2 ReadMouse()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return Vector2.zero;
            float y = Input.GetAxis("Mouse Y") * mouseSensitivity;
            return new Vector2(Input.GetAxis("Mouse X") * mouseSensitivity, invertY ? y : -y);
        }

        Vector3 FlatForward()
        {
            Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.05f;
        }

        public void SetMode(Mode m)
        {
            CurrentMode = m;
            if (target == null) return;
            if (m == Mode.Designer) designerAngle = target.Yaw + 145f;
            if (m == Mode.Follow)
            {
                smoothFwd = Quaternion.Euler(0, target.Yaw, 0) * Vector3.forward;
                // Kamera kiwinin arkasından başlasın (respawn, tezgâh dönüşü)
                orbitYaw = target.Yaw;
                orbitPitch = groundPitch;
                orbitInitialized = true;
                wasAir = target.CurrentMode == KiwiController.Mode.Air;
                blendT = 1f; hasLast = false; // respawn/tezgâh dönüşü: harmanlama yok
                hasTargetPos = false; jumpOffset = Vector3.zero;
            }
        }

        public void Shake(float amount) { shake = Mathf.Max(shake, amount); }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 p = target.transform.position;
            float fovTarget = baseFov;

            switch (CurrentMode)
            {
                case Mode.Follow:
                {
                    p = SmoothJumps(p, dt);
                    // Scripted (ör. hub'a otomatik konuş) havadaki kamerayla izlenir
                    bool air = target.CurrentMode == KiwiController.Mode.Air || target.CurrentMode == KiwiController.Mode.WallRun
                               || target.CurrentMode == KiwiController.Mode.Scripted;
                    Vector2 mouse = ReadMouse();
                    if (air != wasAir && hasLast && modeBlendTime > 0f)
                    {
                        blendT = 0f;
                        blendFromOffset = lastOffset;
                        blendFromRot = lastRot;
                    }

                    if (air)
                    {
                        if (!wasAir) { airYawOffset = 0f; airPitchOffset = 0f; smoothFwd = FlatForward(); }
                        // Havada: serbest bakış, bir süre fare kıpırdamazsa arkaya döner
                        airYawOffset = Mathf.Clamp(airYawOffset + mouse.x, -170f, 170f);
                        airPitchOffset = Mathf.Clamp(airPitchOffset + mouse.y, -40f, 50f);
                        if (mouse.sqrMagnitude > 0.0001f) lastMouseTime = Time.unscaledTime;
                        else if (Time.unscaledTime - lastMouseTime > recenterDelay)
                        {
                            airYawOffset = Mathf.MoveTowards(airYawOffset, 0f, recenterSpeed * dt);
                            airPitchOffset = Mathf.MoveTowards(airPitchOffset, 0f, recenterSpeed * dt);
                        }

                        Vector3 v = target.Velocity;
                        Vector3 desired = v.magnitude > 2f ? Vector3.Slerp(target.transform.forward, v.normalized, 0.5f) : target.transform.forward;
                        fovTarget = Mathf.Lerp(baseFov, maxFov, Mathf.InverseLerp(fovSpeedMin, fovSpeedMax, v.magnitude)) + target.Tuck * 6f;
                        if (target.Folded) shake = Mathf.Max(shake, Mathf.InverseLerp(20f, 55f, v.magnitude) * 0.06f);
                        smoothFwd = Vector3.Slerp(smoothFwd, desired, 1f - Mathf.Exp(-followSharpness * dt)).normalized;

                        Quaternion baseRot = Quaternion.LookRotation(smoothFwd);
                        Quaternion look = baseRot * Quaternion.Euler(airPitchOffset, airYawOffset, 0f);
                        Vector3 want = p - look * Vector3.forward * airDistance + Vector3.up * airHeight;
                        transform.position = Collide(p + Vector3.up * 0.3f, want);
                        Vector3 lookAt = p + look * Vector3.forward * 3f + Vector3.up * 0.4f;
                        float rollAmount = target.Roll * rollFollow * (1f - Mathf.Clamp01(Mathf.Abs(airYawOffset) / 60f));
                        smoothRoll = Mathf.Lerp(smoothRoll, rollAmount, 1f - Mathf.Exp(-5f * dt));
                        transform.rotation = Quaternion.LookRotation(lookAt - transform.position) * Quaternion.Euler(0, 0, -smoothRoll);
                        shake = Mathf.Max(shake, target.Turbulence * turbulenceShake);
                    }
                    else
                    {
                        if (wasAir || !orbitInitialized)
                        {
                            // Havadan inince kamera olduğu yerden devam etsin
                            orbitYaw = transform.eulerAngles.y;
                            orbitPitch = groundPitch;
                            orbitInitialized = true;
                        }
                        // Yerde: fare kamerayı kiwinin etrafında döndürür
                        orbitYaw += mouse.x;
                        orbitPitch = Mathf.Clamp(orbitPitch + mouse.y, minPitch, maxPitch);

                        Quaternion q = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
                        Vector3 pivot = p + Vector3.up * groundPivotHeight;
                        Vector3 want = pivot - q * Vector3.forward * groundDistance;
                        transform.position = Collide(pivot, want);
                        smoothRoll = Mathf.Lerp(smoothRoll, 0f, 1f - Mathf.Exp(-5f * dt));
                        transform.rotation = Quaternion.LookRotation(pivot - transform.position);
                        fovTarget = baseFov + target.SprintFactor * 12f; // koşu hissi

                        // Yüzerken: kamera su yüzeyindeki bir pivotun etrafında, fareyle serbest döner.
                        // Suya girince bakış su seviyesinden başlar (görüntü su çizgisinden ikiye bölünür, UnderwaterPostFX);
                        // fareyle yukarı bakınca su üstü, aşağı bakınca su altı görünür.
                        bool swimming = waterlineCamera && target.CurrentMode == KiwiController.Mode.Water && Level.Lake.Instance != null;
                        if (swimming && !wasSwimming) orbitPitch = waterEntryPitch;
                        wasSwimming = swimming;
                        waterCamK = Mathf.MoveTowards(waterCamK, swimming ? 1f : 0f, dt * 1.5f);
                        if (waterCamK > 0.001f && Level.Lake.Instance != null)
                        {
                            float k = Mathf.SmoothStep(0f, 1f, waterCamK);
                            float wy = Level.Lake.SurfaceY + waterlineOffset + Mathf.Sin(Time.time * 1.3f) * 0.04f;
                            Vector3 wPivot = new Vector3(p.x, wy, p.z);
                            Vector3 wWant = wPivot - q * Vector3.forward * groundDistance;
                            Vector3 wPos = Collide(wPivot, wWant);
                            Quaternion wRot = Quaternion.LookRotation(wPivot - wPos);
                            transform.position = Vector3.Lerp(transform.position, wPos, k);
                            transform.rotation = Quaternion.Slerp(transform.rotation, wRot, k);
                        }
                        smoothFwd = FlatForward();
                    }
                    if (blendT < 1f)
                    {
                        blendT = Mathf.Min(1f, blendT + dt / modeBlendTime);
                        float k = Mathf.SmoothStep(0f, 1f, blendT);
                        transform.position = Vector3.Lerp(p + blendFromOffset, transform.position, k);
                        transform.rotation = Quaternion.Slerp(blendFromRot, transform.rotation, k);
                    }
                    lastOffset = transform.position - p;
                    lastRot = transform.rotation;
                    hasLast = true;
                    wasAir = air;
                    target.CameraYaw = transform.eulerAngles.y;
                    break;
                }
                case Mode.Designer:
                {
                    designerAngle += 10f * dt;
                    Vector3 want = p + Quaternion.Euler(0, designerAngle, 0) * new Vector3(0, 0, -2.6f) + Vector3.up * 2.1f;
                    transform.position = want;
                    transform.LookAt(p);
                    transform.position -= transform.right * 1.15f; // kiwiyi ekranın sağına it, sol panel boş kalsın
                    fovTarget = 50f;
                    break;
                }
                case Mode.Intro:
                {
                    // Menüdeki dalışın devamı: kiwinin arkasından-üstünden, aşağıdaki göle doğru bakar
                    Vector3 back = -(Quaternion.Euler(0, target.Yaw, 0) * Vector3.forward);
                    Vector3 want = p + Vector3.up * 3.6f + back * 2.2f;
                    want.y = Mathf.Max(want.y, 1.5f);
                    transform.position = want;
                    transform.rotation = Quaternion.LookRotation(p + Vector3.down * 3f - want, -back);
                    fovTarget = 72f;
                    shake = Mathf.Max(shake, 0.04f);
                    break;
                }
                case Mode.Ending:
                {
                    Vector3 toCam = transform.position - p;
                    if (toCam.magnitude > 14f) transform.position = p + toCam.normalized * 14f;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(p - transform.position), 1f - Mathf.Exp(-6f * dt));
                    fovTarget = 58f;
                    break;
                }
            }

            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovTarget, 1f - Mathf.Exp(-4f * dt));

            if (shake > 0.001f)
            {
                float t = Time.time * 25f;
                transform.position += transform.rotation * new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, 0) * shake * 2f;
                shake = Mathf.MoveTowards(shake, 0f, dt * 0.8f);
            }
        }

        /// <summary>
        /// Kiwinin bu karedeki yer değiştirmesi hızıyla açıklanamıyorsa (kayadan dışarı itilme, duvardan sıyrılma) farkı
        /// ofsete alır ve ofseti kısa sürede sıfıra indirir: kamera zıplamaz, yumuşakça yetişir. Uzun sıçramalar (ışınlanma) olduğu gibi geçer.
        /// </summary>
        Vector3 SmoothJumps(Vector3 raw, float dt)
        {
            if (jumpSmoothTime <= 0f) { hasTargetPos = false; jumpOffset = Vector3.zero; return raw; }
            if (hasTargetPos)
            {
                Vector3 d = raw - lastTargetPos;
                float expected = target.Velocity.magnitude * Time.deltaTime * 1.5f + 0.25f;
                float dist = d.magnitude;
                if (dist > jumpMaxDistance) jumpOffset = Vector3.zero;   // ışınlanma: kamera doğrudan geçsin
                else if (dist > expected) jumpOffset -= d * (1f - expected / dist); // beklenenin dışındaki kısım emilir
            }
            lastTargetPos = raw;
            hasTargetPos = true;
            jumpOffset = Vector3.Lerp(jumpOffset, Vector3.zero, 1f - Mathf.Exp(-dt * 4f / jumpSmoothTime));
            return raw + jumpOffset;
        }

        static Vector3 Collide(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return to;
            // Sadece büyük geometri (duvar, zemin, platform) kamerayı iter; tezgâh/enkaz gibi küçükler değil.
            float best = len;
            var hits = Physics.SphereCastAll(from, 0.25f, d / len, len, Mask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (h.collider.bounds.size.magnitude > 6f && h.distance < best) best = h.distance;
            return best < len ? from + d / len * Mathf.Max(0.4f, best - 0.1f) : to;
        }
    }
}
