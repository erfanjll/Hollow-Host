using UnityEngine;
using HollowHost.UI;
using HollowHost.Soul;

namespace HollowHost.Environment
{
    /// <summary>
    /// تریگر نمایش دکمه در بالای صفحه (Screen Prompt Trigger):
    /// - با ورود کاراکتر (هاست یا روح)، نشانگر دکمه انتخاب شده در بالای صفحه برای ۳ ثانیه نمایش داده می‌شود
    /// - امکان انتخاب دکمه از لیست (Shift, Space, LeftClick, RightClick, E یا سفارشی)
    /// - امکان تنظیم متن دلخواه و شخصی‌سازی مکان دقیق روی صفحه از اینسپکتور
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ScreenPromptTrigger : MonoBehaviour
    {
        [Header("Prompt Selection (انتخاب دکمه)")]
        [Tooltip("کلیدی که مایلید روی صفحه نمایش داده شود")]
        [SerializeField] private KeyPromptType promptKey = KeyPromptType.Shift;

        [Tooltip("در صورتی که نوع روی Custom باشد، این اسپرایت نمایش داده می‌شود")]
        [SerializeField] private Sprite customSprite;

        [Tooltip("متن اختیاری راهنما (مثلاً DASH یا پرش)")]
        [SerializeField] private string hintText = "";

        [Header("Display Duration (مدت زمان نمایش - پیش‌فرض ۳ ثانیه)")]
        [SerializeField] private float duration = 3.0f;

        [Header("Screen Position Customization (شخصی‌سازی موقعیت روی صفحه)")]
        [Tooltip("در صورت فعال بودن، می‌توانید مکان دقیق قرارگیری این دکمه را تغییر دهید")]
        [SerializeField] private bool overrideScreenPosition = false;
        [SerializeField] private Vector2 customScreenOffset = new Vector2(0f, -80f);

        [Header("Trigger Behavior")]
        [Tooltip("آیا این تریگر فقط یک‌بار در طول بازی فعال شود؟")]
        [SerializeField] private bool triggerOnce = true;

        [Tooltip("آیا فقط کاراکتر تحت کنترل پلیر (هاست فعال یا روح) آن را فعال کند؟")]
        [SerializeField] private bool onlyForPlayer = true;

        private bool hasTriggered = false;

        private void Reset()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Awake()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            if (triggerOnce && hasTriggered) return;

            if (onlyForPlayer && !IsPlayer(collision))
            {
                return;
            }

            hasTriggered = true;
            TriggerPrompt();
        }

        public void TriggerPrompt()
        {
            EnsureScreenPromptUI();

            if (ScreenPromptUI.Instance != null)
            {
                Vector2? offset = overrideScreenPosition ? customScreenOffset : null;
                ScreenPromptUI.Instance.ShowPrompt(promptKey, duration, hintText, offset, customSprite);
                Debug.Log($"<color=cyan>[ScreenPromptTrigger] Activated prompt '{promptKey}' for {duration} seconds at offset {offset?.ToString() ?? "Default"}.</color>");
            }
            else
            {
                Debug.LogWarning("[ScreenPromptTrigger] ScreenPromptUI instance could not be found or created!");
            }
        }

        private void EnsureScreenPromptUI()
        {
            if (ScreenPromptUI.Instance == null)
            {
                Canvas canvas = FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    canvas.gameObject.AddComponent<ScreenPromptUI>();
                }
                else
                {
                    GameObject uiObj = new GameObject("ScreenPromptUI", typeof(ScreenPromptUI));
                    DontDestroyOnLoad(uiObj);
                }
            }
        }

        private bool IsPlayer(Collider2D col)
        {
            if (col == null) return false;

            // ۱. بررسی فرم روح
            if (col.GetComponentInParent<SoulController>() != null || col.GetComponent<SoulController>() != null)
            {
                return true;
            }

            // ۲. بررسی هاست تسخیر شده توسط پلیر
            var host = col.GetComponentInParent<Host.HostController>();
            if (host != null && host.IsPossessed && !host.IsKnockedDown)
            {
                return true;
            }

            // ۳. بررسی تگ Player
            if (col.CompareTag("Player") || (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player")))
            {
                return true;
            }

            return false;
        }

        private void OnDrawGizmos()
        {
            Collider2D col = GetComponent<Collider2D>();
            Gizmos.color = new Color(0.2f, 0.85f, 1.0f, 0.45f);

            if (col is BoxCollider2D box)
            {
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawWireCube(box.offset, box.size);
                Gizmos.color = new Color(0.2f, 0.85f, 1.0f, 0.15f);
                Gizmos.DrawCube(box.offset, box.size);
            }
            else if (col is CircleCollider2D circle)
            {
                Gizmos.DrawWireSphere(transform.position + (Vector3)circle.offset, circle.radius);
            }
            else
            {
                Gizmos.DrawWireCube(transform.position, new Vector3(1.5f, 2.5f, 0f));
            }
        }
    }
}
