using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.Save;
using HollowHost.Soul;
using HollowHost.Host;

namespace HollowHost.Environment
{
    /// <summary>
    /// کنترلر سنگ جادویی چک‌پوینت (Checkpoint Stone):
    /// - استون شیت دارای ۴۹ فریم است (از فریم ۰ تا ۴۸)
    /// - حالت غیرفعال: فریم ۰ ثابت قرمز (بدون انیمیشن تکرارشونده)
    /// - با ورود هاست پلیر: انیمیشن فعال‌سازی از فریم ۰ تا ۴۸ یک‌بار پخش می‌شود
    /// - پایان انیمیشن: به صورت دائمی روی فریم ۴۸ (آبی) می‌ماند
    /// - ذخیره دائمی: در صورت لود مجدد بازی، روی فریم ۴۸ (آبی) باقی می‌ماند
    /// - عدم ذخیره مجدد: هر چک‌پوینت فعال شده دیگر تکرار سیو ندارد
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Header("Checkpoint Identification")]
        [SerializeField] private string checkpointId = "Checkpoint_Main";
        [SerializeField] private bool isActivated = false;

        [Header("Animation Settings")]
        [SerializeField] private float animationFps = 24f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Stone Sheet Frames (49 Frames: 0=Red, 48=Blue)")]
        [SerializeField] private Sprite[] stoneFrames;

        [Header("Feedback")]
        [SerializeField] private float healAmount = 300f;

        private bool isTransitioning = false;

        public string CheckpointId => checkpointId;
        public bool IsActivated => isActivated;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            ResolveSprites();
        }

        private void OnValidate()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            ResolveSprites();

            if (spriteRenderer != null && (spriteRenderer.sprite == null || !isActivated))
            {
                SetFrame(0);
            }
        }

        private void Reset()
        {
            OnValidate();
        }

        private void Start()
        {
            // اگر قبلاً در این چک‌پوینت بازی ذخیره شده بود، از ابتدا به صورت فعال و روشن (فریم ۴۸ آبی) نمایش داده شود
            if (SaveManager.Instance != null && SaveManager.Instance.IsCheckpointSavedAsActive(checkpointId))
            {
                isActivated = true;
            }

            if (isActivated)
            {
                SetFrame(GetLastFrameIndex());
            }
            else
            {
                SetFrame(0);
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            // ۱. اگر قبلاً فعال شده یا در حال ترنزیشن است، هیچ عملیات و سیو مجددی انجام نشود
            if (isActivated || isTransitioning)
            {
                return;
            }

            // ۲. در حالت روح، هیچ‌وقت سیو یا فعال نشود
            if (PossessionManager.Instance != null && PossessionManager.Instance.IsSoulForm)
            {
                return;
            }

            // ۳. بررسی نفوذ کلایدر روح
            if (collision.GetComponentInParent<SoulController>() != null ||
                collision.GetComponent<SoulController>() != null)
            {
                return;
            }

            // ۴. فقط در صورتی که کاراکتر (هاست) تسخیر شده توسط پلیر وارد شود، سیو و فعال شود
            HostController host = collision.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed && !host.IsKnockedDown)
            {
                StartCoroutine(ActivationSequenceRoutine(host));
            }
        }

        private IEnumerator ActivationSequenceRoutine(HostController host)
        {
            isTransitioning = true;
            isActivated = true;

            // پر شدن کامل هلث هاست و آپدیت HUD
            if (host != null)
            {
                host.RestoreHealth(healAmount);
                if (UI.PlayerHUD.Instance != null)
                {
                    UI.PlayerHUD.Instance.UpdateHealth(host.CurrentHealth, host.MaxHealth);
                }
            }

            // افکت‌های فعال‌سازی (جرقه‌های آسمانی، دود و شیک ملایم)
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.5f, 16);
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.8f);
            }
            Debug.Log($"<color=cyan>[Checkpoint] Checkpoint '{checkpointId}' activating transition to blue...</color>");

            // ذخیره وضعیت در فایل JSON (یک‌بار برای همیشه)
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.Save(checkpointId, transform.position);
            }

            // پخش انیمیشن ترنزیشن از فریم ۰ تا فریم ۴۸
            int lastIndex = GetLastFrameIndex();
            float frameInterval = 1f / Mathf.Max(1f, animationFps);
            for (int i = 0; i <= lastIndex; i++)
            {
                SetFrame(i);
                yield return new WaitForSeconds(frameInterval);
            }

            // پس از پایان انیمیشن، به صورت ثابت روی فریم ۴۸ (آبی) می‌ماند
            SetFrame(lastIndex);
            isTransitioning = false;
        }

        public void SetState(bool active)
        {
            isActivated = active;
            if (isActivated)
            {
                SetFrame(GetLastFrameIndex());
            }
            else
            {
                SetFrame(0);
            }
        }

        private void SetFrame(int index)
        {
            if (stoneFrames != null && stoneFrames.Length > 0 && spriteRenderer != null)
            {
                int clamped = Mathf.Clamp(index, 0, stoneFrames.Length - 1);
                spriteRenderer.sprite = stoneFrames[clamped];
            }
        }

        private int GetLastFrameIndex()
        {
            return stoneFrames != null && stoneFrames.Length > 0 ? stoneFrames.Length - 1 : 48;
        }

        private void ResolveSprites()
        {
#if UNITY_EDITOR
            if (stoneFrames == null || stoneFrames.Length < 49)
            {
                var objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/CheckPoint/checkpoint_stone_transparent.png");
                var list = new List<Sprite>();
                foreach (var obj in objs)
                {
                    if (obj is Sprite s) list.Add(s);
                }
                list.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
                if (list.Count > 0)
                {
                    stoneFrames = list.ToArray();
                }
            }
#endif
        }

        private static int ExtractFrameIndex(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            int lastUnderscore = name.LastIndexOf('_');
            if (lastUnderscore >= 0 && int.TryParse(name.Substring(lastUnderscore + 1), out int idx))
            {
                return idx;
            }
            return 0;
        }
    }
}
