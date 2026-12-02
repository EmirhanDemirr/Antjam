using System;

namespace Antjam.Audio
{
    /// <summary>The layers of the wind / wing sound. Used as an index for gains, meters and loop overrides.</summary>
    public enum WindLayer { Body, Airflow, Whistle, Fabric, Wood, Metal, Damage, Updraft, Flap, Pit, Count }

    /// <summary>
    /// Everything that can be tuned by ear in the wind synth. Lives inside FlightAudioSettings, read live by the
    /// audio thread: change a value in the inspector during Play and hear it at once.
    /// Gains are linear (1 = as designed).
    /// </summary>
    [Serializable]
    public sealed class WindSynthTuning
    {
        public float master = 1f;

        // one gain per layer
        public float body = 1f, airflow = 1f, whistle = 1f, fabric = 1f, wood = 1f, metal = 1f, damage = 1f, updraft = 1f, flap = 1f, pit = 1f;

        // body: the vortex itself, a huge low roar
        public float bodyCutoffHz = 80f;          // at a calm spot
        public float bodyCutoffRiseHz = 140f;     // added in the strongest wind
        public float subHz = 42f;
        public float subGain = 0.7f;

        // airflow: the air on the player, follows the relative airspeed
        public float airCutoffLowHz = 220f;
        public float airCutoffHighHz = 3800f;
        public float airCurve = 1.1f;             // how late the level comes in with speed
        public float gustDepth = 0.75f;           // how much turbulence shakes level and colour

        // whistle: tonal, from the wing edges at speed
        public float whistleFromSpeed = 0.4f;     // speed (0..1) where it starts
        public float whistleLowHz = 520f;
        public float whistleHighHz = 1500f;
        public float whistleQ = 28f;

        // fabric: flutter
        public float flutterLowHz = 9f;
        public float flutterHighHz = 30f;

        // wood: creaks under load
        public float creaksPerSecond = 2.2f;

        // metal: ringing partials
        public float metalHz0 = 412f, metalHz1 = 1108f, metalHz2 = 1873f, metalHz3 = 2954f;
        public float metalQ = 260f;
        public float pingsPerSecond = 3f;

        // damage: loose parts rattling
        public float rattlesPerSecond = 45f;

        // pit: the hollow of the giant pit, a slow breathing drone (two low resonances, a far moan, dull air)
        public float pitLowHz = 65.4f;            // the root (C2): the music's key
        public float pitFifthHz = 98f;
        public float pitMoanHz = 392f;
        public float pitAirHz = 260f;

        // focus (crafting table, pause): the wind steps back and gets dull
        public float focusCutoffHz = 700f;
        public float focusGain = 0.4f;

        public float smoothingSeconds = 0.08f;
    }

    /// <summary>
    /// Procedural wind and wing sound, driven by the flight physics. No audio files.
    /// Plain C#: no Unity calls, so it runs on the audio thread and can be rendered offline for tests.
    /// Set <see cref="Target"/> from the game thread; <see cref="Process"/> fills an interleaved buffer.
    /// </summary>
    public sealed class WindSynthCore
    {
        [Serializable]
        public struct Params
        {
            public float speed;       // 0..1 relative airspeed
            public float turbulence;  // 0..1
            public float updraft;     // -1..1, + = rising air
            public float vortex;      // 0..1 strength of the wind around the player
            public float wood, metal, fabric;   // 0..1 shares of the wing
            public float damage;      // 0..1
            public float load;        // 0..1 how hard the wing is being bent (turns, pull-ups)
            public float open;        // 0..1 wings spread (0 = folded for a dive)
            public float bank;        // -1..1 roll, moves the air to one ear
            public float focus;       // 0..1 see WindSynthTuning.focusGain
            public float pit;         // 0..1 how much of the pit's own hollow sound is heard (0 outside the game)
        }

