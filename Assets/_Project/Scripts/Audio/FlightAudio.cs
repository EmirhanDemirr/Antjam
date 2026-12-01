using GameAudioToolkit;
using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>What the flight code tells the audio about the player, once per physics step.</summary>
    public struct FlightAudioState
    {
        /// <summary>World position of the player.</summary>
        public Vector3 position;
        /// <summary>World velocity of the player (m/s).</summary>
        public Vector3 velocity;
        /// <summary>Wind velocity at the player's position (m/s). Zero if there is no wind.</summary>
        public Vector3 wind;
        /// <summary>How rough the air is here, 0..1.</summary>
        public float turbulence;
        /// <summary>True while standing on the ground.</summary>
        public bool grounded;
        /// <summary>0 = wings spread, 1 = folded for a dive (Shift). Leave 0 if the game has no such thing.</summary>
        public float dive;
        /// <summary>Roll, -1 (left wing down) .. 1 (right wing down). 0 if unknown.</summary>
        public float bank;
    }

    /// <summary>Ids of the one-shot sounds. A sound plays once a clip with that name is in Assets/_Project/Audio/SFX.</summary>
    public static class Sfx
    {
        public const string WingOpen = "wing_open", WingClose = "wing_close", WingStall = "wing_stall",
            WingCrack = "wing_crack", WingBreak = "wing_break", WingFlap = "wing_flap";
        public const string KiwiLand = "kiwi_land", KiwiStep = "kiwi_step", KiwiHit = "kiwi_hit",
            KiwiHappy = "kiwi_happy", KiwiScared = "kiwi_scared", KiwiEffort = "kiwi_effort";
        public const string CraftOpen = "craft_open", CraftClose = "craft_close", CraftPointGrab = "craft_point_grab",
            CraftPointDrop = "craft_point_drop", CraftMaterial = "craft_material", CraftBuild = "craft_build";
        public const string PickupWood = "pickup_wood", PickupMetal = "pickup_metal", PickupFabric = "pickup_fabric";
        public const string UiHover = "ui_hover", UiClick = "ui_click", UiBack = "ui_back";
        public const string Checkpoint = "checkpoint", Escape = "escape_stinger", Player1Hit = "player1_hit";
    }

    /// <summary>
    /// The game's door to the audio. Everything is static and safe to call from anywhere, with or without sounds
    /// in the project; nothing needs to be placed in a scene.
    /// <code>
    /// // flight controller, in FixedUpdate:
    /// FlightAudio.Report(new FlightAudioState { position = rb.position, velocity = rb.linearVelocity,
    ///     wind = wind, turbulence = turbulence01, grounded = grounded });
    /// // crafting table, when the wing is built:
    /// FlightAudio.SetWing(wood: 0.4f, metal: 0.2f, fabric: 0.4f);
    /// // moments:
    /// FlightAudio.Flap();   FlightAudio.Play(Sfx.CraftBuild);   FlightAudio.SetCrafting(true);
    /// </code>
    /// Or with no code at all: put a FlightAudioProbe on the player's Rigidbody.
    /// </summary>
    public static class FlightAudio
    {
        /// <summary>Optional: the game's wind field (world position -> wind velocity, m/s). Used by the whistling
        /// rocks and by FlightAudioProbe.</summary>
        public static System.Func<Vector3, Vector3> WindAt;

        /// <summary>User volumes, 0..1 (options menu).</summary>
        public static float WindVolume = 1f, MusicVolume = 1f, SfxVolume = 1f;

        /// <summary>For tests and the sandbox: when set, these values are used instead of the reported state.</summary>
        public static WindSynthCore.Params? Override;
        /// <summary>For tests and the sandbox: altitude 0..1 instead of the one from the position. Negative = off.</summary>
        public static float OverrideAltitude = -1f;

        // what was last reported (read by the director)
        internal static FlightAudioState State;
        internal static float ReportTime = -100f;
        internal static bool HasReport;
        internal static float Wood = 0.34f, Metal = 0.33f, Fabric = 0.33f, Damage;
        internal static float BottomY, TopY = 100f;
        internal static bool HasAltitudeRange, Crafting, MusicWanted;
        internal static float PendingFlap;
        /// <summary>Wing load at the last report: acceleration beyond 1 g, in m/s².</summary>
        internal static float WingLoad;
        static float s_reportGameTime = -100f;

        // what the audio made of it (0..1), for UI, VFX or debugging
        public static float Speed01 { get; internal set; }
        public static float Vortex01 { get; internal set; }
        public static float Altitude01 { get; internal set; }
        public static int ReportCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            WindAt = null; Override = null; OverrideAltitude = -1f;
            WindVolume = MusicVolume = SfxVolume = 1f;
            State = default; ReportTime = -100f; HasReport = false;
            Wood = 0.34f; Metal = 0.33f; Fabric = 0.33f; Damage = 0f;
            BottomY = 0f; TopY = 100f; HasAltitudeRange = false; Crafting = false; MusicWanted = false; PendingFlap = 0f; WingLoad = 0f; s_reportGameTime = -100f;
            Speed01 = Vortex01 = Altitude01 = 0f; ReportCount = 0;
        }

        /// <summary>The player's flight state. Call once per physics step (or per frame).</summary>
        public static void Report(in FlightAudioState state)
        {
            // how hard the wing is being bent: the acceleration it has to supply beyond carrying the bird (1 g).
            // Measured here, from one report to the next, so it does not depend on the frame rate.
            float dt = Time.time - s_reportGameTime;
            if (HasReport && dt > 1e-4f && dt < 0.25f && !state.grounded)
            {
                Vector3 acceleration = (state.velocity - State.velocity) / dt;
                WingLoad = Mathf.Max(0f, (acceleration - Physics.gravity).magnitude - Physics.gravity.magnitude);
            }
            else if (dt > 1e-4f) WingLoad = 0f;
            if (dt > 1e-4f) s_reportGameTime = Time.time;
            State = state;
            ReportTime = Time.unscaledTime;
            HasReport = true;
            ReportCount++;
        }

        /// <summary>Shares of the materials in the wing (any scale: 40, 20, 40 or 0.4, 0.2, 0.4).</summary>
        public static void SetWing(float wood, float metal, float fabric)
        {
            wood = Mathf.Max(0f, wood); metal = Mathf.Max(0f, metal); fabric = Mathf.Max(0f, fabric);
            float sum = wood + metal + fabric;
            if (sum <= 0f) return;
            Wood = wood / sum; Metal = metal / sum; Fabric = fabric / sum;
        }

        /// <summary>Wing damage, 0 (new) .. 1 (about to fall apart).</summary>
        public static void SetDamage(float damage01) { Damage = Mathf.Clamp01(damage01); }

        /// <summary>World heights of the pit's floor and of the exit: the music opens up between them.</summary>
        public static void SetAltitudeRange(float bottomY, float topY)
        {
            BottomY = bottomY; TopY = Mathf.Max(bottomY + 0.01f, topY); HasAltitudeRange = true;
        }

        /// <summary>At the crafting table (or in a menu): the wind steps back, the crafting music layer comes in.</summary>
        public static void SetCrafting(bool on) { Crafting = on; }

        /// <summary>One wing beat. strength 0..1.5.</summary>
        public static void Flap(float strength = 1f)
        {
            PendingFlap = Mathf.Max(PendingFlap, Mathf.Clamp(strength, 0.05f, 1.5f));
            Play(Sfx.WingFlap);
        }

        /// <summary>Starts the adaptive music (it also starts by itself with the first Report).</summary>
        public static void StartMusic() { MusicWanted = true; }
        public static void StopMusic() { MusicWanted = false; }

        /// <summary>True if a sound with this id exists.</summary>
        public static bool Has(string id)
        {
            var library = GameAudio.Library;
            return library != null && library.Find(id) != null;
        }

        /// <summary>Plays a one-shot (2D). Nothing happens, and nothing is logged, if the sound is not there yet.</summary>
        public static AudioHandle Play(string id, float volume = 1f)
        {
            var library = GameAudio.Library;
            var e = library != null ? library.Find(id) : null;
            if (e == null) return default;
            var handle = GameAudio.Play(e);
            float v = volume * SfxVolume;
            if (!Mathf.Approximately(v, 1f)) handle.SetVolume(v);
            return handle;
        }

        /// <summary>Plays a one-shot at a place in the world.</summary>
        public static AudioHandle Play(string id, Vector3 position, float volume = 1f)
        {
            var library = GameAudio.Library;
            var e = library != null ? library.Find(id) : null;
            if (e == null) return default;
            var handle = GameAudio.Play(e, position);
            float v = volume * SfxVolume;
            if (!Mathf.Approximately(v, 1f)) handle.SetVolume(v);
            return handle;
        }

        /// <summary>The player hit something. speed = impact speed (m/s); quiet below 2, full at 20.</summary>
        public static void Impact(float speed, Vector3 position)
        {
            float v = Mathf.InverseLerp(2f, 20f, speed);
            if (v <= 0f) return;
            Play(Sfx.KiwiHit, position, Mathf.Lerp(0.35f, 1f, v));
        }
    }
}
