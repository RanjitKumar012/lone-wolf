using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// A collider that forwards damage to the <see cref="Health"/> on its parent, with a
    /// multiplier. The enemy's head has a ×2 hitbox, so headshots do double damage.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Hitbox : MonoBehaviour
    {
        [SerializeField] private float damageMultiplier = 1f;

        private Health owner;

        public float DamageMultiplier => damageMultiplier;
        public bool IsWeakSpot => damageMultiplier > 1f;
        public Health Owner => owner != null ? owner : owner = GetComponentInParent<Health>();
    }
}
