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

        [Header("Display Duration (مدت زمان نمایش و ماندگاری)")]
        [Tooltip("آیا نشانگر تا زمانی که پلیر داخل محدوده این تریگر است روی صفحه بماند؟")]
        [SerializeField] private bool stayWhileInsideTrigger = false;

        [Tooltip("مدت زمان نمایش دکمه بر حسب ثانیه (در صورت غیرفعال بودن StayWhileInsideTrigger)")]
        [SerializeField] private float duration = 3.0f;

        [Header("Prompt Size & Scale (تنظیم سایز و مقیاس آیکون راهنما)")]
        [Tooltip("ضریب مقیاس اندازه دکمه و متن روی صفحه (مثلاً 1.0 عادی، 1.35 پیش‌فرض، 1.8 تا 2.5 برای دکمه‌های بزرگ‌تر و کاملاً واضح)")]
        [Range(0.4f, 4.0f)]
        [SerializeField] private float promptScale = 1.35f;

        [Tooltip("آیا ابعاد پیکسلی آیکون دکمه به صورت دستی تعیین شود؟")]
        [SerializeField] private bool overrideIconSize = false;

        [Tooltip("ابعاد پیکسلی دستی برای آیکون دکمه (عرض و ارتفاع بر حسب پیکسل)")]
        [SerializeField] private Vector2 customIconSize = new Vector2(128f, 128f);

        [Header("Screen Position Customization (شخصی‌سازی موقعیت روی صفحه)")]
        [Tooltip("در صورت فعال بودن، می‌توانید مکان دقیق قرارگیری این دکمه را تغییر دهید")]
        [SerializeField] private bool overrideScreenPosition = false;
        [SerializeField] private Vector2 customScreenOffset = new Vector2(0f, -90f);

        [Header("Trigger Behavior")]
        [Tooltip("آیا این تریگر فقط یک‌بار در طول بازی فعال شود؟")]
        [SerializeField] private bool triggerOnce = true;

        [Tooltip("آیا فقط کاراکتر تحت کنترل پلیر (هاست فعال یا روح) آن را فعال کند؟")]
        [SerializeField] private bool onlyForPlayer = true;

        public KeyPromptType PromptKey { get => promptKey; set => promptKey = value; }
        public float PromptScale { get => promptScale; set => promptScale = value; }
        public bool OverrideIconSize { get => overrideIconSize; set => overrideIconSize = value; }
        public Vector2 CustomIconSize { get => customIconSize; set => customIconSize = value; }
        public bool StayWhileInsideTrigger { get => stayWhileInsideTrigger; set => stayWhileInsideTrigger = value; }
        public float Duration { get => duration; set => duration = value; }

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

        private void OnTriggerExit2D(Collider2D collision)
        {
            if (stayWhileInsideTrigger && IsPlayer(collision))
            {
                if (ScreenPromptUI.Instance != null)
                {
                    ScreenPromptUI.Instance.FadeOutPrompt();
                }
            }
        }

        public void TriggerPrompt()
        {
            EnsureScreenPromptUI();

            if (ScreenPromptUI.Instance != null)
            {
                Vector2? offset = overrideScreenPosition ? customScreenOffset : null;
                Vector2? iconDim = overrideIconSize ? customIconSize : null;
                float finalDuration = stayWhileInsideTrigger ? 9999f : duration;
                ScreenPromptUI.Instance.ShowPrompt(promptKey, finalDuration, hintText, offset, customSprite, promptScale, iconDim);
                Debug.Log($"<color=cyan>[ScreenPromptTrigger] Activated prompt '{promptKey}' (Scale: {promptScale}) for {(stayWhileInsideTrigger ? "StayWhileInside" : duration + "s")} at offset {offset?.ToString() ?? "Default"}.</color>");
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
                GameObject uiObj = new GameObject("ScreenPromptUI", typeof(ScreenPromptUI));
                DontDestroyOnLoad(uiObj);
            }
        }

        private bool IsPlayer(Collider2D col)
        {
            if (col == null) return false;

            // فرم روح نباید تریگرهای پیام/پرامپت را فعال کند
            if (col.GetComponentInParent<SoulController>() != null || col.GetComponent<SoulController>() != null)
            {
                return false;
            }

            // ۱. بررسی هاست تسخیر شده توسط پلیر
            var host = col.GetComponentInParent<Host.HostController>();
            if (host != null && host.IsPossessed && !host.IsKnockedDown)
            {
                return true;
            }

            // ۲. بررسی تگ Player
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
