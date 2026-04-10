using UnityEditor;
using UnityEngine;

namespace GlassesHUD.Editor
{
    [InitializeOnLoad]
    public static class SetupQRTracking
    {
        static SetupQRTracking()
        {
            EditorApplication.delayCall += EnsureQRTrackingEnabled;
        }

        [MenuItem("Tools/Meta XR/Ensure QR Tracking Enabled")]
        public static void EnsureQRTrackingEnabled()
        {
            var pConfig = OVRProjectConfig.CachedProjectConfig;
            if (pConfig == null) return;

            bool modified = false;

            if (pConfig.sceneSupport != OVRProjectConfig.FeatureSupport.Required && 
                pConfig.sceneSupport != OVRProjectConfig.FeatureSupport.Supported)
            {
                pConfig.sceneSupport = OVRProjectConfig.FeatureSupport.Supported;
                modified = true;
            }

            // In recent Meta XR SDKs, there is often a specific QR code tracking setting or experimental features
            // We'll leave scene support enabled as it's required for Spatial context.
            
            if (modified)
            {
                EditorUtility.SetDirty(pConfig);
                AssetDatabase.SaveAssets();
                Debug.Log("[SetupQRTracking] Enabled Scene Support in OVRProjectConfig.");
            }
        }
    }
}
