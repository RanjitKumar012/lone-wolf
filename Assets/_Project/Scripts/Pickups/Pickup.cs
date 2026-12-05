using System;
using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Health pack or ammo box. Walk into it to collect it. Placed pickups respawn after
    /// a while; pickups dropped by enemies disappear once taken (or after a timeout).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Pickup : MonoBehaviour
    {
        public enum PickupType
        {
            Health,
            Ammo
        }

        [SerializeField] private PickupType type = PickupType.Health;
        [SerializeField] private int amount = 40;
        [Tooltip("Seconds until it reappears. 0 = never (enemy drops).")]
        [SerializeField] private float respawnTime = 25f;
        [Tooltip("Dropped pickups vanish after this many seconds. 0 = never.")]
        [SerializeField] private float despawnAfter = 0f;
        [SerializeField] private Transform visual;
        [SerializeField] private float spinSpeed = 90f;

        /// <summary>Raised when any pickup is collected (for sounds and UI messages).</summary>
        public static event Action<Pickup> AnyCollected;

        public PickupType Type => type;
        public int Amount => amount;

        private Collider trigger;
        private float respawnAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AnyCollected = null;

        private void Awake()
        {
            trigger = GetComponent<Collider>();
            trigger.isTrigger = true;
            if (despawnAfter > 0f) Destroy(gameObject, despawnAfter);
        }

        private void Update()
        {
            if (visual != null)
            {
                visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
                visual.localPosition = Vector3.up * (0.1f * Mathf.Sin(Time.time * 2.5f));
            }

            if (respawnAt > 0f && Time.time >= respawnAt)
            {
                respawnAt = -1f;
                SetAvailable(true);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.Health.IsDead) return;

            bool used = type == PickupType.Health
                ? player.Health.Heal(amount)
                : player.Shooter != null && player.Shooter.AddAmmo(amount);
            if (!used) return; // e.g. already at full health

            AnyCollected?.Invoke(this);

            if (respawnTime > 0f)
            {
                SetAvailable(false);
                respawnAt = Time.time + respawnTime;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void SetAvailable(bool available)
        {
            trigger.enabled = available;
            if (visual != null) visual.gameObject.SetActive(available);
        }
    }
}
