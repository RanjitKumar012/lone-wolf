using UnityEngine;

namespace LoneWolf
{
    /// <summary>Result of applying a bullet hit to a collider.</summary>
    public struct HitResult
    {
        public bool HitDamageable; // hit something with Health
        public bool Headshot;      // hit a weak-spot hitbox
        public bool Killed;        // this hit killed the target
    }

    /// <summary>Shared raycast and damage helpers used by the player and the enemies.</summary>
    public static class CombatUtils
    {
        // Re-used buffer, so raycasts don't allocate garbage every shot.
        private static readonly RaycastHit[] Buffer = new RaycastHit[16];

        /// <summary>
        /// Raycast that ignores every collider belonging to <paramref name="ignoreRoot"/>
        /// (e.g. the shooter's own body) and ignores trigger colliders (pickups).
        /// </summary>
        public static bool Raycast(Ray ray, float maxDistance, int layerMask, Transform ignoreRoot, out RaycastHit closest)
        {
            int count = Physics.RaycastNonAlloc(ray, Buffer, maxDistance, layerMask, QueryTriggerInteraction.Ignore);
            closest = default;
            float best = float.MaxValue;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                RaycastHit h = Buffer[i];
                if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot)) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    closest = h;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Applies damage to whatever was hit, using hitbox multipliers.</summary>
        public static HitResult ApplyDamage(Collider collider, float damage, Vector3 point, GameObject attacker)
        {
            var result = new HitResult();
            if (collider == null) return result;

            Health health;
            float multiplier = 1f;

            var hitbox = collider.GetComponent<Hitbox>();
            if (hitbox != null)
            {
                health = hitbox.Owner;
                multiplier = hitbox.DamageMultiplier;
                result.Headshot = hitbox.IsWeakSpot;
            }
            else
            {
                health = collider.GetComponentInParent<Health>();
            }

            if (health == null || health.IsDead) return result;

            result.HitDamageable = true;
            health.TakeDamage(damage * multiplier, point, attacker);
            result.Killed = health.IsDead;
            return result;
        }
    }
}
