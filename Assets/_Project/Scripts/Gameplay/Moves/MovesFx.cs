using System.Collections;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// The feel of the moves: field-of-view punch, hit-stop, screen flash, the sonic shock ring, debris fragments,
    /// speed lines. Everything is made in code at runtime (no assets, nothing in the scene).
    /// </summary>
    public sealed class MovesFx : MonoBehaviour
    {
        /// <summary>White flash over the screen, 0..1, fading by itself (drawn by MovesHud).</summary>
        public static float FlashAlpha { get; private set; }

        static MovesFx s_runner;
        static Material s_material;
        static bool s_hitStopping;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_runner = null; s_material = null; s_hitStopping = false; FlashAlpha = 0f; }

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

        void Update()
        {
            if (FlashAlpha > 0f) FlashAlpha = Mathf.MoveTowards(FlashAlpha, 0f, Time.unscaledDeltaTime * 2.2f);
        }

        void OnDestroy()
        {
            if (s_hitStopping && Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
            s_hitStopping = false;
        }

        public static void Flash(float alpha) { FlashAlpha = Mathf.Max(FlashAlpha, Mathf.Clamp01(alpha)); }

        /// <summary>Kicks the camera's field of view open; the camera rig eases it back by itself.</summary>
        public static void FovPunch(float degrees)
        {
            var camera = Camera.main;
            if (camera == null) return;
            camera.fieldOfView = Mathf.Min(112f, camera.fieldOfView + degrees);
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

        // ------------------------------------------------------------------ shock ring

        /// <summary>Two rings that race outward from the burst, across the direction of flight.</summary>
        public static void ShockRing(Vector3 position, Vector3 direction, float radius)
        {
            Runner.StartCoroutine(Runner.RingRoutine(position, direction, radius, 0f, 0.55f, 0.9f));
            Runner.StartCoroutine(Runner.RingRoutine(position, direction, radius * 0.6f, 0.08f, 0.5f, 0.5f));
        }

        IEnumerator RingRoutine(Vector3 position, Vector3 direction, float radius, float delay, float seconds, float width)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var go = new GameObject("ShockRing");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction.sqrMagnitude > 0.01f ? direction : Vector3.forward));
            var line = go.AddComponent<LineRenderer>();
            const int points = 64;
            line.useWorldSpace = false; line.loop = true; line.positionCount = points;
            line.sharedMaterial = Material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.numCornerVertices = 2;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float r = Mathf.Lerp(0.8f, radius, 1f - (1f - k) * (1f - k));
                for (int i = 0; i < points; i++)
                {
                    float a = i * Mathf.PI * 2f / points;
                    line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                }
                line.widthMultiplier = Mathf.Lerp(width, 0.04f, k);
                var c = new Color(1f, 1f, 1f, (1f - k) * 0.85f);
                line.startColor = line.endColor = c;
                yield return null;
            }
            Destroy(go);
        }

        // ------------------------------------------------------------------ fragments

        /// <summary>A piece of debris coming apart.</summary>
        public static void Fragments(Vector3 position, Vector3 direction, Color color, float size)
        {
            var go = new GameObject("Fragments");
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 13f);
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.12f, size * 0.12f), Mathf.Max(0.3f, size * 0.32f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(color * 0.8f, Color.Lerp(color, Color.white, 0.5f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = Mathf.Max(0.3f, size * 0.5f);
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // thrown along the flight, like the thing that hit it
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = direction.x * 6f; velocity.y = direction.y * 6f; velocity.z = direction.z * 6f;
            ps.Emit(22);
            ps.Play();
            Destroy(go, 2f);
        }

        // ------------------------------------------------------------------ speed lines

        ParticleSystem _lines;
        KiwiMoves _moves;

        /// <summary>Streaks rushing past the camera at speed.</summary>
        public static void EnsureSpeedLines(KiwiMoves moves)
        {
            var runner = Runner;
            runner._moves = moves;
            if (runner._lines != null) return;
            var go = new GameObject("SpeedLines");
            go.transform.SetParent(runner.transform, false);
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
            shape.rotation = new Vector3(0f, 0f, 0f); shape.position = new Vector3(0f, 0f, 9f);
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0f; velocity.y = 0f; velocity.z = -34f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.07f; renderer.lengthScale = 1f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            runner._lines = ps;
        }

        void LateUpdate()
        {
            if (_lines == null) return;
            var camera = Camera.main;
            float rate = 0f;
            if (camera != null && _moves != null && _moves.Kiwi != null && _moves.Kiwi.CurrentMode == Antjam.Flight.KiwiController.Mode.Air)
            {
                _lines.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                rate = Mathf.InverseLerp(20f, 42f, _moves.Airspeed) * 90f;
            }
            var emission = _lines.emission;
            emission.rateOverTime = rate;
        }
    }
}
