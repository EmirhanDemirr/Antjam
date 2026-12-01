using System;

namespace Antjam.Audio
{
    /// <summary>The short sounds of the flight's big moments. Used as an index for gains.</summary>
    public enum Moment { SonicBurst, FalconStrike, Impact, PullUp, NearMiss, Boost, ComboNote, ComboBreak, WingBreak, Splash, Land, Count }

    /// <summary>Levels of the moment sounds (linear, 1 = as designed). Lives inside FlightAudioSettings.</summary>
    [Serializable]
    public sealed class MomentTuning
    {
        public float master = 1f;
        public float sonicBurst = 1f, falconStrike = 1f, impact = 1f, pullUp = 1f, nearMiss = 1f, boost = 1f,
                     comboNote = 1f, comboBreak = 1f, wingBreak = 1f, splash = 1f, land = 1f;
        public float sonicCharge = 1f;

        public float Gain(Moment m)
        {
            switch (m)
            {
                case Moment.SonicBurst: return sonicBurst;
                case Moment.FalconStrike: return falconStrike;
                case Moment.Impact: return impact;
                case Moment.PullUp: return pullUp;
                case Moment.NearMiss: return nearMiss;
                case Moment.Boost: return boost;
                case Moment.ComboNote: return comboNote;
                case Moment.ComboBreak: return comboBreak;
                case Moment.WingBreak: return wingBreak;
                case Moment.Splash: return splash;
                case Moment.Land: return land;
                default: return 1f;
            }
        }
    }

    /// <summary>
    /// Procedural one-shots for the moments of the flight: the sonic burst and the tension before it, the falcon
    /// strike, impacts, the pull-up, near misses, boosts, the rising notes of a combo. No audio files.
    /// Plain C#, like WindSynthCore: Trigger and Charge from the game thread, Process on the audio thread (it adds
    /// to the buffer, and keeps the sum under full scale).
    /// </summary>
    public sealed class MomentSynthCore
    {
        /// <summary>0..1 the tension before a sonic burst (how close the speed is to the threshold).</summary>
        public float Charge;
        public MomentTuning Tuning = new MomentTuning();
        public float OutputGain = 1f;
        /// <summary>RMS of what this synth added to the last buffer; the largest sample it produced since the start.</summary>
        public float OutRms, OutPeak;
        public int Triggered { get; private set; }

        // measured on this synth at power 1: brings every moment to its place in the mix
        static readonly float[] Norm = { 0.35f, 0.42f, 0.38f, 1.3f, 1.0f, 0.6f, 0.2f, 0.17f, 1.4f, 0.32f, 0.25f };
        static readonly float[] Seconds = { 2.4f, 0.5f, 0.55f, 0.95f, 0.34f, 0.6f, 1.0f, 0.55f, 1.0f, 1.0f, 0.3f };
        const int Voices = 10, Pending = 16, ControlFrames = 16;

        struct Request { public Moment type; public float power, side, hz; }

        struct Voice
        {
            public bool on;
            public Moment type;
            public float t, power, side, hz, gain;
            public float ph1, ph2, s1, s2, hold;
            public int tick;
            public WindSynthCore.Svf a, b, c;
        }

        readonly float _rate;
        readonly Request[] _pending = new Request[Pending];
        int _pendingCount;
        readonly object _lock = new object();
        readonly Voice[] _voices = new Voice[Voices];
        uint _seed = 0x1F123BB5u;

        // charge
        float _charge, _cPh1, _cPh2, _cPh3, _cPh4, _cTrem, _cVib;
        WindSynthCore.Svf _cL, _cR, _cToneL, _cToneR;

        public MomentSynthCore(int sampleRate) { _rate = Math.Max(8000, sampleRate); }

        /// <summary>Starts a moment. power 0..1 (how strong), side -1..1 (left..right), hz for the combo notes.
        /// Safe to call from the game thread.</summary>
        public void Trigger(Moment type, float power = 1f, float side = 0f, float hz = 0f)
        {
            if (type == Moment.Count) return;
            lock (_lock)
            {
                if (_pendingCount >= Pending) return;
                _pending[_pendingCount++] = new Request { type = type, power = Math.Max(0f, Math.Min(1.5f, power)), side = Math.Max(-1f, Math.Min(1f, side)), hz = hz };
            }
        }

        float Next()
        {
            _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
            return _seed * 4.6566129e-10f - 1f;
        }