        /// <summary>Where the sound should go. Written by the game thread, followed smoothly by the audio thread.</summary>
        public Params Target;
        public WindSynthTuning Tuning = new WindSynthTuning();
        /// <summary>Layers that are silenced in the synth (because a recorded loop plays instead).</summary>
        public readonly bool[] Mute = new bool[(int)WindLayer.Count];
        /// <summary>0..1 how strongly each layer is being driven right now (before its gain). For loop overrides and UI.</summary>
        public readonly float[] LayerDrive = new float[(int)WindLayer.Count];
        /// <summary>RMS of each layer over the last buffer, and of the whole output; largest output sample so far.</summary>
        public readonly float[] LayerRms = new float[(int)WindLayer.Count];
        public float OutRms, OutPeak;
        /// <summary>Overall level on top of the tuning's master (user volume, fades).</summary>
        public float OutputGain = 1f;

        // measured on this synth with every drive at 1: brings each layer to a sensible level at gain 1
        const float BodyNorm = 4.6f, SubNorm = 1.36f, AirNorm = 0.78f, WhistleNorm = 1.9f, FabricNorm = 1.7f, WoodNorm = 25f,
                    MetalNorm = 4.5f, DamageNorm = 0.9f, UpdraftNorm = 1.26f, FlapNorm = 0.65f, PitNorm = 0.6f;
        const int ControlFrames = 32;

        readonly float _rate;
        uint _seed;
        Params _p;
        bool _started;

        // filters
        float _b1L, _b2L, _b1R, _b2R, _aBody;
        Svf _subL, _subR, _airL, _airR, _fabL, _fabR, _upL, _upR, _flapL, _flapR;
        Svf _wh0L, _wh0R, _wh1L, _wh1R;
        Svf _woodA, _woodB, _dmgA, _dmgB;
        Svf _m0, _m1, _m2, _m3;
        float _focusL, _focusR, _aFocus;
        Svf _pitLowL, _pitLowR, _pitFifthL, _pitFifthR, _pitMoanL, _pitMoanR;
        float _pa1L, _pa2L, _pa1R, _pa2R, _aPitAir, _gPitLow, _gPitFifth, _gPitMoan, _gPitAir;
        Wander _pitBreath, _pitFifthSwell, _pitMoanSwell, _pitMoanDrift;

        // slow movement
        Wander _swell, _gustSlow, _gustFast, _gustSideL, _gustSideR, _whWander;
        float _gBody, _gSub, _gAirL, _gAirR, _gWh, _gFab, _gUp, _gMetal;
        float _flutterPhase, _flutterAmpL = 1f, _flutterAmpR = 1f, _flutterRate;

        // wood creak
        float _creakLeft, _creakLength, _creakPhase, _creakHz, _creakHzEnd, _creakAmp, _creakRate, _creakPan;
        // metal pings, damage rattle
        float _pingRate, _rattleRate, _metalPing;
        bool _loadArmed = true;
        // flap
        float _flapTime = -1f, _flapStrength;
        volatile float _flapPending, _pingPending, _creakPending, _duckPending;
        float _duck, _duckSeconds = 1f, _duckGain = 1f;
        readonly double[] _sum = new double[(int)WindLayer.Count];

        public WindSynthCore(int sampleRate, uint seed = 0x9E3779B9u)
        {
            _rate = Math.Max(8000, sampleRate);
            _seed = seed == 0 ? 1u : seed;
            _swell = new Wander(NextSeed()); _gustSlow = new Wander(NextSeed()); _gustFast = new Wander(NextSeed());
            _gustSideL = new Wander(NextSeed()); _gustSideR = new Wander(NextSeed()); _whWander = new Wander(NextSeed());
            _pitBreath = new Wander(NextSeed()); _pitFifthSwell = new Wander(NextSeed());
            _pitMoanSwell = new Wander(NextSeed()); _pitMoanDrift = new Wander(NextSeed());
        }

