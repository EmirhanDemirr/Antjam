using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// The no-code way to feed the audio: put this on the player's Rigidbody.
    /// It reports position and velocity every physics step; the wind comes from FlightAudio.WindAt if the game has
    /// set it, otherwise from the fields below (which the flight code may write).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FlightAudioProbe : MonoBehaviour
    {
        [Tooltip("Wind at the player (m/s). Ignored when FlightAudio.WindAt is set.")]
        public Vector3 wind;
        [Range(0f, 1f)] public float turbulence;
        [Tooltip("0 = wings spread, 1 = folded for a dive.")]
        [Range(0f, 1f)] public float dive;
        [Tooltip("On while standing on the ground. With autoGround the probe finds out by itself.")]
        public bool grounded;
        public bool autoGround = true;
        [Tooltip("Height of the pivot above the feet, plus a little.")]
        public float groundCheckDistance = 0.6f;
        public LayerMask groundMask = ~0;

        Rigidbody _body;

        void Awake() { _body = GetComponent<Rigidbody>(); }

        void FixedUpdate()
        {
            Vector3 position = _body.position;
            if (FlightAudio.WindAt != null) wind = FlightAudio.WindAt(position);
            if (autoGround)
                grounded = Physics.Raycast(position + Vector3.up * 0.05f, Vector3.down, groundCheckDistance + 0.05f, groundMask, QueryTriggerInteraction.Ignore);

            FlightAudio.Report(new FlightAudioState
            {
                position = position,
                velocity = _body.linearVelocity,
                wind = wind,
                turbulence = turbulence,
                grounded = grounded,
                dive = dive,
                bank = -transform.right.y,
            });
        }
    }
}
