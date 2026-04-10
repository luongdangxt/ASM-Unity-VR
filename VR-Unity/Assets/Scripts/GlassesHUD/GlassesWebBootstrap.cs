using GlassesHUD;
using AppUI;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime bootstrapper to ensure WEB analysis components exist on the HUD object.
/// MRUK creation is handled lazily by WebQrMarkerScanner when XR session is ready.
/// </summary>
public static class GlassesWebBootstrap
{
    private const string TAG = "[GlassesWebBootstrap]";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachIfNeeded();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachIfNeeded();
    }

    private static void AttachIfNeeded()
    {
        var hud = Object.FindObjectOfType<GlassesHUDUI>();
        GameObject host = null;

        if (hud != null)
        {
            host = hud.gameObject;
        }
        else
        {
            var mainUi = Object.FindObjectOfType<MainUIController>();
            if (mainUi != null)
            {
                host = mainUi.gameObject;
            }
        }

        if (host == null)
        {
            return;
        }

        if (host.GetComponent<WebQrMarkerScanner>() == null)
        {
            host.AddComponent<WebQrMarkerScanner>();
            Debug.Log($"{TAG} Added WebQrMarkerScanner to {host.name}");
        }

        if (host.GetComponent<GlassesWebAnalysisBridge>() == null)
        {
            host.AddComponent<GlassesWebAnalysisBridge>();
            Debug.Log($"{TAG} Added GlassesWebAnalysisBridge to {host.name}");
        }
    }
}
