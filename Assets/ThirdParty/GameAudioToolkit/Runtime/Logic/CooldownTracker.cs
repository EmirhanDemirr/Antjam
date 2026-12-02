namespace GameAudioToolkit
{
    /// <summary>Blocks re-triggering for a number of seconds. Time is passed in, so it is testable.</summary>
    public sealed class CooldownTracker
    {
        double _lastTime = double.NegativeInfinity;

        /// <summary>True if allowed (and records the time); false if still cooling down. cooldown &lt;= 0 always allows.</summary>
        public bool TryConsume(double now, float cooldownSeconds)
        {
            if (cooldownSeconds > 0f && now - _lastTime < cooldownSeconds) return false;
            _lastTime = now;
            return true;
        }

        public bool IsCoolingDown(double now, float cooldownSeconds)
        {
            return cooldownSeconds > 0f && now - _lastTime < cooldownSeconds;
        }

        public void Reset() { _lastTime = double.NegativeInfinity; }
    }
}
