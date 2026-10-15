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

        private const string IdleTexturePath = "Assets/Sprites/Javelin/JavelinIdle.png";
        private const string WalkTexturePath = "Assets/Sprites/Javelin/JavelinWalk.png";
        private const string AttackTexturePath = "Assets/Sprites/Javelin/JavelinAttack.png";

        static JavelinAnimationSetup()
        {
            EditorApplication.delayCall += CheckAndRunSetup;
        }

        [MenuItem("Tools/Javelin/Setup Sprites and Animations")]
        public static void ForceSetup()
        {
            RunSetup(true);
        }

        private static void CheckAndRunSetup()
        {
            bool clipsMissing = !File.Exists(Path.Combine(AnimDir, "Javelin_Idle.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_Walk.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Javelin_Attack.anim")) ||
                                !File.Exists(ControllerPath);

            if (clipsMissing)
            {
                RunSetup(false);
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
            var idleSprites = LoadSpritesSorted(IdleTexturePath, "JavelinIdle");
            var walkSprites = LoadSpritesSorted(WalkTexturePath, "JavelinWalk");
            var attackSprites = LoadSpritesSorted(AttackTexturePath, "JavelinAttack");

            if (idleSprites.Count == 0 || walkSprites.Count == 0 || attackSprites.Count == 0)
            {
                Debug.LogWarning("[JavelinAnimationSetup] Sprites not fully loaded yet; reimporting sprite assets...");
                AssetDatabase.ImportAsset(IdleTexturePath, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(WalkTexturePath, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(AttackTexturePath, ImportAssetOptions.ForceUpdate);

                idleSprites = LoadSpritesSorted(IdleTexturePath, "JavelinIdle");
                walkSprites = LoadSpritesSorted(WalkTexturePath, "JavelinWalk");
                attackSprites = LoadSpritesSorted(AttackTexturePath, "JavelinAttack");
            }

            Debug.Log($"[JavelinAnimationSetup] Loaded Sprites: Idle={idleSprites.Count}, Walk={walkSprites.Count}, Attack={attackSprites.Count}");

            if (idleSprites.Count == 0 || walkSprites.Count == 0 || attackSprites.Count == 0)
            {
                Debug.LogError("[JavelinAnimationSetup] Failed to load sprites after reimport.");
                return;
            }

            // 1. Create Javelin_Idle clip (49 frames, looping)
            AnimationClip idleClip = CreateOrUpdateClip("Javelin_Idle", idleSprites, 20f, true);

            // 2. Create Javelin_Walk clip (33 frames, looping)
            AnimationClip walkClip = CreateOrUpdateClip("Javelin_Walk", walkSprites, 20f, true);

            // 3. Create Javelin_Attack clip (48 frames, non-looping)
            AnimationClip attackClip = CreateOrUpdateClip("Javelin_Attack", attackSprites, 24f, false);

            AssetDatabase.SaveAssets();

            // 4. Create Animator Controller
            CreateAnimatorController(idleClip, walkClip, attackClip);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=green>[JavelinAnimationSetup] Javelin Animation clips & Animator Controller successfully generated!</color>");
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

        private static void CreateAnimatorController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip attackClip)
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
            EnsureParameter(controller, "SpearWindup", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "SpearRelease", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "PanicDash", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "KnockedDown", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Recover", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // Find or create states
            AnimatorState idleState = GetOrCreateState(rootStateMachine, "Idle", idleClip, new Vector3(250, 0, 0));
            AnimatorState walkState = GetOrCreateState(rootStateMachine, "Walk", walkClip, new Vector3(250, 120, 0));
            AnimatorState attackState = GetOrCreateState(rootStateMachine, "Attack", attackClip, new Vector3(560, 0, 0));

            rootStateMachine.defaultState = idleState;

            // Clear old transitions to prevent duplication
            ClearTransitions(idleState);
            ClearTransitions(walkState);
            ClearTransitions(attackState);
            ClearAnyStateTransitions(rootStateMachine);

            // 1. Idle -> Walk (IsWalking == true OR IsPatrolling == true OR State == 1)
            var i2w1 = idleState.AddTransition(walkState);
            i2w1.hasExitTime = false;
            i2w1.duration = 0.05f;
            i2w1.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");

            var i2w2 = idleState.AddTransition(walkState);
            i2w2.hasExitTime = false;
            i2w2.duration = 0.05f;
            i2w2.AddCondition(AnimatorConditionMode.If, 0, "IsPatrolling");

            var i2w3 = idleState.AddTransition(walkState);
            i2w3.hasExitTime = false;
            i2w3.duration = 0.05f;
            i2w3.AddCondition(AnimatorConditionMode.Equals, 1, "State");

            // 2. Walk -> Idle (IsWalking == false AND IsPatrolling == false OR State == 0)
            var w2i1 = walkState.AddTransition(idleState);
            w2i1.hasExitTime = false;
            w2i1.duration = 0.05f;
            w2i1.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");
            w2i1.AddCondition(AnimatorConditionMode.IfNot, 0, "IsPatrolling");

            var w2i2 = walkState.AddTransition(idleState);
            w2i2.hasExitTime = false;
            w2i2.duration = 0.05f;
            w2i2.AddCondition(AnimatorConditionMode.Equals, 0, "State");

            // 3. Any State -> Attack (Attack / ThrowAttack / SpearThrow / SpearWindup / State == 2)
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

            var any2Atk3 = rootStateMachine.AddAnyStateTransition(attackState);
            any2Atk3.hasExitTime = false;
            any2Atk3.duration = 0.05f;
            any2Atk3.canTransitionToSelf = false;
            any2Atk3.AddCondition(AnimatorConditionMode.If, 0, "SpearThrow");

            var any2Atk4 = rootStateMachine.AddAnyStateTransition(attackState);
            any2Atk4.hasExitTime = false;
            any2Atk4.duration = 0.05f;
            any2Atk4.canTransitionToSelf = false;
            any2Atk4.AddCondition(AnimatorConditionMode.If, 0, "SpearWindup");

            var any2Atk5 = rootStateMachine.AddAnyStateTransition(attackState);
            any2Atk5.hasExitTime = false;
            any2Atk5.duration = 0.05f;
            any2Atk5.canTransitionToSelf = false;
            any2Atk5.AddCondition(AnimatorConditionMode.Equals, 2, "State");

            // 4. Attack -> Idle upon completion
            var atk2Idle = attackState.AddTransition(idleState);
            atk2Idle.hasExitTime = true;
            atk2Idle.exitTime = 1.0f;
            atk2Idle.duration = 0.05f;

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

            var newState = sm.AddState(name, position);
            newState.motion = motion;
            return newState;
        }

        private static void ClearTransitions(AnimatorState state)
        {
            var transitions = state.transitions;
            foreach (var t in transitions)
            {
                state.RemoveTransition(t);
            }
        }

        private static void ClearAnyStateTransitions(AnimatorStateMachine sm)
        {
            var transitions = sm.anyStateTransitions;
            foreach (var t in transitions)
            {
                sm.RemoveAnyStateTransition(t);
            }
        }
    }
}
