using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Procedural animation for the soldiers built from simple shapes (player and enemies):
    /// legs swing and the body bobs based on how fast the soldier is moving, and the
    /// soldier falls over when its Health reaches zero. It works out the speed itself from
    /// position changes, so it works with both CharacterController and NavMeshAgent.
    /// </summary>
    public class SoldierAnimator : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Health health;

        [SerializeField] private float strideAngle = 38f;
        [Tooltip("Leg cycles per metre travelled.")]
        [SerializeField] private float stepsPerMetre = 0.55f;
        [SerializeField] private float bobHeight = 0.06f;
        [SerializeField] private float fallSpeed = 5f;

        private Vector3 lastPosition;
        private Vector3 bodyStartPos;
        private float phase;
        private float smoothedSpeed;
        private bool dead;

        private void Awake()
        {
            lastPosition = transform.position;
            if (body != null) bodyStartPos = body.localPosition;
            if (health == null) health = GetComponentInParent<Health>();
            if (health != null) health.Died += OnDied;
        }

        private void OnDestroy()
        {
            if (health != null) health.Died -= OnDied;
        }

        private void LateUpdate()
        {
            if (dead)
            {
                // Pivot is at the feet, so rotating around X tips the soldier backwards.
                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(-85f, 0f, 0f),
                    1f - Mathf.Exp(-fallSpeed * Time.deltaTime));
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 delta = transform.position - lastPosition;
            delta.y = 0f;
            lastPosition = transform.position;

            float speed = Time.deltaTime > 0f ? delta.magnitude / dt : 0f;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 1f - Mathf.Exp(-10f * dt));

            phase += smoothedSpeed * stepsPerMetre * Mathf.PI * 2f * Time.deltaTime;
            float amount = Mathf.Clamp01(smoothedSpeed / 3f);
            float swing = Mathf.Sin(phase) * strideAngle * amount;

            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (body != null)
                body.localPosition = bodyStartPos + Vector3.up * (Mathf.Abs(Mathf.Cos(phase)) * bobHeight * amount);
        }

        private void OnDied() => dead = true;
    }
}
