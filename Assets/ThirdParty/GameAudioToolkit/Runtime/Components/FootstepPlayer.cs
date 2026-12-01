using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// Call PlayFootstep() from an Animation Event on each foot contact (or from your movement code).
    /// It raycasts down, reads the ground's Physics Material name / tag and plays the matching event.
    /// </summary>
    [AddComponentMenu("Game Audio/Footstep Player")]
    public class FootstepPlayer : MonoBehaviour
    {
        public FootstepSurfaceSet surfaceSet;
        [Tooltip("Ray starts this far above the object's pivot (pivot is usually at the feet).")]
        public float rayStartHeight = 0.5f;
        [Tooltip("How far down to look for ground, measured from the ray start.")]
        public float rayLength = 1.5f;
        public LayerMask groundLayers = ~0;
        [Tooltip("Play the default event even if no ground was hit (e.g. no colliders yet).")]
        public bool playWhenNoGround = false;
        [Tooltip("Use 2D physics (Physics2D.Raycast) for 2D games. Uses tag + Physics Material 2D name.")]
        public bool use2DPhysics = false;

        /// <summary>Surface name of the last step (material or tag), for debugging.</summary>
        public string LastSurface { get; private set; }

        /// <summary>Animation Event / gameplay entry point.</summary>
        public void PlayFootstep()
        {
            if (surfaceSet == null) { Debug.LogWarning("[GameAudio] FootstepPlayer has no FootstepSurfaceSet.", this); return; }
            Vector3 origin = transform.position + Vector3.up * rayStartHeight;

            if (use2DPhysics)
            {
                var hit2 = Physics2D.Raycast(origin, Vector2.down, rayLength, groundLayers);
                if (hit2.collider != null)
                {
                    string mat = hit2.collider.sharedMaterial != null ? hit2.collider.sharedMaterial.name : null;
                    Step(surfaceSet.Resolve(mat, hit2.collider.tag), hit2.point, mat ?? hit2.collider.tag);
                    return;
                }
            }
            else if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayLength, groundLayers, QueryTriggerInteraction.Ignore))
            {
                string mat = hit.collider.sharedMaterial != null ? hit.collider.sharedMaterial.name : null;
                Step(surfaceSet.Resolve(mat, hit.collider.tag), hit.point, mat ?? hit.collider.tag);
                return;
            }

            if (playWhenNoGround) Step(surfaceSet.defaultEvent, transform.position, "(none)");
        }

        void Step(AudioEvent e, Vector3 point, string surface)
        {
            LastSurface = surface;
            if (e != null) GameAudio.Play(e, point);
        }

        void OnDrawGizmosSelected()
        {
            Vector3 origin = transform.position + Vector3.up * rayStartHeight;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(origin, origin + Vector3.down * rayLength);
        }
    }
}
