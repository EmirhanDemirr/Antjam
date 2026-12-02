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
        /// <summary>The stronger wing beat: the player's own flap (Space), a wall jump. Falls back to wing_flap.</summary>
        public const string WingFlapStrong = "wing_flap_strong";
        public const string KiwiLand = "kiwi_land", KiwiStep = "kiwi_step", KiwiHit = "kiwi_hit",
            KiwiHappy = "kiwi_happy", KiwiScared = "kiwi_scared", KiwiEffort = "kiwi_effort";
        public const string CraftOpen = "craft_open", CraftClose = "craft_close", CraftPointGrab = "craft_point_grab",
            CraftPointDrop = "craft_point_drop", CraftMaterial = "craft_material", CraftBuild = "craft_build";
        public const string PickupWood = "pickup_wood", PickupMetal = "pickup_metal", PickupFabric = "pickup_fabric";
        public const string UiHover = "ui_hover", UiClick = "ui_click", UiBack = "ui_back";
        public const string Checkpoint = "checkpoint", Escape = "escape_stinger", Player1Hit = "player1_hit";
        // the big moments: each has a synthesized version; a recording with this name replaces it
        public const string SonicBurst = "sonic_burst", FalconStrike = "falcon_strike", PullUp = "pull_up", NearMiss = "near_miss",
            Boost = "boost", ComboNote = "combo_note", ComboBreak = "combo_break", Splash = "splash";
        // recordings that play next to the synth, not instead of it
        /// <summary>A strong wing beat: take-off, and the first beat when thrust begins.</summary>
        public const string WingDash = "wing_dash";
        /// <summary>The deep body after a sonic burst or a strike.</summary>
        public const string SonicSub = "sonic_sub";
        /// <summary>The overtones of that sub (made from the same recording): what small speakers can play of it.</summary>
        public const string SonicSubEdge = "sonic_sub_edge";
        // the kiwis' voices (recordings; several takes of one voice are numbered: kiwi_talk_01, kiwi_talk_02 ...)
        /// <summary>A hurt squeak: hits, stuns, broken wings, kiwis bumping into each other.</summary>
        public const string KiwiHurt = "kiwi_hurt";
        /// <summary>A short cute chirp: kiwis chatting, greeting, trading, the player's own joy.</summary>
        public const string KiwiTalk = "kiwi_talk";
        /// <summary>Nam nam: the beak at work, gathering wood, scrap and reeds; kiwis pecking.</summary>
        public const string KiwiNam = "kiwi_nam";
        /// <summary>"Viuuu": a kiwi falling past (played by FallWhistles, which bends its pitch as it goes by).</summary>
        public const string KiwiViu = "kiwi_viu";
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
        /// <summary>The fall at the start of a run: the wind is held back, the calm music plays.</summary>
        internal static bool Intro;
        internal static float PendingFlap;
        internal static float SonicCharge;
        /// <summary>True once the game drives these itself; the bridge's own guesses then stay out of the way.</summary>
        internal static bool SonicByGame, NearMissByGame;
        /// <summary>Wing load at the last report: acceleration beyond 1 g, in m/s².</summary>
        internal static float WingLoad;
        static float s_reportGameTime = -100f;
        static float s_impactTime = -100f, s_impactPower;

        // what the audio made of it (0..1), for UI, VFX or debugging
        public static float Speed01 { get; internal set; }
        public static float Vortex01 { get; internal set; }
        public static float Altitude01 { get; internal set; }
        public static int ReportCount { get; private set; }
        /// <summary>0..1 how far the combo has climbed (for the music and for UI).</summary>
        public static float Combo01 { get; private set; }
        public static int ComboStep { get; private set; }
        public static int SonicBurstCount { get; private set; }
        public static int NearMissCount { get; private set; }
        public static int ImpactCount { get; private set; }
        public static int StrikeCount { get; private set; }
        public static int HurtCount { get; private set; }
        public static int TalkCount { get; private set; }
        public static int NamCount { get; private set; }
        public static int ClickCount { get; private set; }
        /// <summary>Recorded wing beats played so far: ordinary ones and strong ones.</summary>
        public static int FlapSoundCount { get; private set; }
        public static int StrongFlapSoundCount { get; private set; }
        /// <summary>True while the player has a wing (SetWing was called and ClearWing was not).</summary>
        public static bool HasWing => Wood + Metal + Fabric > 0.001f;
        /// <summary>Forces a music level (cutscenes, tests). Auto: the game state decides.</summary>
        public static MusicMood Mood = MusicMood.Auto;
        static float s_hurtTime = -100f, s_talkTime = -100f, s_namTime = -100f, s_clickTime = -100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            WindAt = null; Override = null; OverrideAltitude = -1f;
            WindVolume = MusicVolume = SfxVolume = 1f;
            State = default; ReportTime = -100f; HasReport = false;
            Wood = 0.34f; Metal = 0.33f; Fabric = 0.33f; Damage = 0f;
            BottomY = 0f; TopY = 100f; HasAltitudeRange = false; Crafting = false; MusicWanted = false; PendingFlap = 0f; SonicCharge = 0f; SonicByGame = NearMissByGame = false;
            Combo01 = 0f; ComboStep = 0; SonicBurstCount = NearMissCount = ImpactCount = 0; WingLoad = 0f; s_reportGameTime = -100f; s_impactTime = -100f; s_impactPower = 0f; s_subTime = -100f; s_dashTime = -100f;
            Speed01 = Vortex01 = Altitude01 = 0f; ReportCount = 0;
            StrikeCount = HurtCount = TalkCount = NamCount = ClickCount = 0; Mood = MusicMood.Auto;
            FlapSoundCount = StrongFlapSoundCount = 0; Intro = false; s_subDue = -1f;
            s_hurtTime = s_talkTime = s_namTime = s_clickTime = -100f;
            Voiced = null; MostTalkingAtOnce = 0; s_talker = 0; for (int i = 0; i < s_talkers.Length; i++) s_talkers[i] = default;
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

        /// <summary>No wing (not built yet, or broken): the wing layers go silent.</summary>
        public static void ClearWing() { Wood = Metal = Fabric = 0f; }

        /// <summary>Wing damage, 0 (new) .. 1 (about to fall apart).</summary>
        public static void SetDamage(float damage01) { Damage = Mathf.Clamp01(damage01); }

        /// <summary>World heights of the pit's floor and of the exit: the music opens up between them.</summary>
        public static void SetAltitudeRange(float bottomY, float topY)
        {
            BottomY = bottomY; TopY = Mathf.Max(bottomY + 0.01f, topY); HasAltitudeRange = true;
        }

        /// <summary>At the crafting table (or in a menu): the wind steps back, the crafting music layer comes in.</summary>
        public static void SetCrafting(bool on) { Crafting = on; }

        /// <summary>The fall at the start of a run is on (the wind is held back) or over.</summary>
        public static void SetIntro(bool on) { Intro = on; }

        /// <summary>One wing beat. strength 0..1.5: from 0.95 up it is the strong recording, below that one of
        /// the ordinary ones, quieter the weaker the beat.</summary>
        public static void Flap(float strength = 1f)
        {
            strength = Mathf.Clamp(strength, 0.05f, 1.5f);
            PendingFlap = Mathf.Max(PendingFlap, strength);
            float volume = Mathf.Clamp01(0.45f + 0.55f * strength);
            if (strength >= 0.95f && Has(Sfx.WingFlapStrong)) { StrongFlapSoundCount++; Play(Sfx.WingFlapStrong, volume); }
            else if (Has(Sfx.WingFlap)) { FlapSoundCount++; Play(Sfx.WingFlap, volume); }
        }

        // ---------------------------------------------------------------- the big moments

        /// <summary>0..1 how close the speed is to a sonic burst: a rising tension. Set every frame while it builds;
        /// set 0 when it is over. (Until the game calls this, the audio derives it from the airspeed by itself.)</summary>
        public static void SetSonicCharge(float charge01) { SonicByGame = true; SonicCharge = Mathf.Clamp01(charge01); }

        /// <summary>The shock wave: boom, and the wind is knocked out for a moment.</summary>
        public static void SonicBurst(float power = 1f)
        {
            SonicByGame = true;
            SonicCharge = 0f;
            FireSonicBurst(power);
        }

        internal static void FireSonicBurst(float power)
        {
            SonicBurstCount++;
            var settings = FlightAudioSettings.Get();
            var director = FlightAudioDirector.Instance;
            if (director != null && director.Synth != null) director.Synth.Duck(settings.sonicDuck, settings.sonicDuckSeconds);
            // with the recorded sub under it the synthesized boom steps back a little: one low end, not two
            bool sub = Sub(1f);
            PlayMoment(Moment.SonicBurst, Sfx.SonicBurst, power * (sub ? 0.25f : 1f));
        }

        static float s_subTime = -100f, s_dashTime = -100f;

        // the recorded sub: once per moment, even when a burst and a strike come together
        static bool Sub(float volume)
        {
            if (!Has(Sfx.SonicSub)) return false;
            if (Time.unscaledTime - s_subTime < 1.2f) return true;
            s_subTime = Time.unscaledTime;
            // a moment after the crack, so the two do not pile up on the same instant (the output has a ceiling)
            s_subDue = Time.unscaledTime + SubDelay; s_subVolume = volume;
            return true;
        }

        const float SubDelay = 0.1f;
        static float s_subDue = -1f, s_subVolume;

        /// <summary>Called by the director every frame: plays what was put off for a moment.</summary>
        internal static void Tick()
        {
            if (s_subDue < 0f || Time.unscaledTime < s_subDue) return;
            s_subDue = -1f;
            Play(Sfx.SonicSub, s_subVolume);
            Play(Sfx.SonicSubEdge, s_subVolume);
        }

        /// <summary>A strong wing beat (take-off, the start of thrust). Only heard once the recording is there.</summary>
        public static void Dash(float volume = 1f)
        {
            if (Time.unscaledTime - s_dashTime < 0.6f) return;
            s_dashTime = Time.unscaledTime;
            Play(Sfx.WingDash, volume);
        }

        /// <summary>The dive attack leaving: the air being cut. power 0..1 from the dive speed.</summary>
        public static void FalconStrike(float power = 1f)
        {
            StrikeCount++;
            PlayMoment(Moment.FalconStrike, Sfx.FalconStrike, power);
            Sub(0.6f + 0.25f * Mathf.Clamp01(power));
        }

        /// <summary>Pulling out of a dive: squeezed air under the wing, the wing answering.</summary>
        public static void PullUp(float power = 1f)
        {
            PlayMoment(Moment.PullUp, Sfx.PullUp, power);
            var director = FlightAudioDirector.Instance;
            if (director != null && director.Synth != null) { director.Synth.Creak(power); director.Synth.Ping(power * 0.6f); }
        }

        /// <summary>Passing something very close at speed. side: -1 it was on the left, 1 on the right.</summary>
        public static void NearMiss(float side = 0f, float power = 1f) { NearMissByGame = true; FireNearMiss(side, power); }
        internal static void FireNearMiss(float side, float power) { NearMissCount++; PlayMoment(Moment.NearMiss, Sfx.NearMiss, power, side); }

        /// <summary>A wind ring, a slingshot: thrown forward.</summary>
        public static void Boost(float power = 1f) { PlayMoment(Moment.Boost, Sfx.Boost, power); }

        /// <summary>The combo went up to this step (1, 2, 3...): one note higher each time. Also opens the music's
        /// Combo layers.</summary>
        public static void Combo(int step)
        {
            step = Mathf.Max(1, step);
            var settings = FlightAudioSettings.Get();
            ComboStep = step;
            Combo01 = Mathf.Clamp01(step / (float)Mathf.Max(1, settings.comboFullSteps));
            float hz = settings.RockHz(Mathf.Min(step - 1, 14)) * 2f;
            PlayMoment(Moment.ComboNote, Sfx.ComboNote, 1f, (step & 1) == 0 ? 0.6f : -0.6f, hz, Mathf.Pow(2f, settings.RockSemitones(Mathf.Min(step - 1, 14)) / 12f));
        }

        /// <summary>The combo was lost.</summary>
        public static void ComboBreak()
        {
            if (ComboStep <= 0) return;
            float hz = FlightAudioSettings.Get().RockHz(Mathf.Min(ComboStep - 1, 14)) * 2f;
            ComboStep = 0; Combo01 = 0f;
            PlayMoment(Moment.ComboBreak, Sfx.ComboBreak, 1f, 0f, hz);
        }

        /// <summary>The wing gave way.</summary>
        public static void WingBreak() { PlayMoment(Moment.WingBreak, Sfx.WingBreak, 1f); }
        /// <summary>Into the water. power 0..1 from the speed. small: a stroke in the water, not a fall into it
        /// (the synthesized splash only, the recording is kept for the real thing).</summary>
        public static void Splash(float power = 1f, bool small = false)
        {
            if (!small) { PlayMoment(Moment.Splash, Sfx.Splash, power); return; }
            var director = FlightAudioDirector.Instance;
            if (director != null && director.Moments != null) director.Moments.Trigger(Moment.Splash, Mathf.Clamp(power, 0f, 1.5f) * SfxVolume, 0f, 0f);
        }
        /// <summary>Feet on the ground. power 0..1 from the falling speed.</summary>
        public static void Land(float power = 0.5f) { PlayMoment(Moment.Land, Sfx.KiwiLand, power); }

        static void PlayMoment(Moment moment, string id, float power, float side = 0f, float hz = 0f, float recordingPitch = 1f)
        {
            power = Mathf.Clamp(power, 0f, 1.5f);
            if (power <= 0.01f) return;
            bool recorded = Has(id);
            if (recorded)
            {
                var handle = Play(id, Mathf.Clamp01(0.4f + 0.6f * power));
                if (!Mathf.Approximately(recordingPitch, 1f)) handle.SetPitch(recordingPitch);
            }
            if (recorded && FlightAudioSettings.Get().recordingsReplaceSynth) return;
            var director = FlightAudioDirector.Instance;
            if (director != null && director.Moments != null) director.Moments.Trigger(moment, power * SfxVolume, side, hz);
        }

        /// <summary>A kiwi is hurt (the player or another one): a squeak at that place. At most one every 0.35 s.</summary>
        public static bool Hurt(Vector3 position, float volume = 1f)
        {
            float now = Time.unscaledTime;
            if (now - s_hurtTime < 0.35f || !Has(Sfx.KiwiHurt)) return false;
            s_hurtTime = now; s_talkTime = now;   // no happy chirp on top of a squeak
            HurtCount++;
            Play(Sfx.KiwiHurt, position, volume);
            return true;
        }

        /// <summary>A kiwi says something short and cute at that place. minGap: seconds since the last voice.
        /// pitch: 1 = as recorded (an excited kiwi speaks higher). At most voiceMaxAtOnce kiwis talk at once; each
        /// voice that joins is a little quieter than the one before, so a crowd does not clip the output.</summary>
        public static bool Talk(Vector3 position, float volume = 1f, float minGap = 0.3f, float pitch = 1f)
        {
            float now = Time.unscaledTime;
            if (now - s_talkTime < minGap || !Has(Sfx.KiwiTalk)) return false;
            var settings = FlightAudioSettings.Get();
            int busy = TalkingNow;
            if (busy >= Mathf.Max(1, settings.voiceMaxAtOnce)) return false;
            s_talkTime = now;
            TalkCount++;
            var handle = Play(Sfx.KiwiTalk, position, volume / (1f + settings.voiceCrowdTrim * busy));
            if (!Mathf.Approximately(pitch, 1f)) handle.SetPitch(pitch);
            s_talkers[s_talker] = handle; s_talker = (s_talker + 1) % s_talkers.Length;
            if (busy + 1 > MostTalkingAtOnce) MostTalkingAtOnce = busy + 1;
            return true;
        }

        /// <summary>Kiwis talking right now (kiwi_talk voices still sounding).</summary>
        public static int TalkingNow
        {
            get { int n = 0; for (int i = 0; i < s_talkers.Length; i++) if (s_talkers[i].IsValid) n++; return n; }
        }
        /// <summary>The most kiwis that talked at the same moment so far. For tests.</summary>
        public static int MostTalkingAtOnce { get; private set; }
        static readonly AudioHandle[] s_talkers = new AudioHandle[8];
        static int s_talker;

        /// <summary>A kiwi's voice (kiwi_talk, kiwi_hurt, kiwi_viu) started at a place: its id, the place, the voice.
        /// VoiceLobby listens to this to show who is speaking.</summary>
        public static event System.Action<string, Vector3, AudioHandle> Voiced;

        /// <summary>Nam nam: a beak at work at that place (gathering, pecking).</summary>
        public static bool Nam(Vector3 position, float volume = 1f)
        {
            float now = Time.unscaledTime;
            if (now - s_namTime < 0.4f || !Has(Sfx.KiwiNam)) return false;
            s_namTime = now; s_talkTime = now;
            NamCount++;
            Play(Sfx.KiwiNam, position, volume);
            return true;
        }

        /// <summary>A button was pressed.</summary>
        public static void UiClick()
        {
            float now = Time.unscaledTime;
            if (now - s_clickTime < 0.06f) return;
            s_clickTime = now;
            ClickCount++;
            Play(Sfx.UiClick);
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
            if (Voiced != null && handle.IsValid && (id == Sfx.KiwiTalk || id == Sfx.KiwiHurt || id == Sfx.KiwiViu)) Voiced(id, position, handle);
            return handle;
        }

        /// <summary>The player hit something. speed = impact speed (m/s); quiet below 2, full at 25.
        /// The wing answers too: wood cracks, metal rings.</summary>
        public static void Impact(float speed, Vector3 position)
        {
            float v = Mathf.InverseLerp(2f, 25f, speed);
            if (v <= 0f) return;
            // one crash is often several contacts in a row: let only a clearly harder one through
            float now = Time.unscaledTime;
            if (now - s_impactTime < 0.15f && v < s_impactPower * 1.4f) return;
            s_impactTime = now; s_impactPower = v;
            ImpactCount++;
            bool recorded = Has(Sfx.KiwiHit);
            if (recorded) Play(Sfx.KiwiHit, position, Mathf.Lerp(0.35f, 1f, v));
            var director = FlightAudioDirector.Instance;
            if (director == null) return;
            if (!(recorded && FlightAudioSettings.Get().recordingsReplaceSynth) && director.Moments != null)
            {
                float side = 0f;
                var listener = director.Listener;
                if (listener != null) side = Mathf.Clamp(Vector3.Dot((position - listener.position).normalized, listener.right), -1f, 1f);
                director.Moments.Trigger(Moment.Impact, v * SfxVolume, side);
            }
            if (director.Synth != null) { director.Synth.Creak(v); director.Synth.Ping(v); }
        }
    }
}
