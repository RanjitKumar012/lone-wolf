using UnityEngine;

namespace LoneWolf
{
    /// <summary>Shows the muzzle-flash object (and an optional light) for a split second.</summary>
    public class MuzzleFlash : MonoBehaviour
    {
        [SerializeField] private GameObject flashVisual;
        [SerializeField] private Light flashLight;
        [SerializeField] private float duration = 0.05f;

        private float hideTime;

        private void Awake()
        {
            SetVisible(false);
        }

        public void Flash()
        {
            hideTime = Time.time + duration;
            if (flashVisual != null)
                flashVisual.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            SetVisible(true);
        }

        private void Update()
        {
            if (Time.time >= hideTime) SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (flashVisual != null && flashVisual.activeSelf != visible) flashVisual.SetActive(visible);
            if (flashLight != null) flashLight.enabled = visible;
        }
    }
}
