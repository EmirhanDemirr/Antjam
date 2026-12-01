using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Tek bir düşen meteor kiwinin hareketi. Zemine çarpınca (ya da oyuncunun çok altına inince)
    /// durur; meteor efekti ve kiwi yavaş yavaş söner, sonra obje silinir.
    /// </summary>
    public class MeteorKiwi : MonoBehaviour
    {
        [Tooltip("Düştükten sonra efektin sönme süresi (sn)")]
        public float fadeDuration = 2.5f;

        FallingKiwis owner;
        Vector3 center;
        float endY, speed, swirl, tumble;
        Vector3 spinAxis;
        MeteorFx fx;
        Vector3 baseScale;
        bool fading;
        float fadeT;

        public void Init(FallingKiwis o, Vector3 c, float end, float spd, float sw, float tb)
        {
            owner = o; center = c; endY = end; speed = spd; swirl = sw; tumble = tb;
            spinAxis = Random.onUnitSphere;
            fx = GetComponentInChildren<MeteorFx>();
            baseScale = transform.localScale;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (fading) { UpdateFade(dt); return; }

            // Girdabın ekseni etrafında hafifçe dönerek, hafif çapraz düş
            Vector3 from = transform.position;
            Vector3 p = center + Quaternion.Euler(0f, swirl * dt, 0f) * (from - center);
            p += Vector3.down * speed * dt;

            // Zemine çarpma: kiwinin kendi çarpıştırıcıları kapalı, tetikleyicileri yok say
            Vector3 step = p - from;
            if (Physics.Raycast(from, step.normalized, out var hit, step.magnitude + 0.3f, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null) // oyuncu kiwi gibi hareketli objelere değil, zemine
            {
                transform.position = hit.point + hit.normal * 0.3f;
                StartFade();
                return;
            }

            transform.position = p;
            transform.Rotate(spinAxis, tumble * dt, Space.World);

            if (p.y < endY || p.y < center.y + 1f) StartFade();
        }

        void StartFade()
        {
            fading = true;
            fadeT = 0f;
        }

        void UpdateFade(float dt)
        {
            fadeT += dt;
            float k = 1f - Mathf.Clamp01(fadeT / Mathf.Max(0.05f, fadeDuration));
            float e = k * k; // sona doğru yumuşak sönsün
            if (fx != null) fx.intensity = e;
            // Kiwi de küçülerek kaybolsun (ani kaybolmasın)
            transform.localScale = baseScale * Mathf.Lerp(0f, 1f, Mathf.SmoothStep(0f, 1f, k));
            // Kuyruğun kalanı da solsun diye biraz daha bekle
            if (fadeT > fadeDuration + 0.5f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (owner != null) owner.OnMeteorGone();
        }
    }
}
