using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// پل انتقال پیوسته بین صحنه‌ها برای حذف کامل هرگونه فلش، صفحه خالی، یا دیده شدن هازارد/آبجکت‌ها
    /// در فاصله زمانی آنلود شدن صحنه قبلی (مثل منو M) تا لود و آماده‌سازی کامل صحنه بعدی (مثل SampleScene).
    /// یک لایه سیاه پایدار با DontDestroyOnLoad و بالاترین SortingOrder ایجاد می‌کند.
    /// </summary>
    public static class SceneTransitionBridge
    {
        private static GameObject curtainObject;
        private static Canvas curtainCanvas;
        private static Image curtainImage;

        /// <summary>
        /// آیا پرده سیاه بین صحنه‌ای در حال حاضر فعال است؟
        /// </summary>
        public static bool IsCurtainActive => curtainObject != null && curtainObject.activeSelf;

        /// <summary>
        /// ایجاد و فعال‌سازی پرده سیاه ضد فلش در بالاترین لایه صفحه (DontDestroyOnLoad).
        /// </summary>
        public static void ShowPersistentBlackCurtain()
        {
            if (curtainObject == null)
            {
                curtainObject = new GameObject("[SceneTransition_BlackCurtain]");
                Object.DontDestroyOnLoad(curtainObject);

                curtainCanvas = curtainObject.AddComponent<Canvas>();
                curtainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                curtainCanvas.sortingOrder = 32767; // بالاترین مقدار ممکن در سیستم رندر یونیتی

                var scaler = curtainObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                var raycaster = curtainObject.AddComponent<GraphicRaycaster>();
                raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

                GameObject imgObj = new GameObject("BlackBackdrop", typeof(RectTransform), typeof(Image));
                imgObj.transform.SetParent(curtainObject.transform, false);

                curtainImage = imgObj.GetComponent<Image>();
                curtainImage.color = Color.black;
                curtainImage.raycastTarget = true; // جلوگیری از کلیک‌های ناخواسته هنگام لود

                RectTransform rt = curtainImage.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                curtainObject.SetActive(true);
                if (curtainImage != null)
                {
                    curtainImage.color = Color.black;
                }
            }
        }

        /// <summary>
        /// حذف پرده سیاه پایدار (وقتی کنترلر کات‌سین در صحنه مقصد خودش کنترل پرده را به دست گرفت).
        /// </summary>
        public static void DismissPersistentBlackCurtain()
        {
            if (curtainObject != null)
            {
                Object.Destroy(curtainObject);
                curtainObject = null;
                curtainCanvas = null;
                curtainImage = null;
            }

            try
            {
                Canvas[] allCanvases = Resources.FindObjectsOfTypeAll<Canvas>();
                foreach (var c in allCanvases)
                {
                    if (c != null && c.name == "[SceneTransition_BlackCurtain]")
                    {
                        Object.Destroy(c.gameObject);
                    }
                }
            }
            catch { }
        }
    }
}