        /// <summary>A metal ring from the wing (an impact, a jolt). 0..1. Safe to call from the game thread.</summary>
        public void Ping(float strength = 1f) { _pingPending = Math.Max(_pingPending, Math.Max(0.05f, strength)); }
        /// <summary>A wooden creak right now. 0..1. Safe to call from the game thread.</summary>
        public void Creak(float strength = 1f) { _creakPending = Math.Max(_creakPending, Math.Max(0.05f, strength)); }
        /// <summary>Pulls the whole wind down by depth (0..1) and lets it come back over seconds: the hole a boom leaves.</summary>
        public void Duck(float depth, float seconds) { _duckSeconds = Math.Max(0.05f, seconds); _duckPending = Math.Max(_duckPending, Math.Min(1f, depth)); }

        /// <summary>One wing beat (0..1.5). Safe to call from the game thread.</summary>
        public void Flap(float strength = 1f) { _flapPending = Math.Max(_flapPending, Math.Max(0.05f, strength)); }

        float Next()
        {
            _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
            return _seed * 4.6566129e-10f - 1f;   // -1..1
        }
        float Next01() { return Next() * 0.5f + 0.5f; }
        uint NextSeed() { Next(); return _seed | 1u; }

        /// <summary>Fills (or with add = true, adds to) an interleaved buffer. Channels beyond the second are left alone.</summary>
        public void Process(float[] data, int channels, bool add = false)
        {
            if (data == null || channels < 1) return;
            int frames = data.Length / channels;
            for (int i = 0; i < _sum.Length; i++) _sum[i] = 0.0;
            double outSum = 0.0;
            float peak = OutPeak;
            var t = Tuning;

            int done = 0;
            while (done < frames)
            {
                int n = Math.Min(ControlFrames, frames - done);
                Control(n / _rate, t);
                for (int i = 0; i < n; i++)
                {
                    float nL = Next(), nR = Next();
                    float l = 0f, r = 0f, a, b, lp, bp;

                    // body
                    _b1L += _aBody * (nL - _b1L); _b2L += _aBody * (_b1L - _b2L);
                    _b1R += _aBody * (nR - _b1R); _b2R += _aBody * (_b1R - _b2R);
                    a = _b2L * _gBody + _subL.Band(nL) * _gSub;
                    b = _b2R * _gBody + _subR.Band(nR) * _gSub;
                    _sum[0] += a * a + b * b; l += a; r += b;

                    // airflow
                    _airL.Tick(nL, out lp, out bp); a = (lp * 0.5f + bp * 0.9f) * _gAirL;
                    _airR.Tick(nR, out lp, out bp); b = (lp * 0.5f + bp * 0.9f) * _gAirR;
                    _sum[1] += a * a + b * b; l += a; r += b;

                    // whistle
                    if (_gWh > 1e-5f)
                    {
                        a = (_wh0L.Band(nL) + 0.5f * _wh1L.Band(nR)) * _gWh;
                        b = (_wh0R.Band(nR) + 0.5f * _wh1R.Band(nL)) * _gWh;
                        _sum[2] += a * a + b * b; l += a; r += b;
                    }

                    // fabric flutter
                    if (_gFab > 1e-5f)
                    {
                        _flutterPhase += _flutterRate / _rate;
                        if (_flutterPhase >= 1f) { _flutterPhase -= 1f; _flutterAmpL = 0.45f + 0.55f * Next01(); _flutterAmpR = 0.45f + 0.55f * Next01(); }
                        float s1 = MathF.Sin(6.2831853f * _flutterPhase), s2 = MathF.Sin(6.2831853f * (_flutterPhase + 0.37f));
                        s1 = s1 > 0f ? s1 * s1 * s1 : 0f; s2 = s2 > 0f ? s2 * s2 * s2 : 0f;
                        a = _fabL.Band(nL) * (0.12f + s1 * _flutterAmpL) * _gFab;
                        b = _fabR.Band(nR) * (0.12f + s2 * _flutterAmpR) * _gFab;
                        _sum[3] += a * a + b * b; l += a; r += b;
                    }

                    // wood creak: a burst of slow pulses into two resonances
                    {
                        float x = 0f;
                        if (_creakLeft > 0f)
                        {
                            float k = 1f - _creakLeft / _creakLength;
                            _creakPhase += (_creakHz + (_creakHzEnd - _creakHz) * k) / _rate;
                            if (_creakPhase >= 1f) { _creakPhase -= 1f; x = (0.6f + 0.4f * Next01()) * _creakAmp * MathF.Sin(3.1415927f * k); }
                            _creakLeft -= 1f / _rate;
                        }
                        else if (_creakRate > 0f && Next01() < _creakRate / _rate) StartCreak(1f);
                        a = (_woodA.Band(x) + 0.7f * _woodB.Band(x)) * WoodNorm * t.wood;
                        if (Mute[4]) a = 0f;
                        _sum[4] += 2f * a * a; l += a * (1f - _creakPan); r += a * (1f + _creakPan);
                    }

                    // metal: sings in fast air, pings when shaken
                    if (_gMetal > 1e-6f || _metalPing > 1e-6f || _pingRate > 0f || _m0.Ringing || _m1.Ringing)
                    {
                        float x = (nL + nR) * 0.5f * _gMetal;
                        if (_pingRate > 0f && Next01() < _pingRate / _rate) _metalPing = 0.3f + 0.7f * Next01();
                        if (_metalPing > 0f) { x += _metalPing * 28f; _metalPing = 0f; }
                        float m0 = _m0.Band(x), m1 = _m1.Band(x), m2 = _m2.Band(x), m3 = _m3.Band(x);
                        float g = MetalNorm * t.metal * (Mute[5] ? 0f : 1f);
                        a = (m0 + 0.3f * m1 + 0.8f * m2 + 0.25f * m3) * g;
                        b = (0.3f * m0 + m1 + 0.25f * m2 + 0.8f * m3) * g;
                        _sum[5] += a * a + b * b; l += a; r += b;
                    }

                    // damage: loose parts
                    if (_rattleRate > 0f || _dmgA.Ringing)
                    {
                        float x = _rattleRate > 0f && Next01() < _rattleRate / _rate ? Next() * 8f : 0f;
                        float d0 = _dmgA.Band(x), d1 = _dmgB.Band(x);
                        float g = DamageNorm * t.damage * (Mute[6] ? 0f : 1f);
                        a = (d0 + 0.4f * d1) * g; b = (0.4f * d0 + d1) * g;
                        _sum[6] += a * a + b * b; l += a; r += b;
                    }

                    // updraft
                    if (_gUp > 1e-5f)
                    {
                        a = _upL.Band(nL) * _gUp; b = _upR.Band(nR) * _gUp;
                        _sum[7] += a * a + b * b; l += a; r += b;
                    }

                    // flap: down stroke, then a weaker up stroke
                    if (_flapTime >= 0f)
                    {
                        float e = FlapEnvelope(_flapTime) + 0.4f * FlapEnvelope(_flapTime - 0.16f);
                        float g = e * _flapStrength * FlapNorm * t.flap * (Mute[8] ? 0f : 1f);
                        a = _flapL.Band(nL) * g; b = _flapR.Band(nR) * g;
                        _sum[8] += a * a + b * b; l += a; r += b;
                        _flapTime += 1f / _rate;
                        if (_flapTime > 0.75f) _flapTime = -1f;
                    }

                    // pit: low resonances a little apart in the two ears, a far moan, dull air
                    if (_gPitLow > 1e-6f)
                    {
                        _pa1L += _aPitAir * (nL - _pa1L); _pa2L += _aPitAir * (_pa1L - _pa2L);
                        _pa1R += _aPitAir * (nR - _pa1R); _pa2R += _aPitAir * (_pa1R - _pa2R);
                        a = _pitLowL.Band(nL) * _gPitLow + _pitFifthL.Band(nR) * _gPitFifth + _pitMoanL.Band(nL) * _gPitMoan + _pa2L * _gPitAir;
                        b = _pitLowR.Band(nR) * _gPitLow + _pitFifthR.Band(nL) * _gPitFifth + _pitMoanR.Band(nR) * _gPitMoan + _pa2R * _gPitAir;
                        _sum[9] += a * a + b * b; l += a; r += b;
                    }

                    // focus, master, soft ceiling
                    _focusL += _aFocus * (l - _focusL); _focusR += _aFocus * (r - _focusR);
                    float f = _p.focus, fg = (1f + (t.focusGain - 1f) * f) * t.master * OutputGain * _duckGain;
                    l = (l + (_focusL - l) * f) * fg; r = (r + (_focusR - r) * f) * fg;
                    l = Ceiling(l); r = Ceiling(r);

                    int at = (done + i) * channels;
                    if (add) { data[at] += l; if (channels > 1) data[at + 1] += r; }
                    else { data[at] = l; if (channels > 1) data[at + 1] = r; }
                    outSum += l * l + r * r;
                    float m = Math.Max(Math.Abs(l), Math.Abs(r));
                    if (m > peak) peak = m;
                }
                done += n;
            }

            float inv = 1f / Math.Max(1, frames * 2);
            for (int i = 0; i < _sum.Length; i++) LayerRms[i] = MathF.Sqrt((float)_sum[i] * inv);
            OutRms = MathF.Sqrt((float)outSum * inv);
            OutPeak = peak;
        }

