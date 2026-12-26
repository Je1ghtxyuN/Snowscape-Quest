using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
#endif

// Optional Windows player measurements. Only the launcher flags enable this component.
public sealed class PCVRFrameReport : MonoBehaviour
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private const int Window = 600;
    private readonly float[] intervals = new float[Window];
    private readonly float[] gpuTimes = new float[Window];
    private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
    private XRDisplaySubsystem display;
    private int frames, gpuFrames, sceneHandle;
    private float nextProbe;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Configure()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-snowUltra") >= 0)
        {
            int ultra = Array.IndexOf(QualitySettings.names, "Ultra");
            if (ultra >= 0) QualitySettings.SetQualityLevel(ultra, true);
        }
        if (Array.IndexOf(args, "-snowStats") < 0) return;
        var host = new GameObject(nameof(PCVRFrameReport));
        DontDestroyOnLoad(host);
        host.AddComponent<PCVRFrameReport>();
        Debug.Log($"[PCVR] quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} " +
                  $"gpu={SystemInfo.graphicsDeviceName} sampleWindow={Window}");
    }

    private void Update()
    {
        var scene = SceneManager.GetActiveScene();
        if (sceneHandle != scene.handle)
        {
            sceneHandle = scene.handle;
            frames = gpuFrames = 0;
            return;
        }

        if (display != null && !display.running)
        {
            display = null;
            frames = gpuFrames = 0;
        }
        if (display == null && Time.realtimeSinceStartup >= nextProbe)
        {
            nextProbe = Time.realtimeSinceStartup + 2f;
            SubsystemManager.GetInstances(displays);
            foreach (var candidate in displays)
            {
                if (!candidate.running) continue;
                display = candidate;
                frames = gpuFrames = 0;
                break;
            }
        }

        // Includes runtime pacing. This interval is distinct from the GPU time reported by XR.
        intervals[frames++] = Time.unscaledDeltaTime * 1000f;
        if (display != null && display.TryGetAppGPUTimeLastFrame(out float seconds) && seconds > 0f)
            gpuTimes[gpuFrames++] = seconds * 1000f;
        if (frames < Window) return;

        Array.Sort(intervals);
        Array.Sort(gpuTimes, 0, gpuFrames);
        string hz = display != null && display.TryGetDisplayRefreshRate(out float rate) && rate > 0f
            ? rate.ToString("F1") : "n/a";
        string drops = display != null && display.TryGetDroppedFrameCount(out int count) && count >= 0
            ? count.ToString() : "n/a";
        string gpu = gpuFrames > 0 ? gpuTimes[Mathf.CeilToInt(gpuFrames * .95f) - 1].ToString("F2") : "n/a";
        string eye = display != null ? $"{XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight}" : "n/a";
        Debug.Log($"[PCVR] scene={scene.name} XR={display != null} eye={eye} Hz={hz} " +
                  $"intervalMs(p50/p95)={intervals[Window / 2 - 1]:F2}/{intervals[Window * 95 / 100 - 1]:F2} " +
                  $"appGpuMs(p95)={gpu} gpuSamples={gpuFrames} droppedTotal={drops}");
        frames = gpuFrames = 0;
    }
#endif
}
