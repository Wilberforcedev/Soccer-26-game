using TMPro;
using UnityEngine;

namespace FC2026
{
    /// <summary>Applies AERO Soccer 2027 branding to the runtime-generated mobile hub.</summary>
    public sealed class AEROSoccer2027Branding : MonoBehaviour
    {
        private const string Brand = "AERO Soccer 2027";
        private const string LegacyBrand = "FC 2026";
        private float nextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachBranding()
        {
            var host = FindFirstObjectByType<FC2026MobileHub>();
            if (host == null)
                host = new GameObject(Brand).AddComponent<FC2026MobileHub>();
            if (host.GetComponent<AEROSoccer2027Branding>() == null)
                host.gameObject.AddComponent<AEROSoccer2027Branding>();
            host.gameObject.name = Brand;
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }

        private void Update()
        {
            // The hub creates new labels on page changes. A legacy title can reappear
            // until the next scan, even while gameplay is paused.
            if (Time.unscaledTime < nextRefresh)
                return;
            nextRefresh = Time.unscaledTime + 0.5f;
            foreach (var label in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (label == null || string.IsNullOrEmpty(label.text))
                    continue;
                if (label.text.Contains(LegacyBrand))
                    label.text = label.text.Replace(LegacyBrand, Brand);
            }
            foreach (var item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (item != null && item.name.Contains(LegacyBrand))
                    item.name = item.name.Replace(LegacyBrand, Brand);
        }
    }
}