        internal static float Ceiling(float x)
        {
            float ax = Math.Abs(x);
            if (ax <= 0.7f) return x;
            float y = 0.7f + 0.3f * MathF.Tanh((ax - 0.7f) / 0.3f);
            return x < 0f ? -y : y;
        }

        static float FlapEnvelope(float t)
        {
            if (t < 0f) return 0f;
            return t < 0.035f ? t / 0.035f : MathF.Exp(-(t - 0.035f) / 0.09f);
        }

        void StartCreak(float amp)
        {
            _creakLength = _creakLeft = 0.07f + 0.3f * Next01() * Next01();
            _creakHz = 28f + 60f * Next01();
            _creakHzEnd = _creakHz * (0.55f + 1.2f * Next01());
            _creakAmp = amp * (0.5f + 0.5f * Next01());
            _creakPhase = 1f;
            _creakPan = 0.5f * Next();
            _woodA.Set(260f + 240f * Next01(), 11f, _rate);
            _woodB.Set(700f + 600f * Next01(), 14f, _rate);
        }

        static float Clamp01(float x) { return x < 0f ? 0f : x > 1f ? 1f : x; }
        static float Smooth(float from, float to, float x)
        {
            x = Clamp01((x - from) / Math.Max(1e-4f, to - from));
            return x * x * (3f - 2f * x);
        }