        void Start(in Request q)
        {
            int at = -1; float oldest = -1f;
            for (int i = 0; i < Voices; i++)
            {
                if (!_voices[i].on) { at = i; break; }
                // a new burst never cuts a burst short; anything else gives way, the oldest first
                float age = _voices[i].type == Moment.SonicBurst && q.type != Moment.SonicBurst ? -1f : _voices[i].t;
                if (age > oldest) { oldest = age; at = i; }
            }
            if (at < 0) return;
            var t = Tuning;
            _voices[at] = new Voice
            {
                on = true, type = q.type, power = q.power, side = q.side, hz = q.hz > 20f ? q.hz : 440f,
                gain = Norm[(int)q.type] * t.Gain(q.type),
            };
            Triggered++;
        }

        public void Process(float[] data, int channels)
        {
            if (data == null || channels < 1) return;
            lock (_lock)
            {
                for (int i = 0; i < _pendingCount; i++) Start(_pending[i]);
                _pendingCount = 0;
            }

            int frames = data.Length / channels;
            float dt = 1f / _rate;
            var tuning = Tuning;
            float master = tuning.master * OutputGain;
            double sum = 0.0; float peak = OutPeak;

            // the charge moves slowly: once per buffer is enough
            float chargeTarget = Math.Max(0f, Math.Min(1f, Charge));
            _charge += (chargeTarget - _charge) * (1f - MathF.Exp(-frames * dt / 0.06f));
            float c = _charge;
            bool charging = c > 0.003f;
            // a riser: two detuned saws and a fifth through a filter that opens, climbing two octaves, shaking
            // faster and faster, with a hiss sweeping up over it and a low swell under it
            float cHz = 98f * MathF.Pow(2f, 2.1f * c);
            float cGain = MathF.Pow(c, 1.25f) * 0.035f * tuning.sonicCharge;
            float cTremHz = 6f + 30f * c * c, cVibHz = 5.5f + 4f * c;
            float cCut = 350f * MathF.Pow(2f, 4.3f * c);
            if (charging)
            {
                _cToneL.Set(cCut, 2.2f + 2.5f * c, _rate); _cToneR.Set(cCut * 1.06f, 2.2f + 2.5f * c, _rate);
                _cL.Set(900f + 8000f * c * c, 2.5f, _rate); _cR.Set(1000f + 8500f * c * c, 2.5f, _rate);
            }

            for (int f = 0; f < frames; f++)
            {
                float nL = Next(), nR = Next();
                float l = 0f, r = 0f;

                if (charging)
                {
                    _cVib += cVibHz * dt; if (_cVib >= 1f) _cVib -= 1f;
                    float bend = 1f + 0.012f * c * MathF.Sin(6.2831853f * _cVib);
                    _cPh1 += cHz * bend * dt; if (_cPh1 >= 1f) _cPh1 -= 1f;
                    _cPh2 += cHz * 1.007f * bend * dt; if (_cPh2 >= 1f) _cPh2 -= 1f;
                    _cPh3 += cHz * 1.4983f * bend * dt; if (_cPh3 >= 1f) _cPh3 -= 1f;
                    _cPh4 += cHz * 0.5f * dt; if (_cPh4 >= 1f) _cPh4 -= 1f;
                    _cTrem += cTremHz * dt; if (_cTrem >= 1f) _cTrem -= 1f;
                    float saw1 = 2f * _cPh1 - 1f, saw2 = 2f * _cPh2 - 1f, saw3 = 2f * _cPh3 - 1f;
                    _cToneL.Tick(saw1 + 0.45f * saw3, out float toneL, out _);
                    _cToneR.Tick(saw2 + 0.45f * saw3, out float toneR, out _);
                    float sub = MathF.Sin(6.2831853f * _cPh4) * (0.9f - 0.5f * c);
                    float trem = 1f - (0.15f + 0.4f * c) * (0.5f + 0.5f * MathF.Sin(6.2831853f * _cTrem));
                    float air = 5f + 22f * c;
                    l += (toneL * 0.8f + 0.25f * toneR + sub + _cL.Band(nL) * air) * cGain * trem;
                    r += (toneR * 0.8f + 0.25f * toneL + sub + _cR.Band(nR) * air) * cGain * trem;
                }

                for (int i = 0; i < Voices; i++)
                {
                    if (!_voices[i].on) continue;
                    Render(ref _voices[i], nL, nR, dt, out float vl, out float vr);
                    l += vl; r += vr;
                }

                l *= master; r *= master;
                sum += l * l + r * r;
                float m = Math.Max(Math.Abs(l), Math.Abs(r));
                if (m > peak) peak = m;

                int at = f * channels;
                data[at] = WindSynthCore.Ceiling(data[at] + l);
                if (channels > 1) data[at + 1] = WindSynthCore.Ceiling(data[at + 1] + r);
            }
            OutRms = MathF.Sqrt((float)(sum / Math.Max(1, frames * 2)));
            OutPeak = peak;
        }

