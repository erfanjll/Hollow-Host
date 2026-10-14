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
    public static class GiantAnimationSetup
    {
        private const string AnimDir = "Assets/Animations/Giant";
        private const string ControllerPath = "Assets/Animations/Giant/GiantAnimatorController.controller";

        static GiantAnimationSetup()
        {
            EditorApplication.delayCall += CheckAndRunSetup;
        }

        [MenuItem("Tools/Giant/Setup Sprites and Animations")]
        public static void ForceSetup()
        {
            RunSetup(true);
        }

        private static void CheckAndRunSetup()
        {
            bool clipsMissing = !File.Exists(Path.Combine(AnimDir, "Giant_Idle.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_Walk.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_MeleeSmash.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_SlamAttack.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_KnockedDown.anim")) ||
                                !File.Exists(ControllerPath);

            if (clipsMissing)
            {
                RunSetup(false);
            }
        }

        public static void RunSetup(bool force)
        {
            Debug.Log("[GiantAnimationSetup] Starting Giant Sprite Sheet, Animation & Animator configuration...");

            if (!Directory.Exists(AnimDir))
            {
                Directory.CreateDirectory(AnimDir);
                AssetDatabase.Refresh();
            }

            // Verify and load sprites from each texture
            var walkSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantWalk.png", "GiantWalk");
            var shortSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantShortRange.png", "Giantsabok");
            var longSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantLongRange.png", "Giantsangin");
            var nockSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantNock.png", "GiantDie");

            if (walkSprites.Count == 0 || shortSprites.Count == 0 || longSprites.Count == 0 || nockSprites.Count == 0)
            {
                Debug.LogWarning("[GiantAnimationSetup] Sprites not fully loaded yet; reimporting sprite assets...");
                AssetDatabase.ImportAsset("Assets/Sprites/Giant/GiantWalk.png", ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Sprites/Giant/GiantShortRange.png", ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Sprites/Giant/GiantLongRange.png", ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Sprites/Giant/GiantNock.png", ImportAssetOptions.ForceUpdate);

                walkSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantWalk.png", "GiantWalk");
                shortSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantShortRange.png", "Giantsabok");
                longSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantLongRange.png", "Giantsangin");
                nockSprites = LoadSpritesSorted("Assets/Sprites/Giant/GiantNock.png", "GiantDie");
            }

            Debug.Log($"[GiantAnimationSetup] Loaded Sprites: Walk={walkSprites.Count}, Short={shortSprites.Count}, Long={longSprites.Count}, Nock={nockSprites.Count}");

            if (walkSprites.Count == 0 || shortSprites.Count == 0 || longSprites.Count == 0 || nockSprites.Count == 0)
            {
                Debug.LogError("[GiantAnimationSetup] Failed to load sprites after reimport.");
                return;
            }

            // 1. Create Giant_Idle clip (Nock frames 0..34, slow heavy breathing idle)
            var idleSprites = nockSprites.Take(Math.Min(35, nockSprites.Count)).ToList();
            AnimationClip idleClip = CreateOrUpdateClip("Giant_Idle", idleSprites, 14f, true);

            // 2. Create Giant_Walk clip (Walk frames 0..16)
            AnimationClip walkClip = CreateOrUpdateClip("Giant_Walk", walkSprites, 14f, true);

            // 3. Create Giant_MeleeSmash clip (ShortRange frames 0..48)
            AnimationClip meleeClip = CreateOrUpdateClip("Giant_MeleeSmash", shortSprites, 30f, false);

            // 4. Create Giant_SlamAttack clip (LongRange frames 0..48)
            AnimationClip slamClip = CreateOrUpdateClip("Giant_SlamAttack", longSprites, 25f, false);

            // 5. Create Giant_KnockedDown clip (Nock frames 35..48)
            var knockSprites = nockSprites.Skip(35).ToList();
            if (knockSprites.Count == 0) knockSprites = nockSprites.Take(1).ToList();
            AnimationClip knockClip = CreateOrUpdateClip("Giant_KnockedDown", knockSprites, 14f, false);

            AssetDatabase.SaveAssets();

            // 6. Create Animator Controller
            CreateAnimatorController(idleClip, walkClip, meleeClip, slamClip, knockClip);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=green>[GiantAnimationSetup] Giant Animation clips & Animator Controller successfully generated!</color>");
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

        private static void CreateAnimatorController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip meleeClip, AnimationClip slamClip, AnimationClip knockClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            // Ensure parameters exist
            EnsureParameter(controller, "State", AnimatorControllerParameterType.Int);
            EnsureParameter(controller, "IsWalking", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "MeleeSmash", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "SlamAttack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "KnockDown", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Recover", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // Find or create states
            AnimatorState idleState = GetOrCreateState(rootStateMachine, "Idle", idleClip, new Vector3(250, 0, 0));
            AnimatorState walkState = GetOrCreateState(rootStateMachine, "Walk", walkClip, new Vector3(250, 120, 0));
            AnimatorState meleeState = GetOrCreateState(rootStateMachine, "MeleeSmash", meleeClip, new Vector3(560, -60, 0));
            AnimatorState slamState = GetOrCreateState(rootStateMachine, "SlamAttack", slamClip, new Vector3(560, 40, 0));
            AnimatorState knockState = GetOrCreateState(rootStateMachine, "KnockedDown", knockClip, new Vector3(560, 140, 0));

            rootStateMachine.defaultState = idleState;

            // Clear old transitions to prevent duplication
            ClearTransitions(idleState);
            ClearTransitions(walkState);
            ClearTransitions(meleeState);
            ClearTransitions(slamState);
            ClearTransitions(knockState);
            ClearAnyStateTransitions(rootStateMachine);

            // 1. Idle -> Walk (IsWalking == true OR State == 1)
            var i2w1 = idleState.AddTransition(walkState);
            i2w1.hasExitTime = false;
            i2w1.duration = 0.05f;
            i2w1.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");

            var i2w2 = idleState.AddTransition(walkState);
            i2w2.hasExitTime = false;
            i2w2.duration = 0.05f;
            i2w2.AddCondition(AnimatorConditionMode.Equals, 1, "State");

            // 2. Walk -> Idle (IsWalking == false OR State == 0)
            var w2i1 = walkState.AddTransition(idleState);
            w2i1.hasExitTime = false;
            w2i1.duration = 0.05f;
            w2i1.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");

            var w2i2 = walkState.AddTransition(idleState);
            w2i2.hasExitTime = false;
            w2i2.duration = 0.05f;
            w2i2.AddCondition(AnimatorConditionMode.Equals, 0, "State");

            // 3. Any State -> MeleeSmash (Trigger or State == 3)
            var any2Melee1 = rootStateMachine.AddAnyStateTransition(meleeState);
            any2Melee1.hasExitTime = false;
            any2Melee1.duration = 0.05f;
            any2Melee1.canTransitionToSelf = false;
            any2Melee1.AddCondition(AnimatorConditionMode.If, 0, "MeleeSmash");

            var any2Melee2 = rootStateMachine.AddAnyStateTransition(meleeState);
            any2Melee2.hasExitTime = false;
            any2Melee2.duration = 0.05f;
            any2Melee2.canTransitionToSelf = false;
            any2Melee2.AddCondition(AnimatorConditionMode.Equals, 3, "State");

            // MeleeSmash -> Idle upon completion
            var melee2Idle = meleeState.AddTransition(idleState);
            melee2Idle.hasExitTime = true;
            melee2Idle.exitTime = 1.0f;
            melee2Idle.duration = 0.05f;

            // 4. Any State -> SlamAttack (Trigger or State == 2)
            var any2Slam1 = rootStateMachine.AddAnyStateTransition(slamState);
            any2Slam1.hasExitTime = false;
            any2Slam1.duration = 0.05f;
            any2Slam1.canTransitionToSelf = false;
            any2Slam1.AddCondition(AnimatorConditionMode.If, 0, "SlamAttack");

            var any2Slam2 = rootStateMachine.AddAnyStateTransition(slamState);
            any2Slam2.hasExitTime = false;
            any2Slam2.duration = 0.05f;
            any2Slam2.canTransitionToSelf = false;
            any2Slam2.AddCondition(AnimatorConditionMode.Equals, 2, "State");

            // SlamAttack -> Idle upon completion
            var slam2Idle = slamState.AddTransition(idleState);
            slam2Idle.hasExitTime = true;
            slam2Idle.exitTime = 1.0f;
            slam2Idle.duration = 0.05f;

            // 5. Any State -> KnockedDown (Trigger or State == 4)
            var any2Knock1 = rootStateMachine.AddAnyStateTransition(knockState);
            any2Knock1.hasExitTime = false;
            any2Knock1.duration = 0.05f;
            any2Knock1.canTransitionToSelf = false;
            any2Knock1.AddCondition(AnimatorConditionMode.If, 0, "KnockDown");

            var any2Knock2 = rootStateMachine.AddAnyStateTransition(knockState);
            any2Knock2.hasExitTime = false;
            any2Knock2.duration = 0.05f;
            any2Knock2.canTransitionToSelf = false;
            any2Knock2.AddCondition(AnimatorConditionMode.Equals, 4, "State");

            // KnockedDown -> Idle (Trigger Recover or State == 0)
            var knock2Idle1 = knockState.AddTransition(idleState);
            knock2Idle1.hasExitTime = false;
            knock2Idle1.duration = 0.05f;
            knock2Idle1.AddCondition(AnimatorConditionMode.If, 0, "Recover");

            var knock2Idle2 = knockState.AddTransition(idleState);
            knock2Idle2.hasExitTime = false;
            knock2Idle2.duration = 0.05f;
            knock2Idle2.AddCondition(AnimatorConditionMode.Equals, 0, "State");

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