        // runs every ControlFrames samples: follows the targets and sets every gain and filter
        void Control(float dt, WindSynthTuning t)
        {
            var g = Target;
            if (!_started) { _p = g; _started = true; _dmgA.Set(1750f, 7f, _rate); _dmgB.Set(2900f, 9f, _rate); StartCreak(0f); _creakLeft = 0f; }
            float k = 1f - MathF.Exp(-dt / Math.Max(0.005f, t.smoothingSeconds));
            _p.speed += (Clamp01(g.speed) - _p.speed) * k;
            _p.turbulence += (Clamp01(g.turbulence) - _p.turbulence) * k;
            _p.updraft += (Math.Max(-1f, Math.Min(1f, g.updraft)) - _p.updraft) * k;
            _p.vortex += (Clamp01(g.vortex) - _p.vortex) * k;
            _p.wood += (Clamp01(g.wood) - _p.wood) * k;
            _p.metal += (Clamp01(g.metal) - _p.metal) * k;
            _p.fabric += (Clamp01(g.fabric) - _p.fabric) * k;
            _p.damage += (Clamp01(g.damage) - _p.damage) * k;
            _p.load += (Clamp01(g.load) - _p.load) * k;
            _p.open += (Clamp01(g.open) - _p.open) * k;
            _p.bank += (Math.Max(-1f, Math.Min(1f, g.bank)) - _p.bank) * k;
            _p.focus += (Clamp01(g.focus) - _p.focus) * k;
            _p.pit += (Clamp01(g.pit) - _p.pit) * (1f - MathF.Exp(-dt / 1.2f));   // slowly: it is a place, not an event
            var p = _p;

            float swell = _swell.Tick(0.13f, dt);
            float gust = 0.65f * _gustSlow.Tick(0.3f + 0.9f * p.turbulence, dt) + 0.35f * _gustFast.Tick(3f + 6f * p.turbulence, dt);
            float gustL = 0.7f * gust + 0.3f * _gustSideL.Tick(2.2f, dt), gustR = 0.7f * gust + 0.3f * _gustSideR.Tick(2.6f, dt);
            float depth = t.gustDepth * p.turbulence;

            // body
            float dBody = MathF.Pow(p.vortex, 1.1f);
            LayerDrive[0] = dBody;
            _aBody = 1f - MathF.Exp(-6.2831853f * (t.bodyCutoffHz + t.bodyCutoffRiseHz * p.vortex) / _rate);
            float gb = Mute[0] ? 0f : dBody * t.body * (1f + 0.3f * swell);
            // the two poles take more away as the cutoff falls: keep the level the same
            float cutoffComp = MathF.Sqrt(t.bodyCutoffHz / Math.Max(20f, t.bodyCutoffHz + t.bodyCutoffRiseHz * p.vortex));
            _gBody = gb * BodyNorm * cutoffComp;
            _gSub = gb * SubNorm * t.subGain;
            _subL.Set(t.subHz, 4f, _rate); _subR.Set(t.subHz * 1.07f, 4f, _rate);

            // airflow
            float dAir = MathF.Pow(p.speed, t.airCurve);
            LayerDrive[1] = dAir;
            float cutoff = t.airCutoffLowHz * MathF.Pow(t.airCutoffHighHz / Math.Max(1f, t.airCutoffLowHz), p.speed);
            _airL.Set(cutoff * MathF.Pow(2f, 0.6f * depth * gustL), 0.75f, _rate);
            _airR.Set(cutoff * MathF.Pow(2f, 0.6f * depth * gustR), 0.75f, _rate);
            // a low cutoff lets less of the noise through: give some of it back, so slow flight is not silent
            float ga = Mute[1] ? 0f : dAir * t.airflow * AirNorm * MathF.Pow(t.airCutoffHighHz / Math.Max(1f, cutoff), 0.25f);
            _gAirL = ga * Math.Max(0.1f, 1f + depth * gustL) * (1f - 0.3f * p.bank);
            _gAirR = ga * Math.Max(0.1f, 1f + depth * gustR) * (1f + 0.3f * p.bank);

            // whistle
            float dWh = Smooth(t.whistleFromSpeed, 1f, p.speed) * Math.Min(1f, 0.3f + 0.7f * p.metal + 0.25f * p.wood) * MathF.Sqrt(p.open);
            LayerDrive[2] = dWh;
            _gWh = Mute[2] ? 0f : dWh * t.whistle * WhistleNorm * (0.7f + 0.3f * gust);
            float wHz = t.whistleLowHz * MathF.Pow(t.whistleHighHz / Math.Max(1f, t.whistleLowHz), p.speed) * (1f + 0.025f * _whWander.Tick(1.7f, dt));
            _wh0L.Set(wHz, t.whistleQ, _rate); _wh0R.Set(wHz * 1.012f, t.whistleQ, _rate);
            _wh1L.Set(wHz * 1.498f, t.whistleQ * 1.3f, _rate); _wh1R.Set(wHz * 1.512f, t.whistleQ * 1.3f, _rate);

            // fabric
            float dFab = p.fabric * MathF.Pow(p.speed, 1.1f) * Math.Min(1f, 0.55f + 0.6f * p.turbulence) * (0.25f + 0.75f * p.open);
            LayerDrive[3] = dFab;
            _gFab = Mute[3] ? 0f : dFab * t.fabric * FabricNorm;
            _flutterRate = (t.flutterLowHz + (t.flutterHighHz - t.flutterLowHz) * p.speed) * (1f + 0.25f * gust);
            float fHz = 300f * MathF.Pow(2f, 1.3f * p.speed);
            _fabL.Set(fHz, 1.1f, _rate); _fabR.Set(fHz * 1.09f, 1.1f, _rate);

            // wood
            float strain = Math.Max(p.load, 0.7f * p.turbulence);
            float dWood = p.wood * Math.Min(1f, 0.08f + strain) * (0.25f + 0.75f * p.speed);
            LayerDrive[4] = dWood;
            _creakRate = dWood * t.creaksPerSecond * (1f + 2f * p.damage);
            // a wooden wing always answers when it is suddenly bent (a pull-up, a hard turn)
            if (_loadArmed && p.load > 0.35f)
            {
                _loadArmed = false;
                if (p.wood > 0.1f && _creakLeft <= 0f && !Mute[4]) StartCreak(Math.Min(1f, 0.5f + p.wood));
            }
            else if (p.load < 0.2f) _loadArmed = true;

            // metal
            float dMetal = p.metal * p.speed * p.speed;
            LayerDrive[5] = dMetal;
            _gMetal = dMetal * 0.38f;
            _pingRate = p.metal * (1.5f * p.turbulence + p.load) * p.speed * (1f + 2f * p.damage) * t.pingsPerSecond;
            _m0.Set(t.metalHz0, t.metalQ, _rate); _m1.Set(t.metalHz1, t.metalQ, _rate);
            _m2.Set(t.metalHz2, t.metalQ * 0.8f, _rate); _m3.Set(t.metalHz3, t.metalQ * 0.6f, _rate);

            // damage
            float dDmg = p.damage * Math.Min(1f, 0.08f + p.speed * (0.5f + p.turbulence));
            LayerDrive[6] = dDmg;
            _rattleRate = dDmg * t.rattlesPerSecond;

            // updraft
            float up = Math.Abs(p.updraft);
            float dUp = MathF.Pow(up, 1.2f);
            LayerDrive[7] = dUp;
            _gUp = Mute[7] ? 0f : dUp * t.updraft * UpdraftNorm * (0.75f + 0.25f * swell);
            float uHz = 240f * MathF.Pow(2f, 0.9f * p.updraft);
            _upL.Set(uHz, 0.9f, _rate); _upR.Set(uHz * 1.13f, 0.9f, _rate);

            // triggers from the game
            float ping = _pingPending;
            if (ping > 0f) { _pingPending = 0f; if (p.metal > 0.03f) _metalPing = Math.Max(_metalPing, ping * Math.Min(1f, 0.3f + p.metal)); }
            float creak = _creakPending;
            if (creak > 0f) { _creakPending = 0f; if (p.wood > 0.03f && !Mute[4]) StartCreak(Math.Min(1f, creak * (0.4f + p.wood))); }
            float duck = _duckPending;
            if (duck > 0f) { _duckPending = 0f; _duck = Math.Max(_duck, duck); }
            _duck = Math.Max(0f, _duck - dt / _duckSeconds);
            _duckGain += ((1f - _duck) - _duckGain) * 0.25f;

            // flap
            float pending = _flapPending;
            if (pending > 0f)
            {
                _flapPending = 0f;
                _flapTime = 0f; _flapStrength = Math.Min(1.5f, pending);
                if (p.metal > 0.05f) _metalPing = Math.Max(_metalPing, 0.4f * p.metal * _flapStrength);
                if (p.wood > 0.05f && Next01() < p.wood * 0.6f && _creakLeft <= 0f) StartCreak(0.7f);
            }
            if (_flapTime >= 0f)
            {
                float e = FlapEnvelope(_flapTime) + 0.4f * FlapEnvelope(_flapTime - 0.16f);
                float hz = (260f + 900f * e) * (1f + 0.5f * p.fabric - 0.2f * p.metal);
                _flapL.Set(hz, 0.9f, _rate); _flapR.Set(hz * 1.15f, 0.9f, _rate);
                LayerDrive[8] = e;
            }
            else LayerDrive[8] = 0f;

            // pit
            float dPit = p.pit;
            LayerDrive[9] = dPit;
            float gp = Mute[9] ? 0f : dPit * t.pit * PitNorm;
            float breath = 0.8f + 0.2f * _pitBreath.Tick(0.09f, dt);
            _gPitLow = gp * 2.2f * breath;
            _gPitFifth = gp * 1.5f * (0.65f + 0.35f * _pitFifthSwell.Tick(0.06f, dt));
            _gPitMoan = gp * 0.3f * (0.5f + 0.5f * _pitMoanSwell.Tick(0.11f, dt));
            _gPitAir = gp * 0.5f * breath;
            float drift = 1f + 0.03f * _pitMoanDrift.Tick(0.05f, dt);
            _pitLowL.Set(t.pitLowHz, 7f, _rate); _pitLowR.Set(t.pitLowHz * 1.012f, 7f, _rate);
            _pitFifthL.Set(t.pitFifthHz, 9f, _rate); _pitFifthR.Set(t.pitFifthHz * 0.991f, 9f, _rate);
            _pitMoanL.Set(t.pitMoanHz * drift, 14f, _rate); _pitMoanR.Set(t.pitMoanHz * 0.5f * drift, 12f, _rate);
            _aPitAir = 1f - MathF.Exp(-6.2831853f * t.pitAirHz / _rate);

            _aFocus = 1f - MathF.Exp(-6.2831853f * t.focusCutoffHz / _rate);
        }

