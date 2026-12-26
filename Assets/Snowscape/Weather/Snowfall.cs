using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>发射区域跟随玩家平移。已发出的雪花留在世界坐标系中，不随头显旋转。</summary>
public sealed class Snowfall : MonoBehaviour
{
    private static Snowfall active;
    private Transform viewer;
    private ParticleSystem near, far, powder, tracks;
    private Mesh tread, contact;
    private Material flakeMaterial, dustMaterial;
    private float nextWind, density, cover;
    private readonly AudioSource[] impacts = new AudioSource[6];
    private int nextVoice;
    private readonly System.Random variation = new System.Random(312);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    private static void Install(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != "Assets/Scenes/SnowmanGame/1.unity" &&
            scene.path != "Assets/Scenes/SnowmanGame/主菜单.unity") return;
        if (active && active.gameObject.scene == scene) return;
        var go = new GameObject("雪境 · 飘雪与落雪");
        SceneManager.MoveGameObjectToScene(go, scene);
        active = go.AddComponent<Snowfall>();
    }

    private void Start()
    {
        DressLandscape();
        var material = Resources.Load<Material>("SnowscapeSnow");
        if (!material || !material.shader.isSupported || !Camera.main)
        {
            // 保留旧场景的降雪作为资源不可用时的回退。
            enabled = false;
            return;
        }
        viewer = Camera.main.transform;
        foreach (var original in FindObjectsOfType<ParticleSystem>(true))
        {
            if (original.gameObject.scene == gameObject.scene &&
                original.name.StartsWith("Snow - Medium - ExternalForces", System.StringComparison.Ordinal))
            {
                original.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                original.gameObject.SetActive(false);
            }
        }
        density = QualitySettings.GetQualityLevel() <= 1 ? 0.6f : 1f;
        flakeMaterial = new Material(material) { name = "雪晶 · 近景" };
        flakeMaterial.SetFloat("_Far", 8f);
        dustMaterial = new Material(material) { name = "雪粉 · 散射" };
        dustMaterial.SetFloat("_Powder", 1f);
        dustMaterial.SetFloat("_Near", 0.25f);
        transform.position = viewer.position;
        near = Layer("雪晶", flakeMaterial, 460, 11f, true);
        far = Layer("远雪", material, 900, 39f, false);
        powder = Create("撞击雪粉", dustMaterial, 224);
        var main = powder.main;
        main.gravityModifier = 0.55f;
        var shape = powder.shape;
        shape.enabled = false;
        var emission = powder.emission;
        emission.enabled = false;
        var size = powder.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        powder.Play();
        SetWind();
        Warm(near);
        Warm(far);
    }

    private void DressLandscape()
    {
        var surface = Resources.Load<Material>("AlpineGround");
        if (!surface || !surface.shader.isSupported) return;
        // The imported meshes share a palette with the buildings. Only change
        // these terrain renderers, preserving the source materials and colliders.
        foreach (var piece in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (piece.gameObject.scene != gameObject.scene || !piece.enabled) continue;
            string label = piece.name;
            int suffix = label.IndexOf(" (", System.StringComparison.Ordinal);
            if (suffix >= 0) label = label.Substring(0, suffix);
            switch (label)
            {
                case "SnowyCliff":
                case "SnowyHillFlat":
                case "SnowyRock1":
                case "IceFloeLow":
                case "DistantBackgroundMountains":
                case "CastleCliff":
                case "BigCliff":
                    piece.sharedMaterial = surface;
                    break;
            }
        }
    }

    private ParticleSystem Create(string title, Material material, int capacity)
    {
        var go = new GameObject(title);
        go.transform.SetParent(transform, false);
        go.layer = 2;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = capacity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.maxParticleSize = 0.045f;
        return ps;
    }

    private ParticleSystem Layer(string title, Material material, int capacity, float width, bool close)
    {
        var ps = Create(title, material, Mathf.CeilToInt(capacity * density));
        ps.transform.localPosition = Vector3.up * (close ? 4f : 6f);
        var main = ps.main;
        main.startLifetime = close ? new ParticleSystem.MinMaxCurve(6f, 8f) : new ParticleSystem.MinMaxCurve(7f, 10f);
        main.startSize = close ? new ParticleSystem.MinMaxCurve(0.027f, 0.066f) : new ParticleSystem.MinMaxCurve(0.05f, 0.115f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.74f, 0.86f, 1f, close ? 0.42f : 0.28f),
            new Color(1f, 0.99f, 0.93f, close ? 0.91f : 0.66f));
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width, close ? 2f : 5f, width);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = close ? new ParticleSystem.MinMaxCurve(-1.5f, -0.82f) :
            new ParticleSystem.MinMaxCurve(-1.95f, -1.12f);
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 1;
        sheet.numTilesY = 4;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        sheet.frameOverTime = 0f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.16f),
                    new GradientAlphaKey(0.92f, 0.73f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        if (close)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.frequency = 0.34f;
            noise.strength = 0.27f;
            noise.scrollSpeed = 0.18f;
        }
        return ps;
    }

    private static void Warm(ParticleSystem ps)
    {
        ps.Simulate(7f, false, true, false);
        ps.Play(false);
    }

    private void LateUpdate()
    {
        if (!viewer || Time.timeScale <= 0f) return;
        Vector3 delta = viewer.position - transform.position;
        transform.position = viewer.position;
        if (Time.time > nextWind) SetWind();
        if (delta.sqrMagnitude > 100f) { Warm(near); Warm(far); }
    }

    private void SetWind()
    {
        nextWind = Time.time + 0.4f;
        float gust = Mathf.PerlinNoise(Time.time * 0.062f, 1.8f);
        float x = (gust - 0.45f) * 1.65f;
        float z = Mathf.Sin(Time.time * 0.26f) * 0.27f;
        // 仅做一次遮蔽探测，无逐粒子物理碰撞开销。
        bool sheltered = Physics.Raycast(viewer.position, Vector3.up, 6.5f, 1 | (1 << 6), QueryTriggerInteraction.Ignore);
        cover = Mathf.MoveTowards(cover, sheltered ? 1f : 0f, 0.4f);
        float scale = density * Mathf.Lerp(0.62f, 1f, gust);
        Drift(near, x, z, scale * 62f * (1f - cover));
        Drift(far, x * 1.45f, z, scale * 105f * (1f - cover * 0.8f));
    }

    private static void Drift(ParticleSystem ps, float x, float z, float rate)
    {
        var velocity = ps.velocityOverLifetime;
        velocity.x = new ParticleSystem.MinMaxCurve(x - 0.18f, x + 0.18f);
        velocity.z = new ParticleSystem.MinMaxCurve(z - 0.15f, z + 0.15f);
        var emission = ps.emission;
        emission.rateOverTime = rate;
    }

    internal static bool ContactResources(out Mesh mesh, out Material material)
    {
        material = active ? active.dustMaterial : null;
        mesh = null;
        if (!material) return false;
        if (!active.contact)
        {
            var shade = new Color32(32, 60, 94, 128);
            active.contact = new Mesh
            {
                name = "雪人投影",
                vertices = new[] { new Vector3(-1,0,-1), new Vector3(-1,0,1),
                    new Vector3(1,0,1), new Vector3(1,0,-1) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                colors32 = new[] { shade, shade, shade, shade },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
        }
        mesh = active.contact;
        return true;
    }

    public static void Step(Vector3 point, Vector3 normal, Vector3 forward, bool left)
    {
        if (!active || !active.powder || normal.y < 0.7f ||
            (ExperimentVisualControl.Instance && !ExperimentVisualControl.Instance.ShouldShowVisuals())) return;
        if (!active.tracks) active.MakeTracks();
        var direction = Vector3.ProjectOnPlane(forward, normal);
        if (direction.sqrMagnitude < 0.001f) return;
        var facing = Quaternion.LookRotation(direction, normal) * Quaternion.Euler(0f, left ? -7f : 7f, 0f);
        active.tracks.Emit(new ParticleSystem.EmitParams
        {
            position = point + normal * 0.012f, rotation3D = facing.eulerAngles,
            velocity = Vector3.zero, startColor = Color.white, startSize = 1f, startLifetime = 18f
        }, 1);
    }

    private void MakeTracks()
    {
        tracks = Create("积雪脚印", dustMaterial, 28);
        var main = tracks.main;
        main.startRotation3D = true;
        var shape = tracks.shape;
        shape.enabled = false;
        var emission = tracks.emission;
        emission.enabled = false;
        var renderer = tracks.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.mesh = tread = SnowTracks.Build();
        var fade = tracks.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        tracks.Play();
    }

    public static void Impact(Vector3 point, Vector3 normal, bool burst)
    {
        if (!active || !active.powder || (ExperimentVisualControl.Instance &&
            !ExperimentVisualControl.Instance.ShouldShowVisuals())) return;
        var rng = active.variation;
        int count = burst ? 22 : 12;
        for (int i = 0; i < count; i++)
        {
            var offset = new Vector3((float)rng.NextDouble() - 0.5f,
                (float)rng.NextDouble() - 0.2f, (float)rng.NextDouble() - 0.5f);
            var particle = new ParticleSystem.EmitParams
            {
                position = point + normal * 0.035f,
                velocity = normal * 0.8f + offset * (burst ? 4.3f : 2.4f),
                startLifetime = 0.24f + (float)rng.NextDouble() * 0.37f,
                startSize = i % 4 == 0 ? 0.24f : 0.075f,
                startColor = burst && i % 3 == 0 ? new Color(0.33f, 0.84f, 1f, 0.85f) : Color.white
            };
            active.powder.Emit(particle, 1);
        }
    }

    public static void PlayImpact(AudioClip clip, Vector3 point, float volume)
    {
        if (!active) { AudioSource.PlayClipAtPoint(clip, point, volume); return; }
        int slot = active.nextVoice++ % active.impacts.Length;
        var source = active.impacts[slot];
        if (!source)
        {
            source = active.impacts[slot] = new GameObject("雪击声").AddComponent<AudioSource>();
            SceneManager.MoveGameObjectToScene(source.gameObject, active.gameObject.scene);
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = 22f;
        }
        source.transform.position = point;
        source.pitch = 0.96f + 0.08f * (float)active.variation.NextDouble();
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.Play();
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
        if (contact) Destroy(contact);
        if (tread) Destroy(tread);
        if (flakeMaterial) Destroy(flakeMaterial);
        if (dustMaterial) Destroy(dustMaterial);
        foreach (var source in impacts) if (source) Destroy(source.gameObject);
    }
}
