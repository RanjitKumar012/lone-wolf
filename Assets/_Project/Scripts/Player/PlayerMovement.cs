using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Third-person movement with a CharacterController: walk, sprint and jump, always
    /// relative to where the camera is looking. While moving or aiming the soldier turns
    /// to face the camera direction (shooter-style strafing).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [SerializeField] private ThirdPersonCamera cameraRig;
        [SerializeField] private PlayerShooter shooter;

        [Header("Speeds (units / second)")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintSpeed = 7f;
        [SerializeField] private float aimSpeed = 2.8f;
        [SerializeField] private float acceleration = 12f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = -20f;

        [Header("Turning")]
        [SerializeField] private float turnSpeed = 720f;

        private CharacterController controller;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;

        public bool IsSprinting { get; private set; }
        public bool IsGrounded => controller.isGrounded;
        /// <summary>Current horizontal speed (used by the shooter for movement spread).</summary>
        public float Speed => horizontalVelocity.magnitude;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            bool canControl = gm == null || gm.IsPlaying;

            Vector2 input = canControl ? InputHelper.Move() : Vector2.zero;
            bool aiming = shooter != null && shooter.IsAiming;

            // Direction relative to the camera (W = where the camera looks).
            Quaternion yawRotation = Quaternion.Euler(0f, cameraRig != null ? cameraRig.Yaw : transform.eulerAngles.y, 0f);
            Vector3 wishDirection = yawRotation * new Vector3(input.x, 0f, input.y);

            IsSprinting = canControl && InputHelper.SprintHeld() && input.y > 0.1f && !aiming;
            float targetSpeed = aiming ? aimSpeed : IsSprinting ? sprintSpeed : walkSpeed;

            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wishDirection * targetSpeed,
                acceleration * targetSpeed * Time.deltaTime);

            // Gravity and jumping.
            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (canControl && controller.isGrounded && InputHelper.JumpPressed())
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

            // Face the camera direction when moving, aiming or shooting.
            bool shooting = shooter != null && shooter.IsFiring;
            if (canControl && (wishDirection.sqrMagnitude > 0.01f || aiming || shooting))
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, yawRotation,
                    turnSpeed * Time.deltaTime);
            }
        }

        /// <summary>Stops all movement (used when the player dies).</summary>
        public void Freeze()
        {
            horizontalVelocity = Vector3.zero;
            enabled = false;
        }
    }
}