        /// <summary>State-variable filter (trapezoidal), safe to sweep and to run at high Q.</summary>
        internal struct Svf
        {
            float _ic1, _ic2, _a1, _a2, _a3, _k;
            public bool Ringing => Math.Abs(_ic1) > 1e-5f || Math.Abs(_ic2) > 1e-5f;

            public void Set(float hz, float q, float rate)
            {
                hz = hz < 10f ? 10f : hz > rate * 0.45f ? rate * 0.45f : hz;
                float g = MathF.Tan(3.1415927f * hz / rate);
                _k = 1f / Math.Max(0.3f, q);
                _a1 = 1f / (1f + g * (g + _k)); _a2 = g * _a1; _a3 = g * _a2;
            }

            public void Tick(float x, out float low, out float band)
            {
                float v3 = x - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1; _ic2 = 2f * v2 - _ic2;
                low = v2; band = v1;
            }

            /// <summary>Band-pass with a peak gain of 1.</summary>
            public float Band(float x)
            {
                float v3 = x - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1; _ic2 = 2f * v2 - _ic2;
                return v1 * _k;
            }
        }

        /// <summary>A slow random movement between -1 and 1 (smooth steps between random points).</summary>
        internal struct Wander
        {
            float _from, _to, _phase;
            uint _seed;

            public Wander(uint seed) { _seed = seed | 1u; _from = 0f; _to = 0f; _phase = 1f; }

            public float Tick(float hz, float dt)
            {
                _phase += hz * dt;
                if (_phase >= 1f)
                {
                    _phase -= MathF.Floor(_phase);
                    _from = _to;
                    _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
                    _to = _seed * 4.6566129e-10f - 1f;
                }
                float s = _phase * _phase * (3f - 2f * _phase);
                return _from + (_to - _from) * s;
            }
        }
    }
}
