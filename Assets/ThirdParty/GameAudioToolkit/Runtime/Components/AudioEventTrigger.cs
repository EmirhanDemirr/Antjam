using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// No-code sound trigger. Pick when to play (Start, OnEnable, collisions, triggers) or call Play()
    /// from a UnityEvent (Button.onClick) or an Animation Event.
    /// </summary>
    [AddComponentMenu("Game Audio/Audio Event Trigger")]
    public class AudioEventTrigger : MonoBehaviour
    {
        public enum PlayOn { Manual, Start, OnEnable, CollisionEnter, TriggerEnter, CollisionEnter2D, TriggerEnter2D }

        [Tooltip("Assign an AudioEvent, or leave empty and use an id from the library.")]
        public AudioEvent audioEvent;
        public string eventId;
        public PlayOn playOn = PlayOn.Manual;

        [Tooltip("Sound moves with this object. Off = plays where it started. Collisions always play at the contact point.")]
        public bool followThisObject = true;
        [Tooltip("Force 2D (no position), e.g. UI.")]
        public bool play2D = false;

        [Header("Collisions / Triggers")]
        [Tooltip("Only react to objects with this tag (empty = any).")]
        public string requiredTag = "";
        [Tooltip("Ignore collisions slower than this (m/s). Stops rattling/jitter spam.")]
        [Min(0f)] public float minImpactSpeed = 0.5f;
        [Tooltip("Scale volume by impact speed: full volume at this speed. 0 = off.")]
        [Min(0f)] public float fullVolumeImpactSpeed = 0f;

        [Tooltip("Stop a looping sound when this object is disabled/destroyed.")]
        public bool stopOnDisable = true;
        [Min(0f)] public float stopFadeSeconds = 0.1f;

        AudioHandle _handle;

        /// <summary>The most recent sound started by this trigger.</summary>
        public AudioHandle LastHandle => _handle;

        AudioEvent Resolve() { return audioEvent != null ? audioEvent : (string.IsNullOrEmpty(eventId) ? null : GameAudio.Find(eventId)); }

        /// <summary>Play now (for UnityEvents / Animation Events).</summary>
        public void Play()
        {
            var e = Resolve();
            if (e == null) return;
            if (play2D) _handle = GameAudio.Play(e);
            else if (followThisObject) _handle = GameAudio.Play(e, transform);
            else _handle = GameAudio.Play(e, transform.position);
        }

        /// <summary>Stop the last sound started by this trigger.</summary>
        public void Stop() { _handle.Stop(stopFadeSeconds); }

        void PlayAt(Vector3 point, float speed)
        {
            var e = Resolve();
            if (e == null) return;
            _handle = play2D ? GameAudio.Play(e) : GameAudio.Play(e, point);
            if (fullVolumeImpactSpeed > 0f) _handle.SetVolume(Mathf.Clamp01(speed / fullVolumeImpactSpeed));
        }

        bool TagOk(GameObject other) { return string.IsNullOrEmpty(requiredTag) || other.CompareTag(requiredTag); }

        void Start() { if (playOn == PlayOn.Start) Play(); }
        void OnEnable() { if (playOn == PlayOn.OnEnable) Play(); }
        void OnDisable() { if (stopOnDisable && _handle.IsValid && _handle.Source != null && _handle.Source.loop) _handle.Stop(stopFadeSeconds); }

        void OnCollisionEnter(Collision c)
        {
            if (playOn != PlayOn.CollisionEnter || !TagOk(c.gameObject)) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed < minImpactSpeed) return;
            PlayAt(c.contactCount > 0 ? c.GetContact(0).point : transform.position, speed);
        }

        void OnTriggerEnter(Collider other)
        {
            if (playOn != PlayOn.TriggerEnter || !TagOk(other.gameObject)) return;
            Play();
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (playOn != PlayOn.CollisionEnter2D || !TagOk(c.gameObject)) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed < minImpactSpeed) return;
            PlayAt(c.contactCount > 0 ? (Vector3)c.GetContact(0).point : transform.position, speed);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (playOn != PlayOn.TriggerEnter2D || !TagOk(other.gameObject)) return;
            Play();
        }
    }
}
