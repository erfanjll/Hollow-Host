using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using HollowHost.CameraSystem;
using HollowHost.Soul;

namespace HollowHost.EditorTools
{
    public static class SoulAnimationBuilder
    {
        private const string SpriteSheetPath = "Assets/Sprites/wraith_sprite_sheet_15x4.png";
        private const string AnimDir = "Assets/Animations/Soul";
        private const string PrefabDir = "Assets/Prefabs";
        private const string SceneDir = "Assets/Scenes";

        [MenuItem("HollowHost/Build Soul & Scene Setup")]
        public static void BuildAllAssets()
        {
            Debug.Log("[HollowHost] Starting 13x4 Soul slicing & build pipeline...");

            EnsureDirectories();

            // 1. Precise 13x4 Slicing
            SliceSpriteSheet13x4();

            // 2. Load sliced sprites
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(SpriteSheetPath);
            var sprites = allAssets.OfType<Sprite>().ToArray();

            var idleSprites = sprites
                .Where(s => s.name.StartsWith("wraith_idle_"))
                .OrderBy(s => ExtractIndex(s.name))
                .ToArray();

            var walkSprites = sprites
                .Where(s => s.name.StartsWith("wraith_walk_"))
                .OrderBy(s => ExtractIndex(s.name))
                .ToArray();

            var dieSprites = sprites
                .Where(s => s.name.StartsWith("wraith_die_"))
                .OrderBy(s => ExtractIndex(s.name))
                .ToArray();

            Debug.Log($"[HollowHost] Sliced Sprites loaded - Idle: {idleSprites.Length}, Walk: {walkSprites.Length}, Die: {dieSprites.Length}");

            if (idleSprites.Length != 13 || walkSprites.Length != 13 || dieSprites.Length != 13)
            {
                Debug.LogError($"[HollowHost] Expected 13 sprites per row! Idle={idleSprites.Length}, Walk={walkSprites.Length}, Die={dieSprites.Length}");
                return;
            }

            // 3. Build Animation Clips (13 frames each, smooth frame rate)
            AnimationClip idleClip = CreateSpriteClip("Soul_Idle", idleSprites, 12f, true);
            AnimationClip walkClip = CreateSpriteClip("Soul_Walk", walkSprites, 12f, true);
            AnimationClip dieClip = CreateSpriteClip("Soul_Die", dieSprites, 10f, false);

            AssetDatabase.SaveAssets();

            // 4. Build Animator Controller
            AnimatorController controller = CreateSoulAnimatorController(idleClip, walkClip, dieClip);

            // 5. Build Prefabs
            GameObject cameraPrefab = BuildCameraPrefab();
            GameObject soulPrefab = BuildSoulPrefab(controller, idleSprites[0]);

            // 6. Build 'Erfan' Scene
            BuildErfanScene(cameraPrefab, soulPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[HollowHost] 13x4 Soul build pipeline completed successfully with zero jitter!");
        }

        private static void SliceSpriteSheet13x4()
        {
            TextureImporter importer = AssetImporter.GetAtPath(SpriteSheetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[HollowHost] TextureImporter not found at {SpriteSheetPath}");
                return;
            }

            importer.isReadable = true;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            // Pre-computed centered X boxes for each of the 13 columns (Width = 150, Height = 200)
            int[] idleX =   { 15, 168, 319, 467, 613, 759, 905, 1057, 1204, 1350, 1499, 1645, 1793 };
            int[] walkX =   {  9, 152, 306, 451, 606, 755, 900, 1053, 1201, 1349, 1495, 1645, 1796 };
            int[] attackX = { 13, 158, 305, 453, 596, 753, 911, 1051, 1199, 1348, 1496, 1638, 1797 };
            int[] dieX =    { 13, 151, 293, 437, 577, 728, 887, 1045, 1211, 1357, 1505, 1656, 1789 };

            SpriteMetaData[] sheet = new SpriteMetaData[52];
            int idx = 0;

            // Row 0: Idle (Unity Y = 600)
            for (int col = 0; col < 13; col++)
            {
                sheet[idx++] = new SpriteMetaData
                {
                    name = $"wraith_idle_{col}",
                    rect = new Rect(idleX[col], 600, 150, 200),
                    alignment = 0,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }

            // Row 1: Walk (Unity Y = 400)
            for (int col = 0; col < 13; col++)
            {
                sheet[idx++] = new SpriteMetaData
                {
                    name = $"wraith_walk_{col}",
                    rect = new Rect(walkX[col], 400, 150, 200),
                    alignment = 0,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }

            // Row 2: Attack (Unity Y = 200)
            for (int col = 0; col < 13; col++)
            {
                sheet[idx++] = new SpriteMetaData
                {
                    name = $"wraith_attack_{col}",
                    rect = new Rect(attackX[col], 200, 150, 200),
                    alignment = 0,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }

            // Row 3: Die (Unity Y = 0)
            for (int col = 0; col < 13; col++)
            {
                sheet[idx++] = new SpriteMetaData
                {
                    name = $"wraith_die_{col}",
                    rect = new Rect(dieX[col], 0, 150, 200),
                    alignment = 0,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }

            importer.spritesheet = sheet;
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[HollowHost] Successfully sliced texture into 52 precise 13x4 sprites.");
        }

        private static int ExtractIndex(string name)
        {
            int lastUnderscore = name.LastIndexOf('_');
            if (lastUnderscore >= 0 && int.TryParse(name.Substring(lastUnderscore + 1), out int num))
            {
                return num;
            }
            return 0;
        }

        private static void EnsureDirectories()
        {
            string[] dirs = {
                AnimDir,
                $"{PrefabDir}/Camera",
                $"{PrefabDir}/Characters",
                SceneDir
            };

            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
            AssetDatabase.Refresh();
        }

        private static AnimationClip CreateSpriteClip(string clipName, Sprite[] frames, float fps, bool loop)
        {
            string clipPath = $"{AnimDir}/{clipName}.anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = fps;

            EditorCurveBinding binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[frames.Length];
            float frameDuration = 1f / fps;
            for (int i = 0; i < frames.Length; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i * frameDuration,
                    value = frames[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController CreateSoulAnimatorController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip dieClip)
        {
            string controllerPath = $"{AnimDir}/Soul_Controller.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            var rootStateMachine = controller.layers[0].stateMachine;
            rootStateMachine.states = new ChildAnimatorState[0];

            var idleState = rootStateMachine.AddState("Soul_Idle");
            idleState.motion = idleClip;

            var walkState = rootStateMachine.AddState("Soul_Walk");
            walkState.motion = walkClip;

            var dieState = rootStateMachine.AddState("Soul_Die");
            dieState.motion = dieClip;

            rootStateMachine.AddState("Soul_EnterHost");
            rootStateMachine.AddState("Soul_ExitHost");

            rootStateMachine.defaultState = idleState;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static GameObject BuildCameraPrefab()
        {
            string prefabPath = $"{PrefabDir}/Camera/MainCamera.prefab";

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";

            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            camGo.AddComponent<CameraFollow>();
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(camGo, prefabPath);
            Object.DestroyImmediate(camGo);
            return prefab;
        }

        private static GameObject BuildSoulPrefab(RuntimeAnimatorController controller, Sprite defaultSprite)
        {
            string prefabPath = $"{PrefabDir}/Characters/Soul.prefab";

            GameObject soulGo = new GameObject("Soul");
            soulGo.tag = "Player";

            SpriteRenderer sr = soulGo.AddComponent<SpriteRenderer>();
            sr.sprite = defaultSprite;
            sr.sortingOrder = 10;

            Animator anim = soulGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            Rigidbody2D rb = soulGo.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.constraints = RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation;

            CircleCollider2D col = soulGo.AddComponent<CircleCollider2D>();
            col.radius = 0.4f;
            col.isTrigger = false;

            soulGo.AddComponent<SoulController>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(soulGo, prefabPath);
            Object.DestroyImmediate(soulGo);
            return prefab;
        }

        private static void BuildErfanScene(GameObject cameraPrefab, GameObject soulPrefab)
        {
            string scenePath = $"{SceneDir}/Erfan.unity";

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Instantiate Camera
            GameObject camInstance = (GameObject)PrefabUtility.InstantiatePrefab(cameraPrefab);
            camInstance.name = "Main Camera";

            // 2. Instantiate Soul
            GameObject soulInstance = (GameObject)PrefabUtility.InstantiatePrefab(soulPrefab);
            soulInstance.name = "Soul";
            soulInstance.transform.position = new Vector3(0f, 0f, 0f);

            CameraFollow follow = camInstance.GetComponent<CameraFollow>();
            if (follow != null)
            {
                follow.SetTarget(soulInstance.transform, true);
                EditorUtility.SetDirty(follow);
            }

            // 3. Add 2D Global Light
            GameObject lightGo = new GameObject("Global Light 2D");
            Light2D light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = new Color(0.85f, 0.9f, 1f, 1f);
            light.intensity = 1.1f;

            // 4. Add Ground Reference Line
            GameObject ground = new GameObject("Ground_Reference");
            ground.transform.position = new Vector3(0f, -0.9f, 0f);
            BoxCollider2D groundCol = ground.AddComponent<BoxCollider2D>();
            groundCol.size = new Vector2(50f, 0.4f);

            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[HollowHost] Saved updated scene to {scenePath}");
        }
    }
}
