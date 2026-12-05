using System;
using System.Collections;
using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// The player's assault rifle: automatic fire, aiming, bullet spread, recoil, a
    /// magazine with reloading, and reserve ammo.
    ///
    /// Bullets are instant raycasts from the centre of the screen (where the crosshair is),
    /// which is how most third-person shooters do it. The tracer line is drawn from the
    /// gun's muzzle to the hit point so it still looks like the gun fired it.
    /// </summary>
    public class PlayerShooter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ThirdPersonCamera cameraRig;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private Transform muzzle;
        [SerializeField] private MuzzleFlash muzzleFlash;

        [Header("Damage")]
        [SerializeField] private float damage = 25f;
        [SerializeField] private float range = 150f;
        [Tooltip("Shots per second while the fire button is held.")]
        [SerializeField] private float fireRate = 9f;

        [Header("Ammo")]
        [SerializeField] private int magazineSize = 30;
        [SerializeField] private int startingReserve = 120;
        [SerializeField] private int maxReserve = 240;
        [SerializeField] private float reloadTime = 1.6f;

        [Header("Spread (degrees)")]
        [SerializeField] private float hipSpread = 2.2f;
        [SerializeField] private float aimSpread = 0.35f;
        [SerializeField] private float movingSpread = 1.5f;
        [SerializeField] private float spreadPerShot = 0.35f;
        [SerializeField] private float maxExtraSpread = 4f;
        [SerializeField] private float spreadRecovery = 6f;

        [Header("Recoil (degrees)")]
        [SerializeField] private float recoilUp = 0.7f;
        [SerializeField] private float recoilSide = 0.25f;
        [SerializeField] private float aimRecoilMultiplier = 0.6f;

        private float nextFireTime;
        private float extraSpread;
        private bool dryFireLatched;

        public event Action<int, int> AmmoChanged;   // magazine, reserve
        public event Action Fired;
        public event Action<HitResult> HitEnemy;
        public event Action ReloadStarted;
        public event Action ReloadFinished;
        public event Action DryFired;

        public int Ammo { get; private set; }
        public int Reserve { get; private set; }
        public int MagazineSize => magazineSize;
        public bool IsReloading { get; private set; }
        public bool IsAiming { get; private set; }
        public bool IsFiring { get; private set; }

        /// <summary>Current total spread in degrees (the crosshair uses this).</summary>
        public float CurrentSpread
        {
            get
            {
                float baseSpread = IsAiming ? aimSpread : hipSpread;
                if (movement != null && movement.Speed > 0.5f) baseSpread += movingSpread * (IsAiming ? 0.4f : 1f);
                return baseSpread + extraSpread;
            }
        }

        private void Awake()
        {
            Ammo = magazineSize;
            Reserve = startingReserve;
        }

        private void Start()
        {
            AmmoChanged?.Invoke(Ammo, Reserve);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying)
            {
                IsAiming = false;
                IsFiring = false;
                if (cameraRig != null) cameraRig.Aiming = false;
                return;
            }

            IsAiming = InputHelper.AimHeld() && !IsReloading;
            if (cameraRig != null) cameraRig.Aiming = IsAiming;

            extraSpread = Mathf.MoveTowards(extraSpread, 0f, spreadRecovery * Time.deltaTime);

            if (InputHelper.ReloadPressed()) TryReload();

            bool trigger = InputHelper.FireHeld();
            IsFiring = trigger && !IsReloading && Ammo > 0;
            if (!trigger) dryFireLatched = false;

            if (trigger && !IsReloading && Time.time >= nextFireTime)
            {
                if (Ammo > 0)
                {
                    Fire();
                }
                else if (!dryFireLatched)
                {
                    dryFireLatched = true;
                    DryFired?.Invoke();
                    TryReload(); // auto-reload on an empty magazine
                }
            }
        }

        /// <summary>Adds reserve ammo. Returns false if the reserve is already full.</summary>
        public bool AddAmmo(int amount)
        {
            if (Reserve >= maxReserve) return false;
            Reserve = Mathf.Min(maxReserve, Reserve + amount);
            AmmoChanged?.Invoke(Ammo, Reserve);
            return true;
        }

        private void Fire()
        {
            Ammo--;
            nextFireTime = Time.time + 1f / fireRate;

            // 1) Aim ray through the centre of the screen, randomly offset inside the spread cone.
            Camera cam = cameraRig.Cam;
            Vector2 random = UnityEngine.Random.insideUnitCircle * CurrentSpread;
            Vector3 direction = cam.transform.rotation * (Quaternion.Euler(-random.y, random.x, 0f) * Vector3.forward);
            var ray = new Ray(cam.transform.position, direction);

            // 2) Find what the bullet hits (the player is on "Ignore Raycast", so never hits itself).
            Vector3 endPoint = ray.GetPoint(range);
            bool hitEnemy = false;
            if (CombatUtils.Raycast(ray, range, Physics.DefaultRaycastLayers, transform, out RaycastHit hit))
            {
                endPoint = hit.point;
                HitResult result = CombatUtils.ApplyDamage(hit.collider, damage, hit.point, gameObject);
                hitEnemy = result.HitDamageable;

                if (EffectsManager.Instance != null)
                    EffectsManager.Instance.SpawnImpact(hit.point, hit.normal, result.HitDamageable);

                if (result.HitDamageable) HitEnemy?.Invoke(result);
            }

            // 3) Feedback: tracer, muzzle flash, recoil, spread.
            if (EffectsManager.Instance != null && muzzle != null)
                EffectsManager.Instance.SpawnTracer(muzzle.position, endPoint, true);
            if (muzzleFlash != null) muzzleFlash.Flash();

            float recoilScale = IsAiming ? aimRecoilMultiplier : 1f;
            cameraRig.AddRecoil(recoilUp * recoilScale, recoilSide * recoilScale);
            extraSpread = Mathf.Min(maxExtraSpread, extraSpread + spreadPerShot);

            if (GameManager.Instance != null) GameManager.Instance.RegisterShot(hitEnemy);
            Fired?.Invoke();
            AmmoChanged?.Invoke(Ammo, Reserve);
        }

        private void TryReload()
        {
            if (IsReloading || Ammo >= magazineSize || Reserve <= 0) return;
            StartCoroutine(ReloadRoutine());
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            ReloadStarted?.Invoke();

            yield return new WaitForSeconds(reloadTime);

            int needed = magazineSize - Ammo;
            int taken = Mathf.Min(needed, Reserve);
            Ammo += taken;
            Reserve -= taken;

            IsReloading = false;
            ReloadFinished?.Invoke();
            AmmoChanged?.Invoke(Ammo, Reserve);
        }
    }
}
