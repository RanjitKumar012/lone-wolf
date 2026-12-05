using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Over-the-shoulder third-person camera (like mobile battle-royale games):
    ///  • the mouse rotates the camera around the player (yaw / pitch)
    ///  • holding Aim moves it closer to the shoulder and zooms in (lower field of view)
    ///  • a sphere-cast stops the camera from going through walls
    ///  • weapon recoil kicks the view up
    /// On the start screen it slowly orbits the player instead.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;

        [Header("Position")]
        [SerializeField] private float pivotHeight = 1.6f;
        [Tooltip("Camera offset from the pivot when not aiming (x = right shoulder, z = behind).")]
        [SerializeField] private Vector3 normalOffset = new Vector3(0.95f, 0.2f, -3.3f);
        [Tooltip("Camera offset from the pivot while aiming.")]
        [SerializeField] private Vector3 aimOffset = new Vector3(1.0f, 0.05f, -2.1f);

        [Header("Zoom")]
        [SerializeField] private float normalFov = 60f;
        [SerializeField] private float aimFov = 40f;
        [SerializeField] private float aimTransitionSpeed = 8f;

        [Header("Mouse")]
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        [SerializeField] private float sensitivity = 0.12f;
        [SerializeField] private float aimSensitivityMultiplier = 0.6f;
        [SerializeField] private float minPitch = -35f;
        [SerializeField] private float maxPitch = 60f;

        [Header("Collision")]
        [SerializeField] private float collisionRadius = 0.25f;

        [Header("Recoil")]
        [Tooltip("How fast the view settles back after recoil (per second).")]
        [SerializeField] private float recoilRecovery = 6f;
        [SerializeField] private float maxRecoil = 6f;

        [Header("Menu")]
        [SerializeField] private float menuOrbitSpeed = 8f;

        private Camera cam;
        private float yaw;
        private float pitch = 10f;
        private float aimBlend;
        private float shakeTime;
        private float shakeStrength;
        private Vector2 recoil; // x = pitch kick (up is negative), y = yaw kick
        private float playingTime;

        // Browsers can report one huge mouse jump when the cursor gets locked,
        // so look input is ignored for a moment and single-frame spikes are capped.
        private const float LookWarmup = 0.15f;
        private const float MaxLookDeltaPerFrame = 120f;

        public Camera Cam => cam;
        public float Yaw => yaw;
        public bool Aiming { get; set; }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (target != null) yaw = target.eulerAngles.y;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            GameManager gm = GameManager.Instance;
            GameState state = gm != null ? gm.State : GameState.Playing;

            playingTime = state == GameState.Playing ? playingTime + Time.unscaledDeltaTime : 0f;

            if (state == GameState.Playing && playingTime > LookWarmup)
            {
                Vector2 delta = Vector2.ClampMagnitude(InputHelper.LookDelta(), MaxLookDeltaPerFrame);
                float sens = sensitivity * (Aiming ? aimSensitivityMultiplier : 1f);
                yaw += delta.x * sens;
                pitch -= delta.y * sens;
            }
            else if (state == GameState.Menu)
            {
                yaw += menuOrbitSpeed * Time.deltaTime; // slow cinematic orbit on the start screen
                pitch = Mathf.Lerp(pitch, 8f, Time.deltaTime);
            }

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            float aimTarget = Aiming && state == GameState.Playing ? 1f : 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, aimTarget, aimTransitionSpeed * Time.deltaTime);
            float t = aimBlend * aimBlend * (3f - 2f * aimBlend); // smoothstep

            // Recoil is kept separate from the aim and settles back on its own.
            recoil = Vector2.Lerp(recoil, Vector2.zero, 1f - Mathf.Exp(-recoilRecovery * Time.deltaTime));
            Quaternion rotation = Quaternion.Euler(Mathf.Clamp(pitch + recoil.x, minPitch, maxPitch), yaw + recoil.y, 0f);
            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Vector3 desired = pivot + rotation * Vector3.Lerp(normalOffset, aimOffset, t);

            // Keep the camera on this side of walls. The player is on the "Ignore Raycast"
            // layer, so the default raycast layers never hit the player's own body.
            Vector3 toCamera = desired - pivot;
            float distance = toCamera.magnitude;
            if (distance > 0.001f &&
                Physics.SphereCast(pivot, collisionRadius, toCamera / distance, out RaycastHit hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                desired = pivot + toCamera / distance * Mathf.Max(0.2f, hit.distance - 0.05f);
            }

            if (shakeTime > 0f)
            {
                shakeTime -= Time.deltaTime;
                desired += Random.insideUnitSphere * shakeStrength * Mathf.Clamp01(shakeTime * 6f);
            }

            transform.SetPositionAndRotation(desired, rotation);
            cam.fieldOfView = Mathf.Lerp(normalFov, aimFov, t);
        }

        /// <summary>Points the camera at a world position (used by the debug tools and cut-aways).</summary>
        public void LookAt(Vector3 worldPoint)
        {
            if (target == null) return;
            // The camera orbits beside the player, so its position depends on the angle.
            // A few iterations converge on the angle whose view passes through the point.
            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Vector3 from = transform.position;
            for (int i = 0; i < 6; i++)
            {
                Vector3 direction = worldPoint - from;
                if (direction.sqrMagnitude < 0.0001f) return;
                Vector3 euler = Quaternion.LookRotation(direction).eulerAngles;
                yaw = euler.y;
                pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), minPitch, maxPitch);
                from = pivot + Quaternion.Euler(pitch, yaw, 0f) * Vector3.Lerp(normalOffset, aimOffset, aimBlend);
            }
            recoil = Vector2.zero;
        }

        /// <summary>Weapon recoil: kicks the view up and a little sideways, then settles back.</summary>
        public void AddRecoil(float verticalKick, float horizontalKick)
        {
            recoil.x = Mathf.Max(recoil.x - verticalKick, -maxRecoil);
            recoil.y = Mathf.Clamp(recoil.y + Random.Range(-horizontalKick, horizontalKick), -maxRecoil, maxRecoil);
        }

        public void Shake(float strength, float duration)
        {
            shakeStrength = strength;
            shakeTime = duration;
        }
    }
}
