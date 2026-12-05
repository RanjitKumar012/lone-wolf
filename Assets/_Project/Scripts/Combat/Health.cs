using System;
using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Hit points for anything that can be damaged (the player and the enemies).
    /// Other scripts react through the events instead of checking health every frame.
    /// </summary>
    public class Health : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 100f;

        /// <summary>Damage amount, hit point, attacker.</summary>
        public event Action<float, Vector3, GameObject> Damaged;
        public event Action Died;
        /// <summary>Current health as 0..1 (for health bars).</summary>
        public event Action<float> Changed;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float Normalized => maxHealth <= 0f ? 0f : Current / maxHealth;

        private void Awake()
        {
            Current = maxHealth;
        }

        /// <summary>Used by the wave system to make later enemies tougher.</summary>
        public void SetMaxHealth(float value)
        {
            maxHealth = Mathf.Max(1f, value);
            Current = maxHealth;
            Changed?.Invoke(Normalized);
        }

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject attacker)
        {
            if (IsDead || amount <= 0f) return;

            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount, hitPoint, attacker);
            Changed?.Invoke(Normalized);

            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        /// <summary>Returns false if already at full health (so pickups aren't wasted).</summary>
        public bool Heal(float amount)
        {
            if (IsDead || Current >= maxHealth) return false;
            Current = Mathf.Min(maxHealth, Current + amount);
            Changed?.Invoke(Normalized);
            return true;
        }
    }
}
