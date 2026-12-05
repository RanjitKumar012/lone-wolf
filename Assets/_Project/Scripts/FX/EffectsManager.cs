using System.Collections.Generic;
using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Pooled visual effects for gunfire: bullet tracers (LineRenderers) and impact sparks.
    /// Effects are re-used instead of created and destroyed for every bullet.
    /// </summary>
    public class EffectsManager : MonoBehaviour
    {
        public static EffectsManager Instance { get; private set; }

        [SerializeField] private Material playerTracerMaterial;
        [SerializeField] private Material enemyTracerMaterial;
        [SerializeField] private float tracerLifetime = 0.06f;
        [SerializeField] private float tracerWidth = 0.035f;

        [SerializeField] private ImpactEffect surfaceImpactPrefab;
        [SerializeField] private ImpactEffect fleshImpactPrefab;

        private readonly Queue<LineRenderer> tracerPool = new Queue<LineRenderer>();
        private readonly List<(LineRenderer line, float endTime)> activeTracers = new List<(LineRenderer, float)>();
        private readonly Queue<ImpactEffect> surfacePool = new Queue<ImpactEffect>();
        private readonly Queue<ImpactEffect> fleshPool = new Queue<ImpactEffect>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            for (int i = activeTracers.Count - 1; i >= 0; i--)
            {
                if (Time.time < activeTracers[i].endTime) continue;
                LineRenderer line = activeTracers[i].line;
                line.gameObject.SetActive(false);
                tracerPool.Enqueue(line);
                activeTracers.RemoveAt(i);
            }
        }

        public void SpawnTracer(Vector3 from, Vector3 to, bool fromPlayer)
        {
            LineRenderer line = tracerPool.Count > 0 ? tracerPool.Dequeue() : CreateTracer();
            line.sharedMaterial = fromPlayer ? playerTracerMaterial : enemyTracerMaterial;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.gameObject.SetActive(true);
            activeTracers.Add((line, Time.time + tracerLifetime));
        }

        public void SpawnImpact(Vector3 point, Vector3 normal, bool flesh)
        {
            Queue<ImpactEffect> pool = flesh ? fleshPool : surfacePool;
            ImpactEffect prefab = flesh ? fleshImpactPrefab : surfaceImpactPrefab;
            if (prefab == null) return;

            ImpactEffect effect = pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab, transform);
            effect.Play(point + normal * 0.02f, normal, () => pool.Enqueue(effect));
        }

        private LineRenderer CreateTracer()
        {
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = tracerWidth;
            line.endWidth = tracerWidth * 0.5f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            go.SetActive(false);
            return line;
        }
    }
}
