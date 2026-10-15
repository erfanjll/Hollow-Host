using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HollowHost.Editor
{
    [InitializeOnLoad]
    public static class JavelinAnimationSetup
    {
        private const string AnimDir = "Assets/Animations/Javelin";
        private const string ControllerPath = "Assets/Animations/Javelin/JavelinAnimatorController.controller";
        private const int CurrentSetupVersion = 3;

        static JavelinAnimationSetup()
        {
            EditorApplication.delayCall += CheckAndRunSetup;
        }

        [MenuItem("Tools/Javelin/Setup Sprites and Animations")]
        public static void ForceSetup()
        {
            RunSetup(true);
            EditorPrefs.SetInt("JavelinAnimSetupVersion", CurrentSetupVersion);
        }

        private static void CheckAndRunSetup()
        {
            int savedVersion = EditorPrefs.GetInt("JavelinAnimSetupVersion", 0);
            bool clipsMissing = !File.Exists(Path.Combine(AnimDir, "Javelin_Idle.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_Walk.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_Attack.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_KnockedDown.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_KnockedDown_Rest.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_StandUp.anim")) ||
                                !File.Exists(ControllerPath);

            if (clipsMissing || savedVersion < CurrentSetupVersion)
            {
                RunSetup(true);
                EditorPrefs.SetInt("JavelinAnimSetupVersion", CurrentSetupVersion);
            }
        }

        public static void RunSetup(bool force)
        {
            Debug.Log("[JavelinAnimationSetup] Starting Javelin Sprite Sheet, Animation & Animator configuration...");

            if (!Directory.Exists(AnimDir))
            {
                Directory.CreateDirectory(AnimDir);
                AssetDatabase.Refresh();
            }

            // Verify and load sprites from each texture
            var idleSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinIdle.png", "JavelinIdle");
            var walkSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinWalk.png", "JavelinWalk");
            var attackSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinAttack.png", "JavelinAttack");
            var dieSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinDie.png", "JavelinDie");

            if (idleSprites.Count == 0 || walkSprites.Count == 0 || attackSprites.Count == 0 || dieSprites.Count == 0)
            {
                Debug.LogWarning("[JavelinAnimationSetup] Sprites not fully loaded yet; reimporting sprite assets...");
                AssetDatabase.ImportAsset("Assets/Sprites/Javelin/JavelinIdle.png", ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Sprites/Javelin/JavelinWalk.png", ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Sprites/Javelin/JavelinAttack.png", ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Sprites/Javelin/JavelinDie.png", ImportAssetOptions.ForceUpdate);

                idleSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinIdle.png", "JavelinIdle");
                walkSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinWalk.png", "JavelinWalk");
                attackSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinAttack.png", "JavelinAttack");
                dieSprites = LoadSpritesSorted("Assets/Sprites/Javelin/JavelinDie.png", "JavelinDie");
            }

            Debug.Log($"[JavelinAnimationSetup] Loaded Sprites: Idle={idleSprites.Count}, Walk={walkSprites.Count}, Attack={attackSprites.Count}, Die={dieSprites.Count}");

            if (idleSprites.Count == 0 || walkSprites.Count == 0 || attackSprites.Count == 0 || dieSprites.Count == 0)
            {
                Debug.LogError("[JavelinAnimationSetup] Failed to load sprites after reimport.");
                return;
            }

            // 1. Create Javelin_Idle clip (49 frames at 20 fps loop)
            AnimationClip idleClip = CreateOrUpdateClip("Javelin_Idle", idleSprites, 20f, true);

            // 2. Create Javelin_Walk clip (33 frames at 22 fps loop)
            AnimationClip walkClip = CreateOrUpdateClip("Javelin_Walk", walkSprites, 22f, true);

            // 3. Create Javelin_Attack clip (48 frames at 26 fps non-loop)
            AnimationClip attackClip = CreateOrUpdateClip("Javelin_Attack", attackSprites, 26f, false);

            // 4. Create Javelin_KnockedDown clip (49 frames at 25 fps non-loop)
            AnimationClip knockClip = CreateOrUpdateClip("Javelin_KnockedDown", dieSprites, 25f, false);

            // 5. Create Javelin_KnockedDown_Rest clip (single frame JavelinDie_48)
            var restSprites = new List<Sprite> { dieSprites.Last() };
            AnimationClip restClip = CreateOrUpdateClip("Javelin_KnockedDown_Rest", restSprites, 10f, true);

            // 6. Create Javelin_StandUp clip (reversing all 49 knockdown frames: JavelinDie_48 down to 0 at 35 fps)
            var standUpSprites = dieSprites.AsEnumerable().Reverse().ToList();
            AnimationClip standUpClip = CreateOrUpdateClip("Javelin_StandUp", standUpSprites, 35f, false);

            AssetDatabase.SaveAssets();

            // 7. Create/Update Animator Controller
            CreateAnimatorController(idleClip, walkClip, attackClip, knockClip, restClip, standUpClip);

            // 8. Ensure Prefabs have the resting sprite assigned to their SpriteRenderer
            UpdatePrefabSprite("Assets/Prefabs/Javelin/Javelin.prefab", dieSprites.Last());
            UpdatePrefabSprite("Assets/Prefabs/Characters/Javelin.prefab", dieSprites.Last());

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=green>[JavelinAnimationSetup] Javelin Animation clips & Animator Controller successfully generated and verified!</color>");
        }

        private static void UpdatePrefabSprite(string path, Sprite sprite)
        {
            if (File.Exists(path) && sprite != null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    var sr = prefab.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        sr.sprite = sprite;
                        EditorUtility.SetDirty(prefab);
                    }
                }
            }
        }

        private static int ExtractIndex(string name)
        {
            int underscore = name.LastIndexOf('_');
            if (underscore >= 0 && int.TryParse(name.Substring(underscore + 1), out int idx))
            {
                return idx;
            }
            return 0;
        }

        private static List<Sprite> LoadSpritesSorted(string path, string prefix)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .Where(s => s.name.StartsWith(prefix))
                .OrderBy(s => ExtractIndex(s.name))
                .ToList();
        }

        private static AnimationClip CreateOrUpdateClip(string clipName, List<Sprite> sprites, float fps, bool loop)
        {
            string path = Path.Combine(AnimDir, clipName + ".anim");
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                clip.name = clipName;
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.frameRate = fps;

            EditorCurveBinding binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[sprites.Count];
            for (int i = 0; i < sprites.Count; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void CreateAnimatorController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip attackClip, AnimationClip knockClip, AnimationClip restClip, AnimationClip standUpClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            // Ensure parameters exist
            EnsureParameter(controller, "State", AnimatorControllerParameterType.Int);
            EnsureParameter(controller, "IsWalking", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "IsPatrolling", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "Attack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "ThrowAttack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "SpearThrow", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "KnockDown", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "StandUp", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Recover", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // Find or create states
            AnimatorState idleState = GetOrCreateState(rootStateMachine, "Idle", idleClip, new Vector3(250, 0, 0));
            AnimatorState walkState = GetOrCreateState(rootStateMachine, "Walk", walkClip, new Vector3(250, 120, 0));
            AnimatorState attackState = GetOrCreateState(rootStateMachine, "Attack", attackClip, new Vector3(560, 0, 0));
            AnimatorState knockState = GetOrCreateState(rootStateMachine, "KnockedDown", knockClip, new Vector3(250, -120, 0));
            AnimatorState restState = GetOrCreateState(rootStateMachine, "KnockedDown_Rest", restClip, new Vector3(560, -120, 0));
            AnimatorState standUpState = GetOrCreateState(rootStateMachine, "StandUp", standUpClip, new Vector3(560, -60, 0));

            rootStateMachine.defaultState = idleState;

            // Clear old transitions to prevent duplication
            ClearTransitions(idleState);
            ClearTransitions(walkState);
            ClearTransitions(attackState);
            ClearTransitions(knockState);
            ClearTransitions(restState);
            ClearTransitions(standUpState);
            ClearAnyStateTransitions(rootStateMachine);

            // 1. Idle -> Walk
            var i2w = idleState.AddTransition(walkState);
            i2w.hasExitTime = false;
            i2w.duration = 0.05f;
            i2w.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");

            // 2. Walk -> Idle
            var w2i = walkState.AddTransition(idleState);
            w2i.hasExitTime = false;
            w2i.duration = 0.05f;
            w2i.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");

            // 3. Any State -> Attack (Trigger "Attack", Trigger "ThrowAttack", or State == 2)
            var any2Atk1 = rootStateMachine.AddAnyStateTransition(attackState);
            any2Atk1.hasExitTime = false;
            any2Atk1.duration = 0.05f;
            any2Atk1.canTransitionToSelf = false;
            any2Atk1.AddCondition(AnimatorConditionMode.If, 0, "Attack");

            var any2Atk2 = rootStateMachine.AddAnyStateTransition(attackState);
            any2Atk2.hasExitTime = false;
            any2Atk2.duration = 0.05f;
            any2Atk2.canTransitionToSelf = false;
            any2Atk2.AddCondition(AnimatorConditionMode.If, 0, "ThrowAttack");

            // Attack -> Idle upon finish
            var atk2Idle = attackState.AddTransition(idleState);
            atk2Idle.hasExitTime = true;
            atk2Idle.exitTime = 1.0f;
            atk2Idle.duration = 0.05f;

            // 4. Any State -> KnockedDown (Trigger "KnockDown")
            var any2Knock = rootStateMachine.AddAnyStateTransition(knockState);
            any2Knock.hasExitTime = false;
            any2Knock.duration = 0.05f;
            any2Knock.canTransitionToSelf = false;
            any2Knock.AddCondition(AnimatorConditionMode.If, 0, "KnockDown");

            // KnockedDown -> KnockedDown_Rest
            var knock2Rest = knockState.AddTransition(restState);
            knock2Rest.hasExitTime = true;
            knock2Rest.exitTime = 1.0f;
            knock2Rest.duration = 0.05f;

            // KnockedDown_Rest -> StandUp (Trigger "StandUp" or Trigger "Recover")
            var rest2Stand1 = restState.AddTransition(standUpState);
            rest2Stand1.hasExitTime = false;
            rest2Stand1.duration = 0.05f;
            rest2Stand1.AddCondition(AnimatorConditionMode.If, 0, "StandUp");

            var rest2Stand2 = restState.AddTransition(standUpState);
            rest2Stand2.hasExitTime = false;
            rest2Stand2.duration = 0.05f;
            rest2Stand2.AddCondition(AnimatorConditionMode.If, 0, "Recover");

            // StandUp -> Idle
            var stand2Idle = standUpState.AddTransition(idleState);
            stand2Idle.hasExitTime = true;
            stand2Idle.exitTime = 1.0f;
            stand2Idle.duration = 0.05f;

            EditorUtility.SetDirty(controller);
        }

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            if (!controller.parameters.Any(p => p.name == name))
            {
                controller.AddParameter(name, type);
            }
        }

        private static AnimatorState GetOrCreateState(AnimatorStateMachine sm, string name, Motion motion, Vector3 position)
        {
            foreach (var state in sm.states)
            {
                if (state.state.name == name)
                {
                    state.state.motion = motion;
                    return state.state;
                }
            }
            return sm.AddState(name, position);
        }

        private static void ClearTransitions(AnimatorState state)
        {
            var transitions = state.transitions.ToArray();
            foreach (var t in transitions)
            {
                state.RemoveTransition(t);
            }
        }

        private static void ClearAnyStateTransitions(AnimatorStateMachine sm)
        {
            var transitions = sm.anyStateTransitions.ToArray();
            foreach (var t in transitions)
            {
                sm.RemoveAnyStateTransition(t);
            }
        }
    }
}
