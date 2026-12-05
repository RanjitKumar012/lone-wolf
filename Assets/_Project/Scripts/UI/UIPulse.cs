using UnityEngine;
using UnityEngine.UI;

namespace LoneWolf
{
    /// <summary>Gently pulses a UI element's size and transparency (e.g. "CLICK TO PLAY").</summary>
    public class UIPulse : MonoBehaviour
    {
        [SerializeField] private float speed = 3f;
        [SerializeField] private float scaleAmount = 0.06f;
        [Range(0f, 1f)] [SerializeField] private float minAlpha = 0.45f;

        private Graphic graphic;
        private Color baseColor;

        private void Awake()
        {
            graphic = GetComponent<Graphic>();
            if (graphic != null) baseColor = graphic.color;
        }

        private void Update()
        {
            float wave = (Mathf.Sin(Time.unscaledTime * speed) + 1f) * 0.5f;
            transform.localScale = Vector3.one * (1f + wave * scaleAmount);
            if (graphic == null) return;
            Color c = baseColor;
            c.a = baseColor.a * Mathf.Lerp(minAlpha, 1f, wave);
            graphic.color = c;
        }
    }
}
