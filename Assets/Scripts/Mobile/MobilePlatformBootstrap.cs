using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;

namespace PRJ3.Mobile
{
    /// <summary>
    /// Configures runtime defaults for Android and iOS before the first scene loads.
    /// </summary>
    public static class MobilePlatformBootstrap
    {
        private const int DefaultMobileTargetFps = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
#if UNITY_ANDROID || UNITY_IOS
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = DefaultMobileTargetFps;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#endif
            if (!EnhancedTouchSupport.enabled)
            {
                EnhancedTouchSupport.Enable();
            }
        }
    }
}