        static float Decay(float t, float seconds) { return t < 0f ? 0f : MathF.Exp(-t / seconds); }
        static float Attack(float t, float seconds) { return t <= 0f ? 0f : t < seconds ? t / seconds : 1f; }

        void Render(ref Voice v, float nL, float nR, float dt, out float l, out float r)
        {
            float t = v.t, p = v.power;
            bool control = v.tick == 0;
            if (++v.tick >= ControlFrames) v.tick = 0;
            float a;
            l = r = 0f;

            switch (v.type)
            {
                case Moment.SonicBurst:
                {
                    // two bangs 85 ms apart (the N of a sonic boom), a short hard crack, a chest thump, a long wide tail
                    float t2 = t - 0.085f;
                    float hz = 38f + 85f * Decay(t, 0.07f);
                    v.ph1 += hz * dt;
                    float sub = MathF.Sin(6.2831853f * v.ph1) * Decay(t, 0.38f) * Attack(t, 0.002f);
                    if (t2 > 0f) { v.ph2 += (36f + 70f * Decay(t2, 0.07f)) * dt; sub += 0.55f * MathF.Sin(6.2831853f * v.ph2) * Decay(t2, 0.3f); }
                    float mono = (nL + nR) * 0.5f;
                    v.s1 += 0.18f * (mono - v.s1);
                    float crack = (mono - v.s1) * (Decay(t, 0.012f) * 0.9f + 0.5f * Decay(t2, 0.012f));
                    if (control) { v.a.Set(300f, 0.7f, _rate); float tail = 180f + 1900f * Decay(t, 0.5f); v.b.Set(tail, 0.8f, _rate); v.c.Set(tail * 1.17f, 0.8f, _rate); }
                    v.a.Tick(mono, out float low, out _);
                    float body = low * 2.2f * Decay(t, 0.16f);
                    float tailEnv = Attack(t, 0.05f) * Decay(t, 0.6f) * 1.5f;
                    a = sub + crack + body; 
                    l = a + v.b.Band(nL) * tailEnv; r = a + v.c.Band(nR) * tailEnv;
                    break;
                }
                case Moment.FalconStrike:
                {
                    // the air being cut: a fast falling rip and a thin cry on top
                    if (control) { float hz = 450f + 4200f * Decay(t, 0.11f); v.a.Set(hz, 3.5f, _rate); v.b.Set(hz * 1.2f, 3.5f, _rate); }
                    float env = Attack(t, 0.008f) * Decay(t, 0.13f);
                    v.ph1 += (700f + 2400f * Decay(t, 0.12f)) * dt;
                    float cry = 0.1f * MathF.Sin(6.2831853f * v.ph1) * env;
                    l = (v.a.Band(nL) * 3f + cry) * env; r = (v.b.Band(nR) * 3f + cry) * env;
                    break;
                }
                case Moment.Impact:
                {
                    // a body hitting something hard: thump, a burst of dull noise, a click
                    v.ph1 += (55f + 60f * Decay(t, 0.03f)) * dt;
                    float thump = MathF.Sin(6.2831853f * v.ph1) * Decay(t, 0.11f) * Attack(t, 0.0015f);
                    if (control) v.a.Set(700f + 1500f * p, 0.7f, _rate);
                    float mono = (nL + nR) * 0.5f;
                    v.a.Tick(mono, out float low, out _);
                    a = (thump + low * 1.8f * Decay(t, 0.045f) + mono * 0.5f * Decay(t, 0.004f)) * (0.35f + 0.65f * p);
                    l = a * (1f - 0.4f * v.side); r = a * (1f + 0.4f * v.side);
                    break;
                }
                case Moment.PullUp:
                {
                    // air being squeezed under the wing: a swell that opens upward and lets go
                    float env = t < 0.18f ? (t / 0.18f) * (t / 0.18f) : Decay(t - 0.18f, 0.22f);
                    if (control) { float hz = 260f + 800f * Attack(t, 0.35f); v.a.Set(hz, 1.2f, _rate); v.b.Set(hz * 1.1f, 1.2f, _rate); }
                    l = v.a.Band(nL) * env * p; r = v.b.Band(nR) * env * p;
                    break;
                }
                case Moment.NearMiss:
                {
                    // something passing very close: a short falling whoosh that crosses from one ear towards the other
                    float k = t / 0.32f;
                    float env = MathF.Sin(3.1415927f * Math.Min(1f, k)); env *= env;
                    if (control) { float hz = 500f + 3000f * Decay(t, 0.12f); v.a.Set(hz, 2.5f, _rate); }
                    float pan = v.side * (1f - 1.6f * k);
                    a = v.a.Band((nL + nR) * 0.5f) * env * (0.5f + 0.5f * p) * 2f;
                    l = a * (1f - 0.8f * pan); r = a * (1f + 0.8f * pan);
                    break;
                }
                case Moment.Boost:
                {
                    // being thrown forward: a rising rush with a clear tone inside
                    float hz = Math.Min(6000f, 350f * MathF.Exp(t / 0.2f));
                    if (control) { v.a.Set(hz, 2f, _rate); v.b.Set(hz * 1.08f, 2f, _rate); }
                    float env = Attack(t, 0.02f) * (t < 0.35f ? 1f : Decay(t - 0.35f, 0.07f));
                    v.ph1 += hz * 0.5f * dt;
                    float tone = 0.08f * MathF.Sin(6.2831853f * v.ph1);
                    l = (v.a.Band(nL) * 2f + tone) * env * p; r = (v.b.Band(nR) * 2f + tone) * env * p;
                    break;
                }
                case Moment.ComboNote:
                {
                    // a small bell: one clean note of the scale, higher with every step
                    v.ph1 += v.hz * dt; if (v.ph1 >= 1f) v.ph1 -= 1f;
                    float x = 6.2831853f * v.ph1;
                    v.ph2 += v.hz * 3.01f * dt; if (v.ph2 >= 1f) v.ph2 -= 1f;
                    a = (MathF.Sin(x) * Decay(t, 0.28f) + 0.35f * MathF.Sin(2f * x + 0.6f * MathF.Sin(x)) * Decay(t, 0.12f)
                        + 0.12f * MathF.Sin(6.2831853f * v.ph2) * Decay(t, 0.07f)) * Attack(t, 0.003f) * (0.6f + 0.4f * p);
                    l = a * (1f - 0.35f * v.side); r = a * (1f + 0.35f * v.side);
                    break;
                }
                case Moment.ComboBreak:
                {
                    // the note letting go: it slides down and is gone
                    v.ph1 += v.hz * MathF.Pow(2f, -1.6f * t / 0.5f) * dt;
                    a = MathF.Sin(6.2831853f * v.ph1) * Decay(t, 0.18f) * Attack(t, 0.004f);
                    l = r = a;
                    break;
                }
                case Moment.WingBreak:
                {
                    // spars snapping (four cracks close together), then the cloth tearing away
                    if (control && t < dt * ControlFrames) { v.a.Set(420f, 9f, _rate); v.b.Set(1150f, 12f, _rate); v.c.Set(1900f, 0.9f, _rate); }
                    float x = 0f;
                    int crack = t < 0.03f ? 0 : t < 0.07f ? 1 : t < 0.13f ? 2 : 3;
                    if (v.s2 <= crack) { v.s2 = crack + 1f; x = 28f * (crack == 0 ? 1f : 0.5f + 0.5f * Math.Abs(nL)); }
                    float wood = v.a.Band(x) + 0.7f * v.b.Band(x);
                    v.ph1 += 95f * dt; if (v.ph1 >= 1f) { v.ph1 -= 1f; v.hold = 0.3f + 0.7f * Math.Abs(nR); }
                    float tear = v.c.Band((nL + nR) * 0.5f) * v.hold * Attack(t - 0.05f, 0.03f) * Decay(t - 0.05f, 0.25f) * 1.4f;
                    l = wood + tear * 0.8f; r = wood + tear * 1.2f;
                    break;
                }
                case Moment.Splash:
                {
                    v.ph1 += (45f + 40f * Decay(t, 0.05f)) * dt;
                    float thump = MathF.Sin(6.2831853f * v.ph1) * Decay(t, 0.12f) * 0.8f;
                    if (control) { float hz = 350f + 2500f * Decay(t, 0.25f); v.a.Set(hz, 0.7f, _rate); v.b.Set(hz * 1.2f, 0.7f, _rate); }
                    float env = Attack(t, 0.01f) * Decay(t, 0.3f) * 1.6f;
                    l = (thump + v.a.Band(nL) * env) * (0.4f + 0.6f * p); r = (thump + v.b.Band(nR) * env) * (0.4f + 0.6f * p);
                    break;
                }
                case Moment.Land:
                {
                    v.ph1 += (55f + 40f * Decay(t, 0.02f)) * dt;
                    v.s1 += 0.05f * ((nL + nR) * 0.5f - v.s1);
                    a = (MathF.Sin(6.2831853f * v.ph1) * Decay(t, 0.05f) + v.s1 * 3f * Decay(t, 0.03f)) * Attack(t, 0.001f) * (0.3f + 0.7f * p);
                    l = r = a;
                    break;
                }
            }

            float left = Seconds[(int)v.type] - t;
            float g = left < 0.03f ? v.gain * Math.Max(0f, left / 0.03f) : v.gain;
            l *= g; r *= g;
            v.t = t + dt;
            if (v.t >= Seconds[(int)v.type]) v.on = false;
        }
    }
}
