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

        private const int CurrentSetupVersion = 5;

        static GiantAnimationSetup()
        {
            EditorApplication.delayCall += CheckAndRunSetup;
        }

        [MenuItem("Tools/Giant/Setup Sprites and Animations")]
        public static void ForceSetup()
        {
            RunSetup(true);
            EditorPrefs.SetInt("GiantAnimSetupVersion", CurrentSetupVersion);
        }

        private static void CheckAndRunSetup()
        {
            int savedVersion = EditorPrefs.GetInt("GiantAnimSetupVersion", 0);
            bool clipsMissing = !File.Exists(Path.Combine(AnimDir, "Giant_Idle.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_Walk.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_MeleeSmash.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_SlamAttack.anim")) ||
                                !File.Exists(Path.Combine(AnimDir, "Giant_KnockedDown.anim")) ||
                                !File.Exists(ControllerPath);

            if (clipsMissing || savedVersion < CurrentSetupVersion)
            {
                RunSetup(true);
                EditorPrefs.SetInt("GiantAnimSetupVersion", CurrentSetupVersion);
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

            // 1. Create Giant_Idle clip (Single normal standing picture)
            var idleSprites = new List<Sprite> { nockSprites[0] };
            AnimationClip idleClip = CreateOrUpdateClip("Giant_Idle", idleSprites, 1f, true);

            // 2. Create Giant_Walk clip (Walk frames 0..16, 17 frames at 16 fps = 1.06s loop)
            AnimationClip walkClip = CreateOrUpdateClip("Giant_Walk", walkSprites, 16f, true);

            // 3. Create Giant_MeleeSmash clip (ShortRange frames 0..48, 49 frames at 30 fps = 1.63s)
            AnimationClip meleeClip = CreateOrUpdateClip("Giant_MeleeSmash", shortSprites, 30f, false);

            // 4. Create Giant_SlamAttack clip (LongRange frames 0..48, 49 frames at 25 fps = 1.96s)
            AnimationClip slamClip = CreateOrUpdateClip("Giant_SlamAttack", longSprites, 25f, false);

            // 4b. Create Giant_SlamAttack_Return clip (Reversing hammer slam from impact frame 17 back down to 0, 18 frames at 36 fps = 0.50s)
            var slamReturnSprites = longSprites.Take(18).AsEnumerable().Reverse().ToList();
            AnimationClip slamReturnClip = CreateOrUpdateClip("Giant_SlamAttack_Return", slamReturnSprites, 36f, false);

            // 5. Create Giant_KnockedDown clip (All 49 frames: GiantDie_0 to GiantDie_48 at 28 fps = 1.75s)
            AnimationClip knockClip = CreateOrUpdateClip("Giant_KnockedDown", nockSprites, 28f, false);

            // 6. Create Giant_KnockedDown_Rest clip (single frame GiantDie_48 resting flat on ground)
            var restSprites = new List<Sprite> { nockSprites.Last() };
            AnimationClip restClip = CreateOrUpdateClip("Giant_KnockedDown_Rest", restSprites, 10f, true);

            // 7. Create Giant_StandUp clip (reversing all 49 knockdown frames: GiantDie_48 down to GiantDie_0 at 30 fps = 1.63s)
            var standUpSprites = nockSprites.AsEnumerable().Reverse().ToList();
            AnimationClip standUpClip = CreateOrUpdateClip("Giant_StandUp", standUpSprites, 30f, false);

            AssetDatabase.SaveAssets();

            // 8. Create Animator Controller
            CreateAnimatorController(idleClip, walkClip, meleeClip, slamClip, slamReturnClip, knockClip, restClip, standUpClip);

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

        private static void CreateAnimatorController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip meleeClip, AnimationClip slamClip, AnimationClip slamReturnClip, AnimationClip knockClip, AnimationClip restClip, AnimationClip standUpClip)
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
            EnsureParameter(controller, "SlamAttack_Return", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "KnockDown", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "StandUp", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Recover", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // Find or create states
            AnimatorState idleState = GetOrCreateState(rootStateMachine, "Idle", idleClip, new Vector3(250, 0, 0));
            AnimatorState walkState = GetOrCreateState(rootStateMachine, "Walk", walkClip, new Vector3(250, 120, 0));
            AnimatorState meleeState = GetOrCreateState(rootStateMachine, "MeleeSmash", meleeClip, new Vector3(560, -60, 0));
            AnimatorState slamState = GetOrCreateState(rootStateMachine, "SlamAttack", slamClip, new Vector3(560, 40, 0));
            AnimatorState slamReturnState = GetOrCreateState(rootStateMachine, "SlamAttack_Return", slamReturnClip, new Vector3(780, 40, 0));
            AnimatorState knockState = GetOrCreateState(rootStateMachine, "KnockedDown", knockClip, new Vector3(560, 140, 0));
            AnimatorState restState = GetOrCreateState(rootStateMachine, "KnockedDown_Rest", restClip, new Vector3(560, 220, 0));
            AnimatorState standUpState = GetOrCreateState(rootStateMachine, "StandUp", standUpClip, new Vector3(250, 220, 0));

            rootStateMachine.defaultState = idleState;

            // Clear old transitions to prevent duplication
            ClearTransitions(idleState);
            ClearTransitions(walkState);
            ClearTransitions(meleeState);
            ClearTransitions(slamState);
            ClearTransitions(slamReturnState);
            ClearTransitions(knockState);
            ClearTransitions(restState);
            ClearTransitions(standUpState);
            ClearAnyStateTransitions(rootStateMachine);

            // 1. Idle -> Walk (IsWalking == true)
            var i2w1 = idleState.AddTransition(walkState);
            i2w1.hasExitTime = false;
            i2w1.duration = 0f;
            i2w1.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");

            // 2. Walk -> Idle (IsWalking == false)
            var w2i1 = walkState.AddTransition(idleState);
            w2i1.hasExitTime = false;
            w2i1.duration = 0f;
            w2i1.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");

            // 3. Any State -> MeleeSmash (Trigger or State == 3)
            var any2Melee1 = rootStateMachine.AddAnyStateTransition(meleeState);
            any2Melee1.hasExitTime = false;
            any2Melee1.duration = 0.05f;
            any2Melee1.canTransitionToSelf = false;
            any2Melee1.AddCondition(AnimatorConditionMode.If, 0, "MeleeSmash");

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

            // SlamAttack -> Idle upon completion
            var slam2Idle = slamState.AddTransition(idleState);
            slam2Idle.hasExitTime = true;
            slam2Idle.exitTime = 1.0f;
            slam2Idle.duration = 0.05f;

            // SlamAttack -> SlamAttack_Return (Trigger "SlamAttack_Return")
            var slam2Return = slamState.AddTransition(slamReturnState);
            slam2Return.hasExitTime = false;
            slam2Return.duration = 0.05f;
            slam2Return.AddCondition(AnimatorConditionMode.If, 0, "SlamAttack_Return");

            // SlamAttack_Return -> Idle upon completion
            var return2Idle = slamReturnState.AddTransition(idleState);
            return2Idle.hasExitTime = true;
            return2Idle.exitTime = 1.0f;
            return2Idle.duration = 0.05f;

            // 5. Any State -> KnockedDown (Trigger or State == 4)
            var any2Knock1 = rootStateMachine.AddAnyStateTransition(knockState);
            any2Knock1.hasExitTime = false;
            any2Knock1.duration = 0.05f;
            any2Knock1.canTransitionToSelf = false;
            any2Knock1.AddCondition(AnimatorConditionMode.If, 0, "KnockDown");

            // KnockedDown -> KnockedDown_Rest upon completion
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

            // StandUp -> Idle upon completion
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
