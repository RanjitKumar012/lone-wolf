using UnityEditor;
using UnityEngine;

namespace LoneWolf.EditorTools
{
    /// <summary>
    /// Small helpers for testing in Play mode. They only exist in the editor,
    /// never in a build.
    /// </summary>
    public static class DebugTools
    {
        [MenuItem("Lone Wolf/Debug/Aim At Nearest Enemy %#e", priority = 40)]
        public static void AimAtNearestEnemy()
        {
            var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
            if (cam == null) return;

            EnemyAI nearest = null;
            float best = float.MaxValue;
            foreach (EnemyAI enemy in Object.FindObjectsByType<EnemyAI>())
            {
                if (enemy.GetComponent<Health>().IsDead) continue;
                float d = (enemy.transform.position - cam.transform.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = enemy;
                }
            }

            if (nearest == null)
            {
                Debug.Log("[Lone Wolf] No living enemies.");
                return;
            }

            cam.LookAt(nearest.transform.position + Vector3.up * 1.2f);
            Debug.Log($"[Lone Wolf] Aiming at {nearest.name}, {Mathf.Sqrt(best):0} m away.");
        }

        [MenuItem("Lone Wolf/Debug/Kill All Enemies %#k", priority = 41)]
        public static void KillAllEnemies()
        {
            int count = 0;
            foreach (EnemyAI enemy in Object.FindObjectsByType<EnemyAI>())
            {
                Health health = enemy.GetComponent<Health>();
                if (health.IsDead) continue;
                health.TakeDamage(99999f, enemy.transform.position, null);
                count++;
            }
            Debug.Log($"[Lone Wolf] Killed {count} enemies.");
        }

        [MenuItem("Lone Wolf/Debug/Aim At Nearest Enemy %#e", true)]
        [MenuItem("Lone Wolf/Debug/Kill All Enemies %#k", true)]
        private static bool CanUseInPlayMode() => Application.isPlaying;
    }
}
