using System.Collections.Generic;
using UnityEngine;

namespace HollowHost.Combat
{
    /// <summary>
    /// Ensures all characters (Players, Hosts, Enemies) pass through each other smoothly
    /// without physics bumping, snagging, or momentum transfer, while still allowing
    /// attacks and projectiles to detect them 100%.
    /// </summary>
    public static class CharacterCollisionManager
    {
        private static readonly List<Collider2D> characterColliders = new List<Collider2D>();

        private static bool IsBoss(GameObject obj)
        {
            if (obj == null) return false;
            return obj.GetComponentInParent<AI.BossAI>() != null || obj.name.ToLower().Contains("boss");
        }

        private static bool IsBoss(Collider2D col)
        {
            if (col == null) return false;
            return IsBoss(col.gameObject);
        }

        public static void RegisterCharacter(GameObject character)
        {
            if (character == null || IsBoss(character)) return;
            Collider2D[] cols = character.GetComponentsInChildren<Collider2D>(true);
            foreach (var col in cols)
            {
                if (col != null && !IsBoss(col)) RegisterCharacterCollider(col);
            }
        }

        public static void RefreshIgnoreFor(GameObject character)
        {
            if (character == null || IsBoss(character)) return;
            Collider2D[] cols = character.GetComponentsInChildren<Collider2D>(true);
            foreach (var col in cols)
            {
                if (col != null && !IsBoss(col)) RefreshIgnoreFor(col);
            }
        }

        public static void RegisterCharacterCollider(Collider2D col)
        {
            if (col == null || IsBoss(col)) return;

            // Clean up nulls (destroyed objects)
            for (int i = characterColliders.Count - 1; i >= 0; i--)
            {
                if (characterColliders[i] == null)
                {
                    characterColliders.RemoveAt(i);
                }
            }

            if (characterColliders.Contains(col)) return;

            // Ignore collision between this character and ALL existing characters (except Boss!)
            for (int i = 0; i < characterColliders.Count; i++)
            {
                Collider2D other = characterColliders[i];
                if (other != null && other != col && !IsBoss(other))
                {
                    Physics2D.IgnoreCollision(col, other, true);
                }
            }

            characterColliders.Add(col);
        }

        /// <summary>
        /// Re-ignore collisions for a specific collider against all others.
        /// Call this after state changes (e.g., knockdown, possession) to ensure
        /// collision ignoring is still active even if Unity has reset it.
        /// </summary>
        public static void RefreshIgnoreFor(Collider2D col)
        {
            if (col == null || IsBoss(col)) return;

            for (int i = characterColliders.Count - 1; i >= 0; i--)
            {
                if (characterColliders[i] == null)
                {
                    characterColliders.RemoveAt(i);
                    continue;
                }

                if (characterColliders[i] != col && !IsBoss(characterColliders[i]))
                {
                    Physics2D.IgnoreCollision(col, characterColliders[i], true);
                }
            }

            // Also re-register if not already in the list
            if (!characterColliders.Contains(col))
            {
                characterColliders.Add(col);
            }
        }

        public static void UnregisterCharacterCollider(Collider2D col)
        {
            if (col != null)
            {
                characterColliders.Remove(col);
            }
        }

        /// <summary>
        /// نادیده‌گیری موقت برخورد فیزیکی کاراکتر (مانند رن یا ژاولین در حین دش) با بدنه باس
        /// </summary>
        public static void SetBossCollisionIgnoredFor(GameObject character, bool ignore)
        {
            if (character == null) return;
            var boss = Object.FindFirstObjectByType<AI.BossAI>();
            if (boss == null) return;

            var bossCols = boss.GetComponentsInChildren<Collider2D>();
            var charCols = character.GetComponentsInChildren<Collider2D>();

            for (int i = 0; i < bossCols.Length; i++)
            {
                var bCol = bossCols[i];
                if (bCol == null || bCol.isTrigger) continue;

                for (int j = 0; j < charCols.Length; j++)
                {
                    var cCol = charCols[j];
                    if (cCol == null || cCol.isTrigger) continue;

                    Physics2D.IgnoreCollision(cCol, bCol, ignore);
                }
            }
        }

        /// <summary>
        /// Helper to determine if an object is currently in a knocked-down / surrendered / vulnerable state.
        /// Knocked-down characters are completely invulnerable, do not take damage, do not flash red,
        /// and are ignored by incoming attacks.
        /// </summary>
        public static bool IsKnockedDown(GameObject obj)
        {
            if (obj == null) return false;

            // 1. If currently possessed by player, the character is the ACTIVE player and NEVER knocked down!
            var host = obj.GetComponentInParent<Host.HostController>();
            if (host != null && host.IsPossessed)
            {
                return false;
            }

            // 2. If the host controller itself is explicitly marked knocked down
            if (host != null && host.IsKnockedDown) return true;

            // 3. Enemy AI knocked-down checks (only when AI is active/enabled so dormant scripts don't falsely mark player)
            var needle = obj.GetComponentInParent<AI.NeedleAI>();
            if (needle != null && needle.enabled && needle.CurrentState == AI.NeedleState.KnockedDown) return true;

            var giant = obj.GetComponentInParent<AI.GiantAI>();
            if (giant != null && giant.enabled && giant.CurrentState == AI.GiantState.KnockedDown) return true;

            var chime = obj.GetComponentInParent<AI.ChimeAI>();
            if (chime != null && chime.enabled && (chime.CurrentState == AI.ChimeState.KnockedDown || chime.IsSurrendered)) return true;

            var boss = obj.GetComponentInParent<AI.BossAI>();
            if (boss != null && boss.enabled && boss.CurrentState == AI.BossState.KnockedDown) return true;

            return false;
        }
    }
}
