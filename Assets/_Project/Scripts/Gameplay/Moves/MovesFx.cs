using System.Collections;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// The feel of the moves, all made in code at runtime (no art assets, nothing placed in a scene):
    ///   - speed: streaks past the camera, trails from the wing tips, and as the speed nears the sonic threshold a
    ///     yellow charge gathering around the kiwi with a pressure ring ahead of it;
    ///   - sonic burst: yellow shock rings, a shower of sparks, a warm flash;
    ///   - impacts: dust and sparks thrown off the surface, a ring, a flash, a kick of the camera, a blink of
    ///     stopped time;
    ///   - small things: puffs from the wing beats, a spray when a wind ring is passed, debris fragments.
    /// </summary>
    public sealed class MovesFx : MonoBehaviour
    {
        public const string GlowResourcesName = "MovesFxGlow";
        public const string SoftResourcesName = "MovesFxSoft";
        public static readonly Color Energy = new Color(1f, 0.82f, 0.22f, 1f);
        public static readonly Color Teal = new Color(0.55f, 1f, 0.9f, 1f);

        /// <summary>Flash over the screen, 0..1, fading by itself, and its colour (drawn by MovesHud).</summary>
        public static float FlashAlpha { get; private set; }
        public static Color FlashColor { get; private set; } = Color.white;

        static MovesFx s_runner;
        static Material s_material, s_glow, s_soft;
        static bool s_hitStopping;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_runner = null; s_material = null; s_glow = null; s_soft = null; s_hitStopping = false; FlashAlpha = 0f; FlashColor = Color.white; }

        static MovesFx Runner
        {
            get
            {
                if (s_runner == null)
                {
                    var go = new GameObject("[Moves] Fx");
                    s_runner = go.AddComponent<MovesFx>();
                }
                return s_runner;
            }
        }

        /// <summary>Unlit, vertex-coloured, always in a build.</summary>
        public static Material Material
        {
            get
            {
                if (s_material == null) s_material = new Material(Shader.Find("Sprites/Default")) { name = "MovesFx" };
                return s_material;
            }
        }

        /// <summary>Additive soft dot: light that adds up. Falls back to the plain material if the asset is missing.</summary>
        public static Material Glow
        {
            get
            {
                if (s_glow == null) s_glow = Resources.Load<Material>(GlowResourcesName);
                return s_glow != null ? s_glow : Material;
            }
        }

        /// <summary>Soft round dot, not additive: dust. Falls back to the plain material if the asset is missing.</summary>
        public static Material Soft
        {
            get
            {
                if (s_soft == null) s_soft = Resources.Load<Material>(SoftResourcesName);
                return s_soft != null ? s_soft : Material;
            }
        }

        void Update()
        {
            if (FlashAlpha > 0f) FlashAlpha = Mathf.MoveTowards(FlashAlpha, 0f, Time.unscaledDeltaTime * 2.2f);
        }

        void OnDestroy()
        {
            if (s_hitStopping && Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
            s_hitStopping = false;
        }

        public static void Flash(float alpha) { Flash(alpha, Color.white); }

        public static void Flash(float alpha, Color color)
        {
            alpha = Mathf.Clamp01(alpha);
            if (alpha < FlashAlpha) return;
            FlashAlpha = alpha;
            FlashColor = color;
        }

        /// <summary>Kicks the camera's field of view open; the camera rig eases it back by itself.</summary>
        public static void FovPunch(float degrees)
        {
            if (Camera.main == null) return;
            // (Emir) tek karede açılmak yerine ~0,08 sn'de açılır: çarpışmalarda görüntü kesilmiş gibi zıplamasın
            Runner.StartCoroutine(Runner.FovPunchRoutine(degrees));
        }

        IEnumerator FovPunchRoutine(float degrees)
        {
            const float rise = 0.08f;
            float t = 0f, given = 0f;
            while (t < rise)
            {
                t += Time.unscaledDeltaTime;
                var camera = Camera.main;
                if (camera == null) yield break;
                float add = degrees * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / rise)) - given;
                given += add;
                camera.fieldOfView = Mathf.Min(112f, camera.fieldOfView + add);
                yield return null;
            }
        }

        const float HitStopScale = 0.05f;

        /// <summary>Freezes the game for a blink, so a hit can be felt. Does nothing while the game is paused.</summary>
        public static void HitStop(float seconds)
        {
            if (s_hitStopping || Time.timeScale < 0.9f) return;
            Runner.StartCoroutine(Runner.HitStopRoutine(seconds));
        }

        IEnumerator HitStopRoutine(float seconds)
        {
            s_hitStopping = true;
            Time.timeScale = HitStopScale;
            yield return new WaitForSecondsRealtime(seconds);
            // only undo our own slow-down: a pause that came in meanwhile stays
            if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
            s_hitStopping = false;
        }

        // ------------------------------------------------------------------ rings

        /// <summary>A ring racing outward, facing along a direction.</summary>
        public static void Ring(Vector3 position, Vector3 facing, float radius, float seconds, float width, Color color, float delay = 0f)
        {
            Runner.StartCoroutine(Runner.RingRoutine(position, facing, radius, delay, seconds, width, color));
        }

        IEnumerator RingRoutine(Vector3 position, Vector3 facing, float radius, float delay, float seconds, float width, Color color)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var go = new GameObject("Ring");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing : Vector3.forward));
            var line = go.AddComponent<LineRenderer>();
            const int points = 64;
            line.useWorldSpace = false; line.loop = true; line.positionCount = points;
            line.sharedMaterial = Glow;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.numCornerVertices = 2;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float r = Mathf.Lerp(0.6f, radius, 1f - (1f - k) * (1f - k));
                for (int i = 0; i < points; i++)
                {
                    float a = i * Mathf.PI * 2f / points;
                    line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                }
                line.widthMultiplier = Mathf.Lerp(width, 0.05f, k);
                var c = Color.Lerp(color, Color.white, k * 0.5f);
                c.a = (1f - k) * (1f - k);
                line.startColor = line.endColor = c;
                yield return null;
            }
            Destroy(go);
        }

        // ------------------------------------------------------------------ bursts of particles

        /// <summary>
        /// A one-shot spray. direction and spread (0 = a jet, 1 = half a sphere, above 1 = all around) say where it
        /// goes; stretch turns the dots into streaks along their flight (sparks).
        /// </summary>
        public static void Spray(Vector3 position, Vector3 direction, float spread, Color from, Color to, int count,
                                 float speedMin, float speedMax, float sizeMin, float sizeMax, float lifeMin, float lifeMax,
                                 float gravity, bool stretch, bool glow = true, Vector3 drift = default, bool chunks = false,
                                 float shapeRadius = -1f)
        {
            var go = new GameObject("Spray");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction.sqrMagnitude > 0.01f ? direction : Vector3.up));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(from, to);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(8, count);
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape;
            if (spread > 1f) { shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.3f; }
            else { shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = Mathf.Lerp(4f, 85f, Mathf.Clamp01(spread)); shape.radius = 0.15f; }
            if (shapeRadius >= 0f) shape.radius = Mathf.Max(0.001f, shapeRadius);
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var shrink = ps.sizeOverLifetime; shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
            if (drift != default)
            {
                var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = drift.x; velocity.y = drift.y; velocity.z = drift.z;
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = glow ? Glow : chunks ? Material : Soft;   // chunks are hard-edged squares
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (stretch) { renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.velocityScale = 0.045f; renderer.lengthScale = 1.5f; }
            ps.Emit(count);
            ps.Play();
            Destroy(go, lifeMax + 0.5f);
        }

        /// <summary>A piece of debris coming apart.</summary>
        /// <summary>
        /// (Emirhan) Gagalama: küçük bir alanı gagalarız — gaga ucundan birkaç minik yuvarlak kırıntı sıçrar ve hemen düşer,
        /// yanında küçük bir toz puf'u. small: boşa gagalama (daha da az).
        /// </summary>
        public static void PeckBits(Vector3 position, Vector3 direction, Color color, bool small = false)
        {
            int n = small ? 5 : 9;
            Spray(position, direction, 0.75f, color, Color.Lerp(color, Color.white, 0.35f), n, 0.8f, small ? 1.6f : 2.4f,
                  0.02f, small ? 0.04f : 0.06f, 0.25f, 0.5f, 1.4f, false, false, default, false, 0.03f);
            Spray(position, Vector3.up, 1.2f, new Color(1f, 1f, 1f, 0.35f), new Color(0.85f, 0.85f, 0.85f, 0.2f), small ? 2 : 3,
                  0.2f, 0.6f, 0.06f, small ? 0.1f : 0.16f, 0.3f, 0.55f, 0f, false, false, default, false, 0.04f);
        }

        public static void Fragments(Vector3 position, Vector3 direction, Color color, float size)
        {
            Spray(position, direction, 2f, color * 0.8f, Color.Lerp(color, Color.white, 0.5f), 22, 4f, 13f,
                  Mathf.Max(0.12f, size * 0.12f), Mathf.Max(0.3f, size * 0.32f), 0.6f, 1.3f, 1.2f, false, false, direction * 6f, true);
            Spray(position, direction, 2f, Energy, Color.white, 14, 10f, 24f, 0.05f, 0.1f, 0.2f, 0.45f, 0.4f, true);
        }

        /// <summary>The sonic burst: yellow shock rings across the flight, sparks thrown all around, a warm flash.</summary>
        public static void SonicBurst(Vector3 position, Vector3 direction, float radius)
        {
            Ring(position, direction, radius, 0.6f, 1.4f, Energy);
            Ring(position, direction, radius * 0.62f, 0.5f, 0.8f, Color.white, 0.07f);
            Ring(position + direction * 2f, direction, radius * 0.35f, 0.4f, 0.5f, Energy, 0.14f);
            Spray(position, direction, 2f, Energy, Color.white, 80, 16f, 48f, 0.06f, 0.14f, 0.3f, 0.7f, 0f, true);
            Spray(position, -direction, 0.35f, Energy, new Color(1f, 0.55f, 0.15f, 1f), 40, 6f, 20f, 0.25f, 0.6f, 0.35f, 0.7f, 0f, false);
            Flash(0.6f, Color.Lerp(Color.white, Energy, 0.45f));
        }

        /// <summary>
        /// Hitting something hard: dust and sparks off the surface, a ring on it, a flash, a kick of the camera and,
        /// from a medium hit up, a blink of stopped time. power 0..1.
        /// </summary>
        public static void Impact(Vector3 point, Vector3 normal, float power, CameraRig rig, bool hitStop)
        {
            power = Mathf.Clamp01(power);
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            // a hot core at the point of contact, sparks flying off the surface, pale dust behind them
            Spray(point + normal * 0.2f, normal, 0f, Color.white, Energy, 2, 0f, 0.5f, 1.6f + 3.2f * power, 2.4f + 4f * power, 0.1f, 0.18f, 0f, false);
            Spray(point, normal, 1f, Energy, new Color(1f, 0.5f, 0.15f, 1f), 16 + Mathf.RoundToInt(54f * power), 9f, 20f + 32f * power,
                  0.07f, 0.2f, 0.3f, 0.7f, 0.9f, true);
            Spray(point, normal, 0.6f, Color.white, Energy, 6 + Mathf.RoundToInt(14f * power), 3f, 9f + 10f * power,
                  0.12f, 0.3f, 0.35f, 0.8f, 1.6f, false);
            Spray(point, normal, 0.85f, new Color(1f, 1f, 1f, 0.75f), new Color(0.8f, 0.8f, 0.8f, 0.6f), 8 + Mathf.RoundToInt(18f * power), 2f, 6f + 10f * power,
                  0.25f, 0.5f + 0.7f * power, 0.5f, 1.1f, 1.2f, false, false);
            Ring(point + normal * 0.15f, normal, 2.5f + 7f * power, 0.32f, 0.35f + 0.7f * power, Color.Lerp(Color.white, Energy, 0.5f));
            Flash(0.14f + 0.36f * power, Color.Lerp(Color.white, Energy, 0.25f));
            FovPunch(4f + 11f * power);
            if (rig != null) rig.Shake(0.3f + 0.8f * power);
            if (hitStop && power > 0.25f) HitStop(0.04f + 0.07f * power);
        }

        /// <summary>Air thrown back by a wing beat.</summary>
        public static void ThrustPuff(Vector3 position, Vector3 backward)
        {
            Spray(position, backward, 0.45f, new Color(1f, 1f, 1f, 0.55f), new Color(1f, 1f, 1f, 0.3f), 6, 2f, 6f, 0.12f, 0.3f, 0.25f, 0.5f, 0f, false);
        }

        /// <summary>Through a wind ring: the air of the ring torn along.</summary>
        public static void RingBurst(Vector3 position, Vector3 axis)
        {
            Spray(position, axis, 0.5f, Teal, Color.white, 36, 10f, 26f, 0.05f, 0.12f, 0.3f, 0.6f, 0f, true);
            Ring(position, axis, 7f, 0.4f, 0.6f, Teal);
        }

        // ------------------------------------------------------------------ what follows the kiwi

        ParticleSystem _lines, _charge;
        TrailRenderer _trailLeft, _trailRight, _trailBody;
        LineRenderer _bow;
        KiwiMoves _moves;
        bool _tipsElsewhere;
        float _nextTipCheck;

        /// <summary>Speed streaks, wing-tip trails and the sonic charge around the kiwi.</summary>
        public static void EnsureSpeedLines(KiwiMoves moves)
        {
            var runner = Runner;
            runner._moves = moves;
            if (runner._lines == null) runner._lines = runner.BuildSpeedLines();
            if (runner._trailLeft == null && moves != null)
            {
                var kiwi = moves.transform;
                runner._trailLeft = BuildTrail(kiwi, "TrailLeft", 0.3f, 0.16f);
                runner._trailRight = BuildTrail(kiwi, "TrailRight", 0.3f, 0.16f);
                runner._trailBody = BuildTrail(kiwi, "TrailBody", 0.45f, 0.5f);
                runner._charge = BuildCharge(kiwi);
                runner._bow = runner.BuildBow();
            }
        }

        ParticleSystem BuildSpeedLines()
        {
            var go = new GameObject("SpeedLines");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = 0.35f;
            main.startSpeed = 0f;
            main.startSize = 0.035f;
            main.startColor = new Color(1f, 1f, 1f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 200;
            var emission = ps.emission; emission.rateOverTime = 0f;
            // a hollow tube around the view: the middle of the screen stays clear
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Donut; shape.radius = 2.6f; shape.donutRadius = 0.9f;
            shape.position = new Vector3(0f, 0f, 9f);
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0f; velocity.y = 0f; velocity.z = -34f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.07f; renderer.lengthScale = 1f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static TrailRenderer BuildTrail(Transform kiwi, string name, float seconds, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(kiwi, false);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = seconds;
            trail.minVertexDistance = 0.2f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.widthMultiplier = width;
            trail.sharedMaterial = Glow;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        static ParticleSystem BuildCharge(Transform kiwi)
        {
            var go = new GameObject("SonicCharge");
            go.transform.SetParent(kiwi, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(Energy, Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = ps.emission; emission.rateOverTime = 0f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.75f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Glow;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f; renderer.lengthScale = 1.5f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        LineRenderer BuildBow()
        {
            var go = new GameObject("PressureRing");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            const int points = 40;
            line.useWorldSpace = false; line.loop = true; line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
            }
            line.sharedMaterial = Glow;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        void LateUpdate()
        {
            if (_lines == null) return;
            var camera = Camera.main;
            var kiwi = _moves != null ? _moves.Kiwi : null;
            bool flying = kiwi != null && kiwi.CurrentMode == KiwiController.Mode.Air && kiwi.HasWings;
            float speed = flying ? _moves.Airspeed : 0f;

            // streaks past the camera
            float rate = 0f;
            if (camera != null && flying)
            {
                _lines.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                rate = Mathf.InverseLerp(20f, 42f, speed) * 90f;
            }
            var emission = _lines.emission;
            emission.rateOverTime = rate;

            if (_trailLeft == null) return;
            if (kiwi == null) { _bow.enabled = false; return; }

            float charge = flying ? _moves.SonicCharge : 0f;
            float after = flying ? _moves.StrikeWindow01 : 0f;      // the glow that stays after a burst
            float heat = Mathf.Max(charge, after);
            bool folded = kiwi.Tuck > 0.5f;

            // wing-tip trails with the wings spread, one thick trail from the body in a dive
            float span = Mathf.Clamp(kiwi.Stats.span, 0.8f, 3.6f) * 0.5f;
            _trailLeft.transform.localPosition = new Vector3(-span, 0.16f, -0.1f);
            _trailRight.transform.localPosition = new Vector3(span, 0.16f, -0.1f);
            _trailBody.transform.localPosition = new Vector3(0f, 0.1f, -0.3f);
            bool fast = flying && speed > 17f;
            // another component may already draw the wing-tip trails (WingTipTrails follows the real wing tips):
            // then these stay off, and only the dive trail and the sonic charge are drawn here
            if (Time.unscaledTime >= _nextTipCheck) { _nextTipCheck = Time.unscaledTime + 1f; _tipsElsewhere = kiwi.GetComponent("WingTipTrails") != null; }
            _trailLeft.emitting = _trailRight.emitting = fast && !folded && !_tipsElsewhere;
            _trailBody.emitting = flying && folded && speed > 14f || after > 0f;
            Color tip = Color.Lerp(new Color(1f, 1f, 1f, 0.7f * Mathf.InverseLerp(17f, 28f, speed)), Energy, heat);
            Color end = new Color(tip.r, tip.g, tip.b, 0f);
            _trailLeft.startColor = _trailRight.startColor = tip; _trailLeft.endColor = _trailRight.endColor = end;
            Color body = Color.Lerp(new Color(1f, 1f, 1f, 0.3f), Energy, heat);
            _trailBody.startColor = body; _trailBody.endColor = new Color(body.r, body.g, body.b, 0f);
            _trailBody.widthMultiplier = 0.35f + 0.6f * heat;
            _trailLeft.widthMultiplier = _trailRight.widthMultiplier = 0.14f + 0.2f * heat;

            // the charge: sparks streaming back off the kiwi, more and faster as the burst comes closer
            Vector3 v = kiwi.Velocity;
            Vector3 direction = v.sqrMagnitude > 1f ? v.normalized : kiwi.transform.forward;
            var chargeEmission = _charge.emission;
            chargeEmission.rateOverTime = heat > 0.02f ? 20f + 200f * heat * heat : 0f;
            var drift = _charge.velocityOverLifetime;
            Vector3 back = -direction * (6f + 14f * heat);
            drift.x = back.x; drift.y = back.y; drift.z = back.z;

            // the air piling up ahead: a ring that tightens and brightens until it breaks
            if (charge > 0.03f)
            {
                _bow.enabled = true;
                float wobble = 1f + 0.06f * Mathf.Sin(Time.time * (20f + 40f * charge));
                float radius = Mathf.Lerp(2.4f, 1.1f, charge) * wobble;
                _bow.transform.SetPositionAndRotation(kiwi.transform.position + direction * Mathf.Lerp(2.2f, 1.2f, charge), Quaternion.LookRotation(direction));
                _bow.transform.localScale = new Vector3(radius, radius, 1f);
                _bow.widthMultiplier = 0.05f + 0.22f * charge;
                var c = Color.Lerp(Color.white, Energy, 0.4f + 0.6f * charge);
                c.a = charge * charge;
                _bow.startColor = _bow.endColor = c;
            }
            else _bow.enabled = false;
        }
    }
}
