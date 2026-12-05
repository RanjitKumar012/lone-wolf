using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Dynamic crosshair: four lines that move apart to show the weapon's real bullet
    /// spread (wider when moving or shooting, tighter when aiming).
    /// </summary>
    public class Crosshair : MonoBehaviour
    {
        [SerializeField] private RectTransform top;
        [SerializeField] private RectTransform bottom;
        [SerializeField] private RectTransform left;
        [SerializeField] private RectTransform right;
        [SerializeField] private PlayerShooter shooter;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private float minGap = 6f;
        [SerializeField] private float smoothing = 18f;

        private float gap;

        private void LateUpdate()
        {
            if (shooter == null || worldCamera == null || canvasRect == null) return;

            // Convert the spread angle into canvas pixels for the current field of view.
            float halfFov = worldCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float pixels = Mathf.Tan(shooter.CurrentSpread * Mathf.Deg2Rad) / Mathf.Tan(halfFov) * canvasRect.rect.height * 0.5f;
            float target = Mathf.Max(minGap, pixels);
            gap = Mathf.Lerp(gap, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));

            top.anchoredPosition = new Vector2(0f, gap);
            bottom.anchoredPosition = new Vector2(0f, -gap);
            left.anchoredPosition = new Vector2(-gap, 0f);
            right.anchoredPosition = new Vector2(gap, 0f);
        }
    }
}
