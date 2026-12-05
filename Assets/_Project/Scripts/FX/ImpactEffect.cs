using System;
using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// A tiny bullet-impact effect: a small glowing shape that pops out and shrinks away.
    /// Returned to the EffectsManager pool when finished.
    /// </summary>
    public class ImpactEffect : MonoBehaviour
    {
        [SerializeField] private float lifetime = 0.18f;
        [SerializeField] private float maxScale = 0.25f;

        private float startTime;
        private Action onFinished;

        public void Play(Vector3 position, Vector3 normal, Action finished)
        {
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal));
            transform.localScale = Vector3.one * 0.01f;
            startTime = Time.time;
            onFinished = finished;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float t = (Time.time - startTime) / lifetime;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                onFinished?.Invoke();
                onFinished = null;
                return;
            }

            // Quick pop out, then shrink.
            float size = t < 0.3f ? Mathf.Lerp(0.01f, maxScale, t / 0.3f) : Mathf.Lerp(maxScale, 0f, (t - 0.3f) / 0.7f);
            transform.localScale = Vector3.one * size;
        }
    }
}
