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

        [Header("FOV")]
        public float baseFov = 62f, maxFov = 86f;
        public float fovSpeedMin = 6f, fovSpeedMax = 35f;

        [Header("Sarsıntı")]
        public float turbulenceShake = 0.07f;

        public Mode CurrentMode { get; private set; } = Mode.Follow;

        Camera cam;
        Vector3 smoothFwd = Vector3.forward;
        float smoothRoll, shake, designerAngle, introAngle;
        const int Mask = ~(1 << 2);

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
            if (m == Mode.Follow) smoothFwd = Quaternion.Euler(0, target.Yaw, 0) * Vector3.forward;
            if (m == Mode.Intro) introAngle = 30f;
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
                    bool air = target.CurrentMode == KiwiController.Mode.Air;
                    Vector3 yawFwd = Quaternion.Euler(0, target.Yaw, 0) * Vector3.forward;
                    Vector3 desired = yawFwd;
                    if (air)
                    {
                        Vector3 v = target.Velocity;
                        desired = v.magnitude > 2f ? Vector3.Slerp(target.transform.forward, v.normalized, 0.5f) : target.transform.forward;
                        fovTarget = Mathf.Lerp(baseFov, maxFov, Mathf.InverseLerp(fovSpeedMin, fovSpeedMax, v.magnitude));
                    }
                    smoothFwd = Vector3.Slerp(smoothFwd, desired, 1f - Mathf.Exp(-followSharpness * dt)).normalized;

                    float dist = air ? airDistance : groundDistance;
                    float height = air ? airHeight : groundHeight;
                    Vector3 want = p - smoothFwd * dist + Vector3.up * height;
                    transform.position = Collide(p + Vector3.up * 0.3f, want);
                    Vector3 lookAt = p + smoothFwd * 3f + Vector3.up * 0.4f;
                    smoothRoll = Mathf.Lerp(smoothRoll, air ? target.Roll * rollFollow : 0f, 1f - Mathf.Exp(-5f * dt));
                    transform.rotation = Quaternion.LookRotation(lookAt - transform.position) * Quaternion.Euler(0, 0, -smoothRoll);
                    if (air) shake = Mathf.Max(shake, target.Turbulence * turbulenceShake);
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
                    introAngle += 12f * dt;
                    Vector3 want = p + Quaternion.Euler(0, introAngle, 0) * new Vector3(0, 0, -8f) + Vector3.up * 3f;
                    want.y = Mathf.Max(want.y, 1.2f);
                    transform.position = want;
                    transform.LookAt(p);
                    fovTarget = 55f;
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
