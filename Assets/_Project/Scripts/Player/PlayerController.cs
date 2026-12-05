using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Small "hub" on the player that connects its parts: when the player's Health runs
    /// out it freezes movement and tells the GameManager the match is lost. Enemies and
    /// pickups use it to recognise the player.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerShooter shooter;
        [SerializeField] private ThirdPersonCamera cameraRig;

        public Health Health { get; private set; }
        public PlayerShooter Shooter => shooter;
        public PlayerMovement Movement => movement;

        /// <summary>Point enemies aim at (chest height).</summary>
        public Vector3 AimPoint => transform.position + Vector3.up * 1.3f;

        private void Awake()
        {
            Health = GetComponent<Health>();
            Health.Died += OnDied;
            Health.Damaged += OnDamaged;
        }

        private void OnDestroy()
        {
            if (Health == null) return;
            Health.Died -= OnDied;
            Health.Damaged -= OnDamaged;
        }

        private void OnDamaged(float amount, Vector3 point, GameObject attacker)
        {
            if (cameraRig != null) cameraRig.Shake(0.08f, 0.15f);
        }

        private void OnDied()
        {
            if (movement != null) movement.Freeze();
            if (shooter != null) shooter.enabled = false;
            if (GameManager.Instance != null) GameManager.Instance.PlayerDied();
        }
    }
}
