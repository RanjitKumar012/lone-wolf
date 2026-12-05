using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace LoneWolf.EditorTools
{
    /// <summary>
    /// Editor tool that generates the whole Lone Wolf scene: materials, the compound map,
    /// the player and enemy soldiers, pickups, effects, lighting, post-processing, audio
    /// and UI, with every Inspector reference connected.
    ///
    /// Menu:  Lone Wolf > 1. Import TextMeshPro Essentials   (first time only)
    ///        Lone Wolf > 2. Build Game Scene
    /// </summary>
    public static class LoneWolfBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/LoneWolf.unity";
        private const int IgnoreRaycastLayer = 2;

        // ====================================================================
        // Menu
        // ====================================================================

        [MenuItem("Lone Wolf/1. Import TextMeshPro Essentials", priority = 1)]
        public static void ImportTmpEssentials()
        {
            if (TmpEssentialsPresent())
            {
                Debug.Log("[Lone Wolf] TextMeshPro Essentials are already in the project.");
                return;
            }

            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui/package.json");
            string package = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(package, false);
            Debug.Log("[Lone Wolf] Importing TextMeshPro Essentials... then run 'Lone Wolf > 2. Build Game Scene'.");
        }

        [MenuItem("Lone Wolf/2. Build Game Scene", priority = 2)]
        public static void BuildGameScene()
        {
            if (!TmpEssentialsPresent())
            {
                ImportTmpEssentials();
                Debug.LogWarning("[Lone Wolf] TextMeshPro Essentials are being imported. Run 'Build Game Scene' again in a few seconds.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // New scene first: opening a scene unloads unused assets, so create assets after it.
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            CreateFolders();
            var m = new Mats();

            // ---- Prefabs ----
            BuildImpactPrefab("ImpactSurface", m.ImpactSurface, 0.22f);
            BuildImpactPrefab("ImpactFlesh", m.ImpactFlesh, 0.32f);
            BuildPickupPrefab("HealthPack", Pickup.PickupType.Health, 40, 25f, 0f, m);
            BuildPickupPrefab("AmmoBox", Pickup.PickupType.Ammo, 60, 25f, 0f, m);
            BuildPickupPrefab("AmmoDrop", Pickup.PickupType.Ammo, 30, 0f, 20f, m);
            BuildEnemyPrefab(m);
            AssetDatabase.SaveAssets();

            EnemyAI enemyPrefab = LoadPrefab<EnemyAI>("Enemy");
            Pickup healthPrefab = LoadPrefab<Pickup>("HealthPack");
            Pickup ammoPrefab = LoadPrefab<Pickup>("AmmoBox");
            Pickup dropPrefab = LoadPrefab<Pickup>("AmmoDrop");
            ImpactEffect surfaceImpact = LoadPrefab<ImpactEffect>("ImpactSurface");
            ImpactEffect fleshImpact = LoadPrefab<ImpactEffect>("ImpactFlesh");

            // ---- Scene ----
            new GameObject("GameManager").AddComponent<GameManager>();
            Transform environment = BuildEnvironment(m);
            PlayerController player = BuildPlayer(m, new Vector3(0f, 0f, -24f));
            ThirdPersonCamera camRig = SetupCamera(player);
            SetRef(player.GetComponent<PlayerMovement>(), "cameraRig", camRig);
            SetRef(player.GetComponent<PlayerShooter>(), "cameraRig", camRig);
            SetRef(player, "cameraRig", camRig);

            PlacePickups(healthPrefab, ammoPrefab, environment);
            WaveManager waves = BuildWaveManager(enemyPrefab, dropPrefab, player);
            BuildEffectsManager(m, surfaceImpact, fleshImpact);
            BuildAudio(player, waves);
            SetupLighting();
            SetupPostProcessing();
            BuildUI(player, waves, camRig.GetComponent<Camera>());
            ConfigurePlayerSettings();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player.gameObject;
            Debug.Log("[Lone Wolf] Scene built and saved to " + ScenePath +
                      ". Press Play, then click to start. WASD move, mouse look, LMB shoot, RMB aim, R reload, Shift sprint, Space jump, Esc pause.");
        }

        private static bool TmpEssentialsPresent() => AssetDatabase.FindAssets("t:TMP_Settings").Length > 0;

        private static void CreateFolders()
        {
            foreach (string f in new[] { "Scenes", "Materials", "Prefabs", "Settings" }) EnsureFolder($"{Root}/{f}");
        }

        // ====================================================================
        // Materials
        // ====================================================================

        private class Mats
        {
            public readonly Material Ground, Concrete, ConcreteDark, WallPaint, Roof, Wood, Sandbag, Metal;
            public readonly Material ContainerBlue, ContainerRed, ContainerGreen, ContainerOrange, BarrelRed, BarrelBlue;
            public readonly Material PlayerUniform, PlayerVest, PlayerHelmet, EnemyUniform, EnemyVest, EnemyHelmet;
            public readonly Material Skin, Boots, Gun, Visor, Flash;
            public readonly Material HealthWhite, HealthRed, AmmoGreen, Brass;
            public readonly Material ImpactSurface, ImpactFlesh, TracerPlayer, TracerEnemy;

            public Mats()
            {
                Ground = Lit("Ground", "B9A57F", 0.1f);
                Concrete = Lit("Concrete", "9C9B96", 0.15f);
                ConcreteDark = Lit("ConcreteDark", "6F6E6A", 0.1f);
                WallPaint = Lit("WallPaint", "CDBF9F", 0.15f);
                Roof = Lit("Roof", "565C63", 0.3f);
                Wood = Lit("Wood", "8C6339", 0.2f);
                Sandbag = Lit("Sandbag", "A8956A", 0.05f);
                Metal = Lit("Metal", "5D6268", 0.5f, 0.6f);
                ContainerBlue = Lit("ContainerBlue", "2F5C88", 0.35f, 0.3f);
                ContainerRed = Lit("ContainerRed", "963027", 0.35f, 0.3f);
                ContainerGreen = Lit("ContainerGreen", "3F6A3B", 0.35f, 0.3f);
                ContainerOrange = Lit("ContainerOrange", "C4742C", 0.35f, 0.3f);
                BarrelRed = Lit("BarrelRed", "A3302A", 0.4f, 0.4f);
                BarrelBlue = Lit("BarrelBlue", "2D5F9A", 0.4f, 0.4f);

                PlayerUniform = Lit("PlayerUniform", "56683E", 0.2f);
                PlayerVest = Lit("PlayerVest", "3B4230", 0.25f);
                PlayerHelmet = Lit("PlayerHelmet", "4D5C36", 0.35f);
                EnemyUniform = Lit("EnemyUniform", "6B2F2A", 0.2f);
                EnemyVest = Lit("EnemyVest", "2A2A2E", 0.25f);
                EnemyHelmet = Lit("EnemyHelmet", "1D1D21", 0.4f);
                Skin = Lit("Skin", "D9AC86", 0.3f);
                Boots = Lit("Boots", "2B2621", 0.2f);
                Gun = Lit("Gun", "26282C", 0.55f, 0.6f);
                Visor = Lit("Visor", "111317", 0.9f, 0.2f);
                Flash = Lit("MuzzleFlash", "FFD27A", 0f, 0f, Hex("FFB040") * 6f);

                HealthWhite = Lit("HealthWhite", "EDEDED", 0.3f);
                HealthRed = Lit("HealthRed", "D42A2A", 0.3f, 0f, Hex("FF3030") * 1.5f);
                AmmoGreen = Lit("AmmoGreen", "566335", 0.25f);
                Brass = Lit("Brass", "D4A84A", 0.7f, 0.9f, Hex("C08020") * 0.4f);

                ImpactSurface = Lit("ImpactSurface", "FFE3A0", 0f, 0f, Hex("FFC060") * 3f);
                ImpactFlesh = Lit("ImpactFlesh", "FF3A2A", 0f, 0f, Hex("FF2010") * 2.5f);
                TracerPlayer = Unlit("TracerPlayer", new Color(4f, 3.2f, 1.4f));
                TracerEnemy = Unlit("TracerEnemy", new Color(4f, 1.2f, 0.6f));
            }
        }

        private static Material Lit(string name, string hex, float smoothness, float metallic = 0f, Color? emission = null)
        {
            Material mat = GetOrCreateMaterial(name, Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", Hex(hex));
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Unlit(string name, Color hdrColor)
        {
            Material mat = GetOrCreateMaterial(name, Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", hdrColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateMaterial(string name, Shader shader)
        {
            string path = $"{Root}/Materials/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }

        // ====================================================================
        // Generic helpers
        // ====================================================================

        private static Transform Empty(string name, Transform parent, Vector3 localPos, Vector3 euler = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localEulerAngles = euler;
            return t;
        }

        /// <summary>Visual-only primitive (collider removed).</summary>
        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, Vector3 euler = default, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Setup(go, parent, pos, scale, mat, euler, shadows);
            return go;
        }

        /// <summary>Solid primitive that keeps its collider (walls, crates, ground...).</summary>
        private static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Setup(go, parent, pos, scale, mat, euler, true);
            go.isStatic = true;
            return go;
        }

        private static void Setup(GameObject go, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler, bool shadows)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }

        private static T SavePrefab<T>(GameObject go, string name) where T : Component
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<T>();
        }

        private static T LoadPrefab<T>(string name) where T : Component
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/{name}.prefab");
            if (go == null)
            {
                Debug.LogError($"[Lone Wolf] Prefab not found: {name}");
                return null;
            }
            T c = go.GetComponent<T>();
            if (c == null) Debug.LogError($"[Lone Wolf] Prefab {name} has no {typeof(T).Name}");
            return c;
        }

        private static SerializedProperty Prop(SerializedObject so, Object target, string field)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null) Debug.LogError($"[Lone Wolf] Field '{field}' not found on {target.GetType().Name}");
            return p;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = Prop(so, target, field);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (value != null && p.objectReferenceValue == null)
                Debug.LogError($"[Lone Wolf] Could not assign '{field}' on {target.GetType().Name}");
        }

        private static void SetRefs(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = Prop(so, target, field);
            if (p == null) return;
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = Prop(so, target, field);
            if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = Prop(so, target, field);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = value;
            else p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ====================================================================
        // Soldier model (shared by the player and the enemies)
        // ====================================================================

        private struct SoldierParts
        {
            public Transform Rig, Body, LeftLeg, RightLeg, Head, Eyes, Muzzle;
            public MuzzleFlash Flash;
            public SoldierAnimator Animator;
        }

        private static SoldierParts BuildSoldier(Transform root, Material uniform, Material vest, Material helmet,
            Mats m, bool withFlashLight)
        {
            var parts = new SoldierParts();
            Transform model = Empty("Model", root, Vector3.zero);
            parts.Rig = Empty("Rig", model, Vector3.zero);           // pivot at the feet (falls over on death)
            parts.Body = Empty("Body", parts.Rig, new Vector3(0f, 0.95f, 0f));

            // Legs
            parts.LeftLeg = BuildLeg(parts.Rig, "LeftLeg", -0.13f, uniform, m.Boots);
            parts.RightLeg = BuildLeg(parts.Rig, "RightLeg", 0.13f, uniform, m.Boots);

            // Torso, vest, backpack
            Part(PrimitiveType.Capsule, "Torso", parts.Body, new Vector3(0f, 0.38f, 0f), new Vector3(0.52f, 0.42f, 0.34f), uniform);
            Part(PrimitiveType.Cube, "Vest", parts.Body, new Vector3(0f, 0.42f, 0.01f), new Vector3(0.5f, 0.46f, 0.38f), vest);
            Part(PrimitiveType.Cube, "Backpack", parts.Body, new Vector3(0f, 0.45f, -0.25f), new Vector3(0.38f, 0.42f, 0.18f), vest);
            Part(PrimitiveType.Cylinder, "Belt", parts.Body, new Vector3(0f, 0.08f, 0f), new Vector3(0.54f, 0.05f, 0.38f), m.Boots);

            // Head, helmet, visor
            parts.Head = Part(PrimitiveType.Sphere, "Head", parts.Body, new Vector3(0f, 0.98f, 0f), Vector3.one * 0.36f, m.Skin).transform;
            Part(PrimitiveType.Sphere, "Helmet", parts.Body, new Vector3(0f, 1.06f, -0.01f), new Vector3(0.43f, 0.3f, 0.45f), helmet);
            Part(PrimitiveType.Cube, "Visor", parts.Body, new Vector3(0f, 0.99f, 0.16f), new Vector3(0.3f, 0.08f, 0.06f), m.Visor);
            parts.Eyes = Empty("Eyes", parts.Body, new Vector3(0f, 1.0f, 0.2f));

            // Arms holding the rifle
            BuildArm(parts.Body, "RightArm", new Vector3(0.3f, 0.72f, 0f), new Vector3(-70f, -8f, 0f), uniform, m.Boots);
            BuildArm(parts.Body, "LeftArm", new Vector3(-0.3f, 0.72f, 0f), new Vector3(-78f, 28f, 0f), uniform, m.Boots);

            // Rifle
            Transform rifle = Empty("Rifle", parts.Body, new Vector3(0.12f, 0.5f, 0.3f));
            Part(PrimitiveType.Cube, "Receiver", rifle, Vector3.zero, new Vector3(0.07f, 0.13f, 0.55f), m.Gun);
            Part(PrimitiveType.Cylinder, "Barrel", rifle, new Vector3(0f, 0.02f, 0.47f), new Vector3(0.035f, 0.2f, 0.035f), m.Gun, new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Cube, "Magazine", rifle, new Vector3(0f, -0.13f, 0.08f), new Vector3(0.05f, 0.18f, 0.09f), m.Gun, new Vector3(15f, 0f, 0f));
            Part(PrimitiveType.Cube, "Stock", rifle, new Vector3(0f, -0.02f, -0.35f), new Vector3(0.06f, 0.12f, 0.22f), m.Gun);
            Part(PrimitiveType.Cube, "Sight", rifle, new Vector3(0f, 0.1f, 0.04f), new Vector3(0.04f, 0.05f, 0.12f), m.Gun);
            parts.Muzzle = Empty("Muzzle", rifle, new Vector3(0f, 0.02f, 0.7f));

            // Muzzle flash (hidden until firing)
            Transform flashRoot = Empty("MuzzleFlash", parts.Muzzle, Vector3.zero);
            Transform flashVisual = Empty("Visual", flashRoot, Vector3.zero);
            Part(PrimitiveType.Sphere, "Core", flashVisual, new Vector3(0f, 0f, 0.05f), Vector3.one * 0.14f, m.Flash, default, false);
            Part(PrimitiveType.Sphere, "Spike", flashVisual, new Vector3(0f, 0f, 0.16f), new Vector3(0.08f, 0.08f, 0.32f), m.Flash, default, false);
            Part(PrimitiveType.Sphere, "Side", flashVisual, new Vector3(0f, 0f, 0.06f), new Vector3(0.3f, 0.05f, 0.06f), m.Flash, default, false);
            parts.Flash = flashRoot.gameObject.AddComponent<MuzzleFlash>();
            SetRef(parts.Flash, "flashVisual", flashVisual.gameObject);
            if (withFlashLight)
            {
                var light = new GameObject("FlashLight").AddComponent<Light>();
                light.transform.SetParent(flashRoot, false);
                light.type = LightType.Point;
                light.color = Hex("FFB860");
                light.range = 5f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
                SetRef(parts.Flash, "flashLight", light);
            }

            parts.Animator = parts.Rig.gameObject.AddComponent<SoldierAnimator>();
            SetRef(parts.Animator, "body", parts.Body);
            SetRef(parts.Animator, "leftLeg", parts.LeftLeg);
            SetRef(parts.Animator, "rightLeg", parts.RightLeg);
            return parts;
        }

        private static Transform BuildLeg(Transform rig, string name, float x, Material cloth, Material boot)
        {
            Transform leg = Empty(name, rig, new Vector3(x, 0.92f, 0f));
            Part(PrimitiveType.Capsule, "Segment", leg, new Vector3(0f, -0.44f, 0f), new Vector3(0.18f, 0.42f, 0.18f), cloth);
            Part(PrimitiveType.Cube, "Boot", leg, new Vector3(0f, -0.86f, 0.05f), new Vector3(0.17f, 0.12f, 0.3f), boot);
            return leg;
        }

        private static void BuildArm(Transform body, string name, Vector3 shoulder, Vector3 euler, Material cloth, Material glove)
        {
            Transform arm = Empty(name, body, shoulder, euler);
            Part(PrimitiveType.Capsule, "Segment", arm, new Vector3(0f, -0.3f, 0f), new Vector3(0.13f, 0.3f, 0.13f), cloth);
            Part(PrimitiveType.Sphere, "Hand", arm, new Vector3(0f, -0.6f, 0f), Vector3.one * 0.11f, glove);
        }

        // ====================================================================
        // Player & camera
        // ====================================================================

        private static PlayerController BuildPlayer(Mats m, Vector3 position)
        {
            var go = new GameObject("Player");
            go.transform.position = position;

            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.stepOffset = 0.4f;

            go.AddComponent<Health>();
            PlayerMovement movement = go.AddComponent<PlayerMovement>();
            PlayerShooter shooter = go.AddComponent<PlayerShooter>();
            PlayerController controller = go.AddComponent<PlayerController>();

            SoldierParts parts = BuildSoldier(go.transform, m.PlayerUniform, m.PlayerVest, m.PlayerHelmet, m, true);

            SetRef(movement, "shooter", shooter);
            SetRef(shooter, "movement", movement);
            SetRef(shooter, "muzzle", parts.Muzzle);
            SetRef(shooter, "muzzleFlash", parts.Flash);
            SetRef(controller, "movement", movement);
            SetRef(controller, "shooter", shooter);
            SetRef(parts.Animator, "health", go.GetComponent<Health>());

            // The player's own bullets and the camera use the default raycast layers,
            // which skip "Ignore Raycast" — so they never hit the player's own body.
            SetLayerRecursively(go, IgnoreRaycastLayer);
            return controller;
        }

        private static ThirdPersonCamera SetupCamera(PlayerController player)
        {
            Camera cam = Camera.main;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 60f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var rig = cam.gameObject.AddComponent<ThirdPersonCamera>();
            SetRef(rig, "target", player.transform);
            cam.transform.position = player.transform.position + new Vector3(0.6f, 1.75f, -3.4f);
            cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
            return rig;
        }

        // ====================================================================
        // Prefabs: enemy, pickups, impacts
        // ====================================================================

        private static void BuildEnemyPrefab(Mats m)
        {
            var go = new GameObject("Enemy");

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 3.5f;
            agent.acceleration = 14f;
            agent.angularSpeed = 540f;
            agent.stoppingDistance = 0.3f;

            var body = go.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.75f, 0f);
            body.height = 1.5f;
            body.radius = 0.35f;

            Health health = go.AddComponent<Health>();
            SetFloat(health, "maxHealth", 60f);
            EnemyAI ai = go.AddComponent<EnemyAI>();

            SoldierParts parts = BuildSoldier(go.transform, m.EnemyUniform, m.EnemyVest, m.EnemyHelmet, m, false);

            // Headshot hitbox: double damage.
            var headCollider = parts.Head.gameObject.AddComponent<SphereCollider>();
            headCollider.radius = 0.65f;
            Hitbox head = parts.Head.gameObject.AddComponent<Hitbox>();
            SetFloat(head, "damageMultiplier", 2f);

            SetRef(ai, "eyes", parts.Eyes);
            SetRef(ai, "muzzle", parts.Muzzle);
            SetRef(ai, "muzzleFlash", parts.Flash);
            SetRef(parts.Animator, "health", health);

            SavePrefab<EnemyAI>(go, "Enemy");
        }

        private static void BuildPickupPrefab(string name, Pickup.PickupType type, int amount, float respawn,
            float despawn, Mats m)
        {
            var go = new GameObject(name);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.6f, 0f);
            box.size = new Vector3(1.2f, 1.2f, 1.2f);

            Transform visual = Empty("Visual", go.transform, Vector3.zero);
            if (type == Pickup.PickupType.Health)
            {
                Part(PrimitiveType.Cube, "Case", visual, new Vector3(0f, 0.5f, 0f), new Vector3(0.62f, 0.36f, 0.46f), m.HealthWhite);
                Part(PrimitiveType.Cube, "CrossA", visual, new Vector3(0f, 0.69f, 0f), new Vector3(0.38f, 0.02f, 0.11f), m.HealthRed);
                Part(PrimitiveType.Cube, "CrossB", visual, new Vector3(0f, 0.69f, 0f), new Vector3(0.11f, 0.02f, 0.38f), m.HealthRed);
                Part(PrimitiveType.Cube, "Handle", visual, new Vector3(0f, 0.72f, 0f), new Vector3(0.2f, 0.04f, 0.04f), m.HealthRed);
            }
            else
            {
                float s = despawn > 0f ? 0.75f : 1f;
                Part(PrimitiveType.Cube, "Crate", visual, new Vector3(0f, 0.45f * s + 0.05f, 0f), new Vector3(0.64f, 0.34f, 0.42f) * s, m.AmmoGreen);
                for (int i = 0; i < 4; i++)
                    Part(PrimitiveType.Cylinder, "Round", visual, new Vector3((-0.18f + i * 0.12f) * s, 0.72f * s + 0.05f, 0f),
                        new Vector3(0.06f, 0.1f, 0.06f) * s, m.Brass);
            }

            Pickup pickup = go.AddComponent<Pickup>();
            SetInt(pickup, "type", (int)type);
            SetInt(pickup, "amount", amount);
            SetFloat(pickup, "respawnTime", respawn);
            SetFloat(pickup, "despawnAfter", despawn);
            SetRef(pickup, "visual", visual);
            SavePrefab<Pickup>(go, name);
        }

        private static void BuildImpactPrefab(string name, Material mat, float size)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ImpactEffect fx = go.AddComponent<ImpactEffect>();
            SetFloat(fx, "maxScale", size);
            go.SetActive(false);
            SavePrefab<ImpactEffect>(go, name);
        }

        // ====================================================================
        // Environment: a walled compound with buildings, containers and cover
        // ====================================================================

        private static Transform BuildEnvironment(Mats m)
        {
            Transform env = new GameObject("Environment").transform;

            Solid(PrimitiveType.Cube, "Ground", env, new Vector3(0f, -0.5f, 0f), new Vector3(74f, 1f, 74f), m.Ground);

            // Perimeter walls
            Transform walls = Empty("PerimeterWalls", env, Vector3.zero);
            const float half = 36f;
            Solid(PrimitiveType.Cube, "WallN", walls, new Vector3(0f, 2f, half), new Vector3(73f, 4f, 1f), m.Concrete);
            Solid(PrimitiveType.Cube, "WallS", walls, new Vector3(0f, 2f, -half), new Vector3(73f, 4f, 1f), m.Concrete);
            Solid(PrimitiveType.Cube, "WallE", walls, new Vector3(half, 2f, 0f), new Vector3(1f, 4f, 73f), m.Concrete);
            Solid(PrimitiveType.Cube, "WallW", walls, new Vector3(-half, 2f, 0f), new Vector3(1f, 4f, 73f), m.Concrete);
            foreach (Transform w in walls)
                Part(PrimitiveType.Cube, "Trim", w, new Vector3(0f, 0.52f, 0f), new Vector3(1.02f, 0.05f, 1.3f), m.ConcreteDark);

            // Buildings with doorways
            BuildHouse(env, "BuildingWest", new Vector3(-18f, 0f, 14f), 10f, 8f, m);
            BuildHouse(env, "BuildingEast", new Vector3(16f, 0f, -16f), 8f, 10f, m);

            // Shipping containers
            Transform containers = Empty("Containers", env, Vector3.zero);
            Container(containers, new Vector3(8f, 0f, 11f), 0f, m.ContainerBlue);
            Container(containers, new Vector3(8f, 0f, 14f), 0f, m.ContainerRed);
            Container(containers, new Vector3(8f, 2.6f, 12.5f), 0f, m.ContainerGreen);
            Container(containers, new Vector3(-6f, 0f, -8f), 90f, m.ContainerGreen);
            Container(containers, new Vector3(-24f, 0f, -18f), 0f, m.ContainerOrange);
            Container(containers, new Vector3(25f, 0f, 10f), 90f, m.ContainerBlue);
            Container(containers, new Vector3(-26f, 0f, 30f), 0f, m.ContainerRed);

            // Crates (cover)
            Transform crates = Empty("Crates", env, Vector3.zero);
            foreach (Vector3 p in new[]
                     {
                         new Vector3(2f, 0f, -4f), new Vector3(-10f, 0f, 4f), new Vector3(14f, 0f, 2f), new Vector3(-27f, 0f, 4f),
                         new Vector3(27f, 0f, -4f), new Vector3(0f, 0f, 21f), new Vector3(-14f, 0f, -25f), new Vector3(18f, 0f, 27f)
                     })
                CrateCluster(crates, p, m);

            // Sandbag walls (low cover)
            Transform sandbags = Empty("Sandbags", env, Vector3.zero);
            Sandbags(sandbags, new Vector3(0f, 0f, 8f), 0f, m);
            Sandbags(sandbags, new Vector3(-8f, 0f, -17f), 30f, m);
            Sandbags(sandbags, new Vector3(12f, 0f, -6f), -20f, m);
            Sandbags(sandbags, new Vector3(-20f, 0f, -4f), 90f, m);
            Sandbags(sandbags, new Vector3(22f, 0f, 21f), 0f, m);
            Sandbags(sandbags, new Vector3(-5f, 0f, 27f), 0f, m);
            Sandbags(sandbags, new Vector3(4f, 0f, -14f), 0f, m);

            // Barrels
            Transform barrels = Empty("Barrels", env, Vector3.zero);
            foreach (var (p, red) in new[]
                     {
                         (new Vector3(11.8f, 0f, 9f), true), (new Vector3(12.6f, 0f, 9.6f), false), (new Vector3(-3f, 0f, -10f), true),
                         (new Vector3(-21f, 0f, -16f), false), (new Vector3(-21.8f, 0f, -16.7f), true), (new Vector3(28f, 0f, 6f), true)
                     })
                Solid(PrimitiveType.Cylinder, "Barrel", barrels, p + Vector3.up * 0.6f, new Vector3(0.7f, 0.6f, 0.7f), red ? m.BarrelRed : m.BarrelBlue);

            // Watchtower (decoration)
            Transform tower = Empty("Watchtower", env, new Vector3(26f, 0f, 28f));
            foreach (float x in new[] { -1.4f, 1.4f })
            foreach (float z in new[] { -1.4f, 1.4f })
                Solid(PrimitiveType.Cube, "Leg", tower, new Vector3(x, 2.5f, z), new Vector3(0.3f, 5f, 0.3f), m.Wood);
            Solid(PrimitiveType.Cube, "Platform", tower, new Vector3(0f, 5.1f, 0f), new Vector3(3.6f, 0.25f, 3.6f), m.Wood);
            Part(PrimitiveType.Cube, "Rail", tower, new Vector3(0f, 5.7f, 1.7f), new Vector3(3.6f, 0.9f, 0.1f), m.Wood);
            Part(PrimitiveType.Cube, "Roof", tower, new Vector3(0f, 7.2f, 0f), new Vector3(4.2f, 0.2f, 4.2f), m.Roof);

            // Navigation mesh: built at runtime from these colliders.
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            env.gameObject.AddComponent<NavMeshBaker>();
            return env;
        }

        private static void BuildHouse(Transform parent, string name, Vector3 center, float width, float depth, Mats m)
        {
            Transform h = Empty(name, parent, center);
            const float height = 3.2f, t = 0.35f, door = 1.8f;
            float hw = width / 2f, hd = depth / 2f;

            // Back and side walls
            Solid(PrimitiveType.Cube, "WallBack", h, new Vector3(0f, height / 2f, hd), new Vector3(width, height, t), m.WallPaint);
            Solid(PrimitiveType.Cube, "WallLeft", h, new Vector3(-hw, height / 2f, 0f), new Vector3(t, height, depth), m.WallPaint);
            // Right wall with a second doorway
            float seg = (depth - door) / 2f;
            Solid(PrimitiveType.Cube, "WallRightA", h, new Vector3(hw, height / 2f, -hd + seg / 2f), new Vector3(t, height, seg), m.WallPaint);
            Solid(PrimitiveType.Cube, "WallRightB", h, new Vector3(hw, height / 2f, hd - seg / 2f), new Vector3(t, height, seg), m.WallPaint);
            Part(PrimitiveType.Cube, "LintelRight", h, new Vector3(hw, height - 0.35f, 0f), new Vector3(t, 0.7f, door), m.WallPaint);
            // Front wall with the main doorway
            float fseg = (width - door) / 2f;
            Solid(PrimitiveType.Cube, "WallFrontA", h, new Vector3(-hw + fseg / 2f, height / 2f, -hd), new Vector3(fseg, height, t), m.WallPaint);
            Solid(PrimitiveType.Cube, "WallFrontB", h, new Vector3(hw - fseg / 2f, height / 2f, -hd), new Vector3(fseg, height, t), m.WallPaint);
            Part(PrimitiveType.Cube, "LintelFront", h, new Vector3(0f, height - 0.35f, -hd), new Vector3(door, 0.7f, t), m.WallPaint);
            // Roof and floor trim
            Solid(PrimitiveType.Cube, "Roof", h, new Vector3(0f, height + 0.15f, 0f), new Vector3(width + 0.6f, 0.3f, depth + 0.6f), m.Roof);
            Part(PrimitiveType.Cube, "Floor", h, new Vector3(0f, 0.01f, 0f), new Vector3(width - 0.2f, 0.02f, depth - 0.2f), m.ConcreteDark, default, false);
        }

        private static void Container(Transform parent, Vector3 pos, float yaw, Material mat)
        {
            Transform c = Empty("Container", parent, pos, new Vector3(0f, yaw, 0f));
            Solid(PrimitiveType.Cube, "Box", c, new Vector3(0f, 1.3f, 0f), new Vector3(6f, 2.6f, 2.5f), mat);
            for (int i = 0; i < 7; i++)
                Part(PrimitiveType.Cube, "Rib", c, new Vector3(-2.7f + i * 0.9f, 1.3f, 0f), new Vector3(0.08f, 2.5f, 2.56f), mat);
        }

        private static void CrateCluster(Transform parent, Vector3 pos, Mats m)
        {
            Transform c = Empty("CrateCluster", parent, pos, new Vector3(0f, Random.Range(0f, 90f), 0f));
            Solid(PrimitiveType.Cube, "Crate", c, new Vector3(0f, 0.6f, 0f), Vector3.one * 1.2f, m.Wood);
            Solid(PrimitiveType.Cube, "Crate", c, new Vector3(1.25f, 0.6f, 0.1f), Vector3.one * 1.2f, m.Wood);
            Solid(PrimitiveType.Cube, "Crate", c, new Vector3(0.6f, 1.75f, 0f), new Vector3(1.1f, 1.1f, 1.1f), m.Wood, new Vector3(0f, 15f, 0f));
        }

        private static void Sandbags(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            Transform s = Empty("SandbagWall", parent, pos, new Vector3(0f, yaw, 0f));
            Solid(PrimitiveType.Cube, "Base", s, new Vector3(0f, 0.3f, 0f), new Vector3(4f, 0.6f, 1f), m.Sandbag);
            Solid(PrimitiveType.Cube, "Top", s, new Vector3(0f, 0.8f, 0f), new Vector3(3.6f, 0.4f, 0.85f), m.Sandbag);
        }

        private static void PlacePickups(Pickup health, Pickup ammo, Transform env)
        {
            Transform root = new GameObject("Pickups").transform;
            foreach (Vector3 p in new[] { new Vector3(-18f, 0f, 14f), new Vector3(16f, 0f, -16f), new Vector3(-20f, 0f, -11f), new Vector3(4f, 0f, 3f) })
                ((GameObject)PrefabUtility.InstantiatePrefab(health.gameObject, root)).transform.position = p;
            foreach (Vector3 p in new[] { new Vector3(-4f, 0f, 1f), new Vector3(24f, 0f, -9f), new Vector3(18f, 0f, 16f), new Vector3(-24f, 0f, 10f) })
                ((GameObject)PrefabUtility.InstantiatePrefab(ammo.gameObject, root)).transform.position = p;
        }

        // ====================================================================
        // Managers
        // ====================================================================

        private static WaveManager BuildWaveManager(EnemyAI enemy, Pickup drop, PlayerController player)
        {
            var go = new GameObject("WaveManager");
            WaveManager waves = go.AddComponent<WaveManager>();

            Transform spawnRoot = Empty("SpawnPoints", go.transform, Vector3.zero);
            var points = new List<Object>();
            foreach (Vector3 p in new[]
                     {
                         new Vector3(31f, 0f, 31f), new Vector3(-31f, 0f, 24f), new Vector3(-31f, 0f, -31f), new Vector3(31f, 0f, -31f),
                         new Vector3(0f, 0f, 32f), new Vector3(32f, 0f, 0f), new Vector3(-32f, 0f, 0f), new Vector3(-12f, 0f, -32f)
                     })
                points.Add(Empty("SpawnPoint", spawnRoot, p));

            SetRef(waves, "enemyPrefab", enemy);
            SetRefs(waves, "spawnPoints", points.ToArray());
            SetRef(waves, "player", player);
            SetRef(waves, "ammoDropPrefab", drop);
            return waves;
        }

        private static void BuildEffectsManager(Mats m, ImpactEffect surface, ImpactEffect flesh)
        {
            EffectsManager fx = new GameObject("EffectsManager").AddComponent<EffectsManager>();
            SetRef(fx, "playerTracerMaterial", m.TracerPlayer);
            SetRef(fx, "enemyTracerMaterial", m.TracerEnemy);
            SetRef(fx, "surfaceImpactPrefab", surface);
            SetRef(fx, "fleshImpactPrefab", flesh);
        }

        private static void BuildAudio(PlayerController player, WaveManager waves)
        {
            var go = new GameObject("AudioManager");
            AudioManager audio = go.AddComponent<AudioManager>();

            AudioSource Source(string name, bool is3D)
            {
                var s = new GameObject(name).AddComponent<AudioSource>();
                s.transform.SetParent(go.transform);
                s.playOnAwake = false;
                s.spatialBlend = is3D ? 1f : 0f;
                if (is3D)
                {
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = 6f;
                    s.maxDistance = 90f;
                }
                return s;
            }

            AudioSource ambience = Source("Ambience", false);
            ambience.volume = 0.35f;
            SetRef(audio, "ambienceSource", ambience);
            SetRef(audio, "uiSource", Source("PlayerAndUI", false));
            var world = new Object[8];
            for (int i = 0; i < world.Length; i++) world[i] = Source($"World{i}", true);
            SetRefs(audio, "worldSources", world);

            foreach (var (field, file) in new[]
                     {
                         ("ambience", "ambience_wind"), ("rifleShot", "rifle_shot"), ("enemyShot", "enemy_shot"), ("reload", "reload"),
                         ("emptyClick", "empty_click"), ("hitMarker", "hit_marker"), ("killConfirm", "kill_confirm"),
                         ("enemyDeath", "enemy_death"), ("playerHurt", "player_hurt"), ("pickup", "pickup"),
                         ("waveStart", "wave_start"), ("victory", "victory"), ("defeat", "defeat")
                     })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{file}.wav");
                if (clip == null) Debug.LogWarning($"[Lone Wolf] Missing audio clip {file}.wav");
                SetRef(audio, field, clip);
            }

            SetRef(audio, "player", player);
            SetRef(audio, "waves", waves);
        }

        // ====================================================================
        // Lighting & post-processing
        // ====================================================================

        private static void SetupLighting()
        {
            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional) sun = l;
            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.name = "Sun";
            sun.color = Hex("FFF0DA");
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            Material sky = GetOrCreateMaterial("Sky", Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.04f);
            sky.SetFloat("_AtmosphereThickness", 1.0f);
            sky.SetColor("_SkyTint", Hex("8FA6C2"));
            sky.SetColor("_GroundColor", Hex("6B6353"));
            sky.SetFloat("_Exposure", 1.2f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("A9BCD3");
            RenderSettings.ambientEquatorColor = Hex("948F82");
            RenderSettings.ambientGroundColor = Hex("4D463A");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.006f;
            RenderSettings.fogColor = Hex("C3CBD2");
        }

        private static void SetupPostProcessing()
        {
            string path = $"{Root}/Settings/PostProcessProfile.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.6f);
            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(0.2f);
            color.contrast.Override(10f);
            color.saturation.Override(6f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.25f);

            foreach (VolumeComponent c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("PostProcessing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ====================================================================
        // UI
        // ====================================================================

        private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
        private static readonly Color Accent = new Color(0.86f, 0.32f, 0.18f);
        private static readonly Color Panel = new Color(0f, 0f, 0f, 0.45f);

        private static void BuildUI(PlayerController player, WaveManager waves, Camera worldCamera)
        {
            var canvasGO = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            Transform canvas = canvasGO.transform;
            UIManager ui = canvasGO.AddComponent<UIManager>();

            // ---------------- HUD ----------------
            RectTransform hud = Stretch(UIObject("HUD", canvas));
            Image damageFlash = AddImage(Stretch(UIObject("DamageFlash", hud)), new Color(0.75f, 0f, 0f, 0f));
            damageFlash.raycastTarget = false;

            // Crosshair
            RectTransform cross = UIObject("Crosshair", hud);
            Place(cross, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            RectTransform top = Line(cross, "Top", new Vector2(3f, 14f), Color.white);
            RectTransform bottom = Line(cross, "Bottom", new Vector2(3f, 14f), Color.white);
            RectTransform left = Line(cross, "Left", new Vector2(14f, 3f), Color.white);
            RectTransform right = Line(cross, "Right", new Vector2(14f, 3f), Color.white);
            Line(cross, "Dot", new Vector2(3f, 3f), Color.white);
            Crosshair crosshair = cross.gameObject.AddComponent<Crosshair>();
            SetRef(crosshair, "top", top);
            SetRef(crosshair, "bottom", bottom);
            SetRef(crosshair, "left", left);
            SetRef(crosshair, "right", right);
            SetRef(crosshair, "shooter", player.Shooter);
            SetRef(crosshair, "worldCamera", worldCamera);
            SetRef(crosshair, "canvasRect", canvas);

            // Hit marker (an X)
            RectTransform hit = UIObject("HitMarker", hud);
            Place(hit, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            Image hitA = Line(hit, "A", new Vector2(30f, 3f), Color.white).GetComponent<Image>();
            hitA.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            Image hitB = Line(hit, "B", new Vector2(30f, 3f), Color.white).GetComponent<Image>();
            hitB.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);

            // Health (bottom-left)
            RectTransform hp = UIObject("Health", hud);
            Place(hp, new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(460f, 80f));
            AddImage(hp, Panel);
            TMP_Text hpLabel = Label("Label", hp, "HP", 30, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.MidlineLeft);
            Place(hpLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(60f, 50f), new Vector2(0f, 0.5f));
            RectTransform barBg = UIObject("BarBackground", hp);
            Place(barBg, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(270f, 22f), new Vector2(0f, 0.5f));
            AddImage(barBg, new Color(1f, 1f, 1f, 0.15f));
            Image hpFill = AddImage(Stretch(UIObject("Fill", barBg)), new Color(0.35f, 0.9f, 0.4f));
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillOrigin = 0;
            TMP_Text hpText = Label("Value", hp, "100", 40, Color.white, TextAlignmentOptions.MidlineRight);
            Place(hpText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(90f, 60f), new Vector2(1f, 0.5f));

            // Ammo (bottom-right)
            RectTransform ammoBox = UIObject("Ammo", hud);
            Place(ammoBox, new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(320f, 110f));
            AddImage(ammoBox, Panel);
            TMP_Text weapon = Label("Weapon", ammoBox, "ASSAULT RIFLE", 22, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.TopRight);
            Place(weapon.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -8f), new Vector2(280f, 30f), new Vector2(1f, 1f));
            TMP_Text ammoText = Label("Magazine", ammoBox, "30", 64, Color.white, TextAlignmentOptions.BottomRight);
            Place(ammoText.rectTransform, new Vector2(1f, 0f), new Vector2(-120f, 6f), new Vector2(150f, 80f), new Vector2(1f, 0f));
            TMP_Text reserveText = Label("Reserve", ammoBox, "/ 120", 34, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.BottomLeft);
            Place(reserveText.rectTransform, new Vector2(1f, 0f), new Vector2(-112f, 14f), new Vector2(100f, 50f), new Vector2(0f, 0f));

            TMP_Text reload = Label("Reloading", hud, "RELOADING...", 30, Gold, TextAlignmentOptions.Center);
            Place(reload.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(400f, 50f));

            // Wave info (top-centre) and kills (top-right)
            TMP_Text waveText = Label("Wave", hud, "WAVE 1 / 5", 44, Color.white, TextAlignmentOptions.Center);
            Place(waveText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(600f, 60f));
            TMP_Text enemiesText = Label("EnemiesLeft", hud, "", 28, new Color(1f, 0.75f, 0.6f), TextAlignmentOptions.Center);
            Place(enemiesText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(600f, 40f));
            TMP_Text killsText = Label("Kills", hud, "KILLS  0", 36, Color.white, TextAlignmentOptions.TopRight);
            Place(killsText.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(400f, 60f), new Vector2(1f, 1f));
            TMP_Text center = Label("CenterMessage", hud, "WAVE 1", 90, Color.white, TextAlignmentOptions.Center);
            Place(center.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1400f, 140f));

            // ---------------- Start screen ----------------
            RectTransform start = Stretch(UIObject("StartScreen", canvas));
            RectTransform tapArea = Stretch(UIObject("ClickToPlayArea", start));
            Image tapImg = AddImage(tapArea, new Color(0f, 0f, 0f, 0f));
            Button tap = tapArea.gameObject.AddComponent<Button>();
            tap.targetGraphic = tapImg;
            tap.transition = Selectable.Transition.None;
            tap.navigation = new Navigation { mode = Navigation.Mode.None };
            UnityEventTools.AddPersistentListener(tap.onClick, ui.OnPlayButton);

            RectTransform side = UIObject("SidePanel", start);
            side.anchorMin = new Vector2(0f, 0f);
            side.anchorMax = new Vector2(0f, 1f);
            side.pivot = new Vector2(0f, 0.5f);
            side.anchoredPosition = Vector2.zero;
            side.sizeDelta = new Vector2(820f, 0f);
            AddImage(side, new Color(0.03f, 0.03f, 0.04f, 0.72f)).raycastTarget = false;

            TMP_Text title = Label("Title", side, "LONE WOLF", 124, Color.white, TextAlignmentOptions.Left);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(90f, -170f), new Vector2(720f, 170f), new Vector2(0f, 1f));
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true;
            title.fontSizeMin = 80f;
            title.fontSizeMax = 124f;
            RectTransform bar = UIObject("AccentBar", side);
            Place(bar, new Vector2(0f, 1f), new Vector2(95f, -345f), new Vector2(420f, 10f), new Vector2(0f, 1f));
            AddImage(bar, Accent).raycastTarget = false;
            TMP_Text subtitle = Label("Subtitle", side, "SURVIVE 5 WAVES OF ENEMY SOLDIERS", 32, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Left);
            Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(92f, -375f), new Vector2(720f, 50f), new Vector2(0f, 1f));
            TMP_Text controls = Label("Controls", side,
                "WASD  move\nMOUSE  look\nLEFT CLICK  shoot\nRIGHT CLICK  aim\nR  reload\nSHIFT  sprint     SPACE  jump\nESC  pause",
                30, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.TopLeft);
            Place(controls.rectTransform, new Vector2(0f, 1f), new Vector2(92f, -470f), new Vector2(700f, 330f), new Vector2(0f, 1f));
            controls.lineSpacing = 18f;
            TMP_Text best = Label("Best", side, "", 30, Gold, TextAlignmentOptions.Left);
            Place(best.rectTransform, new Vector2(0f, 0f), new Vector2(92f, 200f), new Vector2(700f, 50f), new Vector2(0f, 0f));
            TMP_Text click = Label("ClickToPlay", side, "CLICK TO PLAY", 58, Gold, TextAlignmentOptions.Left);
            Place(click.rectTransform, new Vector2(0f, 0f), new Vector2(92f, 100f), new Vector2(700f, 80f), new Vector2(0f, 0f));
            click.gameObject.AddComponent<UIPulse>();

            // ---------------- Pause ----------------
            RectTransform pause = Stretch(UIObject("PauseScreen", canvas));
            AddImage(pause, new Color(0f, 0f, 0f, 0.6f));
            Center(Label("Title", pause, "PAUSED", 120, Color.white, TextAlignmentOptions.Center), 0f, 220f, 900f, 160f);
            Button resume = MakeButton("ResumeButton", pause, "RESUME", new Vector2(0f, 30f), new Vector2(460f, 120f), Accent, 56);
            UnityEventTools.AddPersistentListener(resume.onClick, ui.OnResumeButton);
            Button pauseRestart = MakeButton("RestartButton", pause, "RESTART", new Vector2(0f, -120f), new Vector2(460f, 120f), new Color(0.22f, 0.22f, 0.26f), 56);
            UnityEventTools.AddPersistentListener(pauseRestart.onClick, ui.OnRestartButton);

            // ---------------- Result (game over / victory) ----------------
            RectTransform result = Stretch(UIObject("ResultScreen", canvas));
            AddImage(result, new Color(0f, 0f, 0f, 0.7f));
            TMP_Text resultTitle = Label("Title", result, "YOU DIED", 130, Color.white, TextAlignmentOptions.Center);
            Center(resultTitle, 0f, 300f, 1200f, 170f);
            TMP_Text stats = Label("Stats", result, "", 44, Color.white, TextAlignmentOptions.Center);
            Center(stats, 0f, 40f, 1000f, 300f);
            stats.lineSpacing = 20f;
            TMP_Text newBest = Label("NewBest", result, "NEW BEST!", 46, Gold, TextAlignmentOptions.Center);
            Center(newBest, 0f, -150f, 800f, 70f);
            Button restart = MakeButton("RestartButton", result, "PLAY AGAIN", new Vector2(0f, -280f), new Vector2(520f, 130f), Accent, 58);
            UnityEventTools.AddPersistentListener(restart.onClick, ui.OnRestartButton);
            Center(Label("Hint", result, "or press Enter", 30, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center), 0f, -380f, 600f, 50f);

            // ---------------- Wiring ----------------
            SetRef(ui, "startPanel", start.gameObject);
            SetRef(ui, "hudPanel", hud.gameObject);
            SetRef(ui, "pausePanel", pause.gameObject);
            SetRef(ui, "resultPanel", result.gameObject);
            SetRef(ui, "healthFill", hpFill);
            SetRef(ui, "healthText", hpText);
            SetRef(ui, "ammoText", ammoText);
            SetRef(ui, "reserveText", reserveText);
            SetRef(ui, "waveText", waveText);
            SetRef(ui, "enemiesText", enemiesText);
            SetRef(ui, "killsText", killsText);
            SetRef(ui, "centerMessage", center);
            SetRef(ui, "reloadText", reload);
            SetRef(ui, "hitMarker", hit);
            SetRefs(ui, "hitMarkerLines", new Object[] { hitA, hitB });
            SetRef(ui, "damageFlash", damageFlash);
            SetRef(ui, "bestText", best);
            SetRef(ui, "resultTitle", resultTitle);
            SetRef(ui, "resultStats", stats);
            SetRef(ui, "newBestLabel", newBest.gameObject);
            SetRef(ui, "player", player);
            SetRef(ui, "waves", waves);

            hud.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);
            result.gameObject.SetActive(false);

            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        private static RectTransform UIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static void Center(TMP_Text t, float x, float y, float w, float h) =>
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));

        private static RectTransform Line(RectTransform parent, string name, Vector2 size, Color color)
        {
            RectTransform rt = UIObject(name, parent);
            Place(rt, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            AddImage(rt, color).raycastTarget = false;
            return rt;
        }

        private static Image AddImage(RectTransform rt, Color color)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        private static TMP_Text Label(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            RectTransform rt = UIObject(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = FontStyles.Bold;
            t.raycastTarget = false;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, string label, Vector2 position, Vector2 size, Color color, float fontSize)
        {
            RectTransform rt = UIObject(name, parent);
            Place(rt, new Vector2(0.5f, 0.5f), position, size);
            Image img = AddImage(rt, color);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text text = Label("Label", rt, label, fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            return b;
        }

        // ====================================================================
        // Player settings
        // ====================================================================

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = "Lone Wolf";
            PlayerSettings.companyName = "Akhil";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.akhil.lonewolf");
        }
    }
}
