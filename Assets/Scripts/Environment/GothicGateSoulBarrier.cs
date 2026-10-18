using System.Collections.Generic;
using UnityEngine;
using HollowHost.Soul;

namespace HollowHost.Environment
{
    /// <summary>
    /// سد بازدارنده روح برای دروازه‌های گوتیک ورودی مراحل.
    /// این کامپوننت بدون اضافه کردن هیچ کلایدر فیزیکی یا گیر کردن روح در زمین و کالبدها،
    /// از خروج و عبور روح به سمت چپ دروازه ورودی نقشه جلوگیری می‌کند.
    /// </summary>
    [DisallowMultipleComponent]
    public class GothicGateSoulBarrier : MonoBehaviour
    {
        public static readonly List<GothicGateSoulBarrier> ActiveBarriers = new List<GothicGateSoulBarrier>();

        [Header("تنظیمات سد روح (Soul Barrier Settings)")]
        [Tooltip("جهت ممانعت: مانع حرکت روح به سمت چپ (خروج از ابتدای مرحله) می‌شود")]
        [SerializeField] private bool blockMovingLeft = true;

        [Tooltip("تنظیم دستی آفست موقعیت مرز دروازه روی محور X")]
        [SerializeField] private float barrierOffset = 0f;

        [Tooltip("شعاع افقی تأثیرگذاری دروازه در سمت راست آن (بر حسب واحد یونیتی)")]
        [SerializeField] private float horizontalInfluenceRange = 35f;

        [Tooltip("دامنه عمودی مجاز برای اثرگذاری سد نسبت به مرکز عمودی دروازه")]
        [SerializeField] private float verticalRange = 14f;

        [Tooltip("کلایدر دروازه برای محاسبه دقیق لبه سمت راست آن (در صورت خالی بودن خودکار شناسایی می‌شود)")]
        [SerializeField] private Collider2D gateCollider;

        public bool BlockMovingLeft => blockMovingLeft;
        public float BarrierOffset { get => barrierOffset; set => barrierOffset = value; }

        private void Awake()
        {
            if (gateCollider == null)
            {
                gateCollider = GetComponent<Collider2D>();
            }
        }

        private void OnEnable()
        {
            if (!ActiveBarriers.Contains(this))
            {
                ActiveBarriers.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveBarriers.Remove(this);
        }

        /// <summary>
        /// مختصات افقی مرز بازدارنده دروازه (لبه سمت راست کلایدر یا خود دروازه).
        /// </summary>
        public float GetBarrierX()
        {
            if (gateCollider != null)
            {
                return gateCollider.bounds.max.x + barrierOffset;
            }
            return transform.position.x + barrierOffset;
        }

        /// <summary>
        /// محدودسازی حرکت روح به گونه‌ای که نتواند از سمت چپ دروازه ورودی عبور کند.
        /// </summary>
        public static bool ClampSoulMovement(SoulController soul, ref Vector3 targetPos, ref float unscaledVelX)
        {
            if (soul == null) return false;
            bool clamped = false;

            for (int i = 0; i < ActiveBarriers.Count; i++)
            {
                var barrier = ActiveBarriers[i];
                if (barrier == null || !barrier.isActiveAndEnabled) continue;

                if (barrier.blockMovingLeft)
                {
                    float barrierX = barrier.GetBarrierX();
                    float gateY = barrier.transform.position.y;

                    // بررسی محدوده عمودی دروازه
                    if (Mathf.Abs(targetPos.y - gateY) > barrier.verticalRange)
                    {
                        continue;
                    }

                    // بررسی قرار داشتن روح در محدوده تأثیر سمت راست این دروازه
                    if (targetPos.x >= barrierX - 0.35f && targetPos.x <= barrierX + barrier.horizontalInfluenceRange)
                    {
                        if (targetPos.x < barrierX)
                        {
                            targetPos.x = barrierX;
                            if (unscaledVelX < 0f) unscaledVelX = 0f;
                            clamped = true;
                        }
                    }
                }
            }

            return clamped;
        }

        /// <summary>
        /// شناسایی خودکار دروازه‌های ورودی گوتیک در صحنه و الصاق خودکار کامپوننت سد روح به آن‌ها
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void EnsureSceneBarriers()
        {
            var allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                GameObject go = tr.gameObject;
                string name = go.name;

                // شناسایی دروازه‌های ورودی گوتیک شعله‌های سرخ بر اساس نام آنها در صحنه
                if (name.Contains("دروازهٔ گوتیک شعله_های سرخ") || name.Contains("دروازه گوتیک شعله های سرخ") || name.Contains("دروازهٔ گوتیک"))
                {
                    // در مپ اول و دوم، دروازه‌های ورودی در سمت چپ هستند
                    if (go.GetComponent<GothicGateSoulBarrier>() == null)
                    {
                        go.AddComponent<GothicGateSoulBarrier>();
                        Debug.Log($"<color=cyan>[GothicGateSoulBarrier] ✓ سد روح به دروازه ورودی '{go.name}' در موقعیت {go.transform.position.x} متصل شد.</color>");
                    }
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            float bx = GetBarrierX();
            Gizmos.color = new Color(1f, 0f, 0.4f, 0.85f);
            Vector3 top = new Vector3(bx, transform.position.y + verticalRange, 0f);
            Vector3 bottom = new Vector3(bx, transform.position.y - verticalRange, 0f);
            Gizmos.DrawLine(top, bottom);
            Gizmos.DrawCube(new Vector3(bx, transform.position.y, 0f), new Vector3(0.12f, 1.2f, 0.12f));
        }
    }
}
