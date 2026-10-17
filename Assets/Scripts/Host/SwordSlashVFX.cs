using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HollowHost.Host
{
    public enum SwordSlashType
    {
        Light1 = 0,
        Light2 = 1,
        Light3 = 2,
        Heavy = 3,
        GiantSweep = 4
    }

    /// <summary>
    /// Fast 3-frame animated anime-style sword slash effect for Ran's katana and Giant's hammer strikes.
    /// Self-animates at 24 FPS (~0.12s total duration) and auto-destroys.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SwordSlashVFX : MonoBehaviour
    {
        [SerializeField] private SwordSlashType slashType = SwordSlashType.Light1;
        [SerializeField] private float fps = 24f;
        [SerializeField] private Sprite[] frames;

        private SpriteRenderer sr;
        private static Sprite[] allLoadedSprites;
        private static Sprite[] giantSweepSprites;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        public void Initialize(SwordSlashType type, int facingDirection, Vector3 position, float scaleMultiplier = 1.0f)
        {
            slashType = type;
            transform.position = position;

            Vector3 scale = transform.localScale * scaleMultiplier;
            scale.x = Mathf.Abs(scale.x) * facingDirection;
            transform.localScale = scale;

            LoadFramesForType(type);
            StartCoroutine(PlayRoutine());
        }

        private void LoadFramesForType(SwordSlashType type)
        {
            if (type == SwordSlashType.GiantSweep)
            {
                if (giantSweepSprites == null || giantSweepSprites.Length < 3)
                {
                    // ۱. بارگذاری مستقیم از فولدر Resources (پشتیبانی کامل در ادیتور و بیلد نهایی)
                    var resSprites = Resources.LoadAll<Sprite>("VFX/GiantHammerSweepVFX");
                    if (resSprites != null && resSprites.Length >= 3)
                    {
                        var list = new List<Sprite>();
                        string[] names = new string[] { "GiantHammerSweep_0", "GiantHammerSweep_1", "GiantHammerSweep_2" };
                        for (int i = 0; i < names.Length; i++)
                        {
                            foreach (var s in resSprites)
                            {
                                if (s != null && s.name == names[i]) { list.Add(s); break; }
                            }
                        }
                        if (list.Count == 3) giantSweepSprites = list.ToArray();
                    }

                    // ۲. فال‌بک جستجو در حافظه و اسِت‌دیتابیس در محیط ادیتور
                    if (giantSweepSprites == null || giantSweepSprites.Length < 3)
                    {
                        var list = new List<Sprite>();
                        var assets = Resources.FindObjectsOfTypeAll<Sprite>();
                        string[] names = new string[] { "GiantHammerSweep_0", "GiantHammerSweep_1", "GiantHammerSweep_2" };
                        for (int i = 0; i < names.Length; i++)
                        {
                            Sprite found = null;
                            foreach (var s in assets)
                            {
                                if (s != null && s.name == names[i]) { found = s; break; }
                            }
#if UNITY_EDITOR
                            if (found == null)
                            {
                                var editorAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/VFX/GiantHammerSweepVFX.png") ??
                                                   UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Giant/GiantHammerSweepVFX.png");
                                if (editorAssets != null)
                                {
                                    foreach (var a in editorAssets)
                                    {
                                        if (a is Sprite sp && sp.name == names[i]) { found = sp; break; }
                                    }
                                }
                            }
#endif
                            if (found != null) list.Add(found);
                        }
                        if (list.Count == 3) giantSweepSprites = list.ToArray();
                    }
                }

                if (giantSweepSprites != null && giantSweepSprites.Length >= 3)
                {
                    frames = giantSweepSprites;
                    fps = 18f; // Heavy, deliberate sweep
                }
                return;
            }

            if (allLoadedSprites == null || allLoadedSprites.Length < 12)
            {
                // ۱. بارگذاری مستقیم از فولدر Resources (پشتیبانی کامل در ادیتور و بیلد نهایی)
                var resSprites = Resources.LoadAll<Sprite>("VFX/RanSwordSlashVFX");
                if (resSprites != null && resSprites.Length >= 12)
                {
                    var list = new List<Sprite>();
                    string[] names = new string[]
                    {
                        "RanSlash_Light1_0", "RanSlash_Light1_1", "RanSlash_Light1_2",
                        "RanSlash_Light2_0", "RanSlash_Light2_1", "RanSlash_Light2_2",
                        "RanSlash_Light3_0", "RanSlash_Light3_1", "RanSlash_Light3_2",
                        "RanSlash_Heavy_0",  "RanSlash_Heavy_1",  "RanSlash_Heavy_2"
                    };
                    for (int i = 0; i < names.Length; i++)
                    {
                        foreach (var s in resSprites)
                        {
                            if (s != null && s.name == names[i]) { list.Add(s); break; }
                        }
                    }
                    if (list.Count == 12) allLoadedSprites = list.ToArray();
                }

                // ۲. فال‌بک جستجو در حافظه و اسِت‌دیتابیس در محیط ادیتور
                if (allLoadedSprites == null || allLoadedSprites.Length < 12)
                {
                    var list = new List<Sprite>();
                    var assets = Resources.FindObjectsOfTypeAll<Sprite>();
                    string[] names = new string[]
                    {
                        "RanSlash_Light1_0", "RanSlash_Light1_1", "RanSlash_Light1_2",
                        "RanSlash_Light2_0", "RanSlash_Light2_1", "RanSlash_Light2_2",
                        "RanSlash_Light3_0", "RanSlash_Light3_1", "RanSlash_Light3_2",
                        "RanSlash_Heavy_0",  "RanSlash_Heavy_1",  "RanSlash_Heavy_2"
                    };

                    for (int i = 0; i < names.Length; i++)
                    {
                        Sprite found = null;
                        foreach (var s in assets)
                        {
                            if (s != null && s.name == names[i])
                            {
                                found = s;
                                break;
                            }
                        }
#if UNITY_EDITOR
                        if (found == null)
                        {
                            var editorAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/VFX/RanSwordSlashVFX.png") ??
                                               UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Ran/RanSwordSlashVFX.png");
                            if (editorAssets != null)
                            {
                                foreach (var a in editorAssets)
                                {
                                    if (a is Sprite sp && sp.name == names[i])
                                    {
                                        found = sp;
                                        break;
                                    }
                                }
                            }
                        }
#endif
                        if (found != null) list.Add(found);
                    }
                    if (list.Count == 12) allLoadedSprites = list.ToArray();
                }
            }

            if (allLoadedSprites != null && allLoadedSprites.Length >= 12)
            {
                int startIndex = (int)type * 3;
                frames = new Sprite[]
                {
                    allLoadedSprites[startIndex],
                    allLoadedSprites[startIndex + 1],
                    allLoadedSprites[startIndex + 2]
                };
            }
        }

        private IEnumerator PlayRoutine()
        {
            if (frames == null || frames.Length == 0)
            {
                Destroy(gameObject);
                yield break;
            }

            float frameTime = 1f / fps;
            for (int i = 0; i < frames.Length; i++)
            {
                if (sr != null)
                {
                    sr.sprite = frames[i];
                }
                yield return new WaitForSeconds(frameTime);
            }

            Destroy(gameObject);
        }

        /// <summary>
        /// Quick static helper to spawn a sword slash VFX in world space.
        /// </summary>
        public static SwordSlashVFX Spawn(SwordSlashType type, Vector3 position, int facingDirection, float scale = 1.0f, int sortingOrder = 20)
        {
            GameObject obj = new GameObject("SwordSlashVFX_" + type);
            SpriteRenderer renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;

            // Use Default Sprite Material
            Material mat = Resources.Load<Material>("Sprites-Default");
            if (mat != null) renderer.material = mat;

            SwordSlashVFX vfx = obj.AddComponent<SwordSlashVFX>();
            vfx.Initialize(type, facingDirection, position, scale);
            return vfx;
        }
    }
}
