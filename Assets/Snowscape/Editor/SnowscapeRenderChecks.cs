using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stopwatch = System.Diagnostics.Stopwatch;

// Optional editor benchmark. Run after the functional checks, in a fresh copy of the combat scene.
// The measured time includes the render thread and a GPU fence. It isn't headset frame time.
internal static class SnowscapeRenderChecks
{
    private const int Width = 1832, Height = 1920, Warmup = 6, Samples = 25, Batch = 3;
    private static readonly bool Night = Array.IndexOf(Environment.GetCommandLineArgs(), "-snowNight") >= 0;
    private static readonly string Folder = Night ? "Logs/SnowscapeBench/Night" : "Logs/SnowscapeBench";
    private static readonly string[] Profiles = { "Ultra", "PCVR", "PCVR", "Ultra", "PCVR", "Ultra", "Ultra", "PCVR" };
    private static readonly double[] durations = new double[Samples];
    private static readonly Vector3[] positions =
    {
        Vector3.zero, new(-7f, 3.7f, 75f), new(7f, 4.3f, 91f), new(-7.5f, 5.8f, 84.5f)
    };
    private static readonly Vector3[] targets =
    {
        Vector3.zero, new(-2f, 6f, 62f), new(-1f, 7f, 113f), new(4f, 8.6f, 122f)
    };
    private static int profile, view, iteration, readyFrame;
    private static Camera eye;
    private static RenderTexture color, resolved;
    private static Transform snow;
    private static int mask;

    internal static void Begin()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsAsyncGPUReadback ||
            UnityEngine.XR.XRSettings.isDeviceActive)
            throw new InvalidOperationException("Benchmark requires graphics, readback support and disconnected XR.");
        Directory.CreateDirectory(Folder);
        UnityEngine.Random.InitState(715);
        int index = Array.IndexOf(QualitySettings.names, Profiles[0]);
        if (index < 0) throw new InvalidOperationException("Missing Ultra profile.");
        QualitySettings.SetQualityLevel(index, true);
    }

    // This is the last phase of batch mode. Unity exits after the last measurement.
    internal static bool Tick()
    {
        if (readyFrame == 0)
        {
            var game = GameRoundManager.Instance;
            if (!game || !game.IsWaiting || !SnowMenu.Get().Ready) return false;
            if (Night)
            {
                UnityEngine.Object.FindObjectOfType<Snowscape.ValleyTime>().SetHour(22);
                // Include the lit village, a sky-heavy view and the live campfire.
                positions[1] = new Vector3(-69, 13, 100);
                targets[1] = new Vector3(-108, 23, 141);
                positions[2] = new Vector3(18, 7, 55);
                targets[2] = new Vector3(-4, 15, 75);
                positions[3] = new Vector3(56.05f, 4.78f, -113.82f);
                targets[3] = new Vector3(59.4f, 4.2f, -112.75f);
                Debug.Log("[Valley] Night benchmark at 22:00");
            }
            game.SkipIntro();
            readyFrame = Time.frameCount + 45;
            return false;
        }
        if (Time.frameCount < readyFrame || SnowMenu.BlocksGameplay) return false;

        if (!eye)
        {
            Time.timeScale = 0f;
            eye = Camera.main;
            eye.enabled = false;
            eye.fieldOfView = 90;
            foreach (var component in eye.GetComponents<MonoBehaviour>())
                if (component.GetType().Name == "TrackedPoseDriver") component.enabled = false;
            positions[0] = eye.transform.position;
            targets[0] = positions[0] + eye.transform.forward;
            mask = eye.cullingMask;
            snow = UnityEngine.Object.FindObjectOfType<Snowfall>().transform;
            color = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            resolved = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
            eye.targetTexture = color;
            eye.aspect = (float)Width / Height;
            StartProfile();
            return false;
        }

        if (iteration == 0)
        {
            eye.transform.SetPositionAndRotation(positions[view], Quaternion.LookRotation(targets[view] - positions[view]));
            eye.cullingMask = view == 0 ? mask : mask & ~(1 << 5);
            snow.position = positions[view];
            Canvas.ForceUpdateCanvases();
        }

        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < Batch; i++) eye.Render();
        Graphics.Blit(color, resolved);
        var read = AsyncGPUReadback.Request(resolved, 0, 0, 1, 0, 1, 0, 1);
        read.WaitForCompletion();
        if (read.hasError) throw new InvalidOperationException("Could not synchronize GPU.");
        if (iteration >= Warmup)
            durations[iteration - Warmup] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / Batch;
        if (iteration == 1 && profile <= 1) SaveView();
        if (++iteration < Warmup + Samples) return false;

        Array.Sort(durations);
        Debug.Log($"[Snowscape] BENCH {Profiles[profile]} {view} medianMs={durations[Samples / 2]:F3}");
        iteration = 0;
        if (++view < positions.Length) return false;
        view = 0;
        if (++profile < Profiles.Length)
        {
            StartProfile();
            return false;
        }
        eye.targetTexture = null;
        RenderTexture.ReleaseTemporary(color);
        RenderTexture.ReleaseTemporary(resolved);
        return true;
    }

    private static void StartProfile()
    {
        int index = Array.IndexOf(QualitySettings.names, Profiles[profile]);
        if (index < 0) throw new InvalidOperationException("Missing quality " + Profiles[profile]);
        QualitySettings.SetQualityLevel(index, true);
        if (QualitySettings.renderPipeline is not UniversalRenderPipelineAsset pipeline ||
            pipeline.msaaSampleCount != 4 || pipeline.renderScale != 1f)
            throw new InvalidOperationException("Use native scale and 4x MSAA on both profiles.");
        readyFrame = Time.frameCount + 4;
    }

    private static void SaveView()
    {
        var previous = RenderTexture.active;
        var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = resolved;
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            File.WriteAllBytes($"{Folder}/{Profiles[profile]}{view}.png", pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(pixels);
        }
    }
}
