using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

/// <summary>SnowscapeChecks.Play runs only in batch mode. Do not pass -quit: the editor exits after the last check.</summary>
[InitializeOnLoad]
public static class SnowscapeChecks
{
    private const string Active = "Snowscape.BatchPlay";
    private const string Main = "Assets/Scenes/SnowmanGame/主菜单.unity";
    private const string Game = "Assets/Scenes/SnowmanGame/1.unity";
    private static double deadline;
    private static int step, frame, firstManager;
    private static bool rerolled;
    private static int waitingForRig;
    private static string firstError;
    private static int expectedKills;
    private static float shotStarted;
    private static PlayerHealth shotTarget;
    private static AdvancedEnemyAI attacker;
    private static bool warned, checkingRays, exploring;

    static SnowscapeChecks()
    {
        if (Application.isBatchMode && SessionState.GetBool(Active, false)) Attach();
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    [MenuItem("Tools/Snowscape/Validate assets and game rules")]
    public static void Validate()
    {
        var paths = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Require(paths.Contains(Main) && paths.Contains(Game), "Both game scenes must be enabled.");
        var meshes = Resources.LoadAll<Mesh>("Snowscape/Frostfolk");
        var bindings = Resources.Load<TextAsset>("Snowscape/Frostfolk");
        var joints = bindings ? bindings.text.Split('\n') : Array.Empty<string>();
        Require(joints.Contains("joint11") && joints.Contains("joint15"), "Missing arm joints.");
        Require(meshes.Length == 10 && meshes.Any(m => m.name == "Snowball"), $"Mesh count: {meshes.Length}");
        foreach (var mesh in meshes)
        {
            Require(mesh.vertexCount > 10 && mesh.bounds.size.sqrMagnitude > 0f, mesh.name);
            Require(mesh.name == "Snowball" || mesh.bindposeCount == joints.Length,
                "Invalid bind poses on " + mesh.name);
        }
        var snow = Resources.Load<Material>("SnowscapeSnow");
        Require(snow && snow.shader && snow.GetTexture("_BaseMap") && !ShaderUtil.ShaderHasError(snow.shader),
            "Snowfall material, shader or atlas is missing.");
        var terrain = Resources.Load<Material>("AlpineGround");
        Require(terrain && terrain.shader && !ShaderUtil.ShaderHasError(terrain.shader) &&
                terrain.GetTexture("_Snow") && terrain.GetTexture("_Cliff") && terrain.GetTexture("_Drift") &&
                terrain.GetTexture("_Strata"),
                "Terrain material, shader or maps missing.");
        var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Snowscape/Weather/WinterSky.mat");
        Require(sky && sky.GetTexture("_Tex") && !ShaderUtil.ShaderHasError(sky.shader), "Sky or panorama missing.");
        var surface = Resources.Load<Material>("Snowscape/FrostfolkSurface");
        Require(surface && surface.GetTexture("_BaseMap") && surface.GetTexture("_BumpMap"), "Snowman maps missing.");
        var storm = Resources.Load<Material>("Snowscape/StormSurface");
        Require(storm && storm.GetTexture("_BaseMap") && storm.GetTexture("_BumpMap") &&
                storm.GetTexture("_DetailAlbedoMap"), "Storm snowman maps missing.");
        var firs = Resources.LoadAll<Mesh>("Snowscape/AlpineFir");
        Require(firs.Length == 21 && firs.All(m => m.vertexCount > 10) && Resources.Load<Material>("Snowscape/FirSurface"),
            "Missing pine mesh or material.");
        Require(Resources.LoadAll<Material>("Snowscape/AlpineFir").Any(m => m.name == "FirSprays" &&
                m.GetTexture("_BaseMap")), "Missing fir needles.");
        var cabins = Resources.LoadAll<Mesh>("Snowscape/Lodge");
        Require(cabins.Length == 8 && cabins.All(m => m.vertexCount > 20) &&
                Resources.LoadAll<Material>("Snowscape/Lodge").Any(m => m.shader && !ShaderUtil.ShaderHasError(m.shader)),
                "Missing house models or surface.");
        CheckWorkshop();
        CheckValley();
        var ridges = Resources.LoadAll<Mesh>("Ridge");
        Require(ridges.Length == 17 && ridges.All(m => m.vertexCount > 10 &&
                m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)), "Incomplete terrain relief.");
        StormRigChecks.CompareAttack();

        for (int seed = 0; seed < 128; ++seed)
        {
            var deck = new UpgradeDeck(seed);
            var replay = new UpgradeDeck(seed);
            for (int i = 0; i < 64; ++i)
            {
                var draw = deck.Draw(_ => true);
                var repeated = replay.Draw(_ => true);
                Require(draw.Count == 3 && draw.Select(c => c.Id).Distinct().Count() == 3, "Duplicate or missing cards.");
                Require(draw.All(c => c.Level <= c.MaxLevel), "Card above maximum level.");
                Require(draw.Select(c => c.Id).SequenceEqual(repeated.Select(c => c.Id)), "Seed replay differs.");
                Require(deck.Level("SWORD") > 0 || draw.All(c => c.Id != "RIPOSTE"), "Sword prerequisite missing.");
                var upgraded = draw[i % draw.Count];
                deck.Record(upgraded);
                replay.Record(upgraded);
            }
            var fresh = new UpgradeDeck(seed);
            var before = fresh.Draw(_ => true);
            Require(!fresh.Draw(_ => true, before).Any(c => before.Any(b => b.Id == c.Id)), "Reroll repeated a card.");
        }
        var hp = new Health(100f);
        int deaths = 0;
        hp.OnDeath += () => deaths++;
        hp.TakeDamage(-5f);
        hp.TakeDamage(float.NaN);
        hp.IncreaseMaxHealth(20f);
        Require(hp.GetCurrentHealth() == 120f && hp.GetHealthPercentage() == 1f, "Health cap mismatch.");
        hp.TakeDamage(120f);
        hp.TakeDamage(20f);
        hp.Heal(20f);
        Require(hp.IsDead() && deaths == 1, "Terminal health or death notification failed.");
        Debug.Log("[Snowscape] PASS assets, 8192 drafts, rerolls, health and death");
    }

    public static void Play()
    {
        Require(Application.isBatchMode, "Use batch mode for scene tests.");
        Validate();
        EditorSceneManager.OpenScene(Main);
        SessionState.SetBool(Active, true);
        Attach();
    }

    private static void Attach()
    {
        // Plug-ins can request an assembly reload on startup. Re-schedule from
        // the new domain until the editor actually begins entering play mode.
        double startAt = EditorApplication.timeSinceStartup + 4.0;
        void StartPlay()
        {
            if (EditorApplication.timeSinceStartup < startAt || EditorApplication.isUpdating) return;
            EditorApplication.update -= StartPlay;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.EnterPlaymode();
        }
        EditorApplication.update += StartPlay;
        deadline = EditorApplication.timeSinceStartup + 480;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Application.logMessageReceived -= RecordError;
        Application.logMessageReceived += RecordError;
        Debug.Log("[Snowscape] play checks attached");
    }

    private static void RecordError(string message, string trace, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Assert)
            firstError ??= message + "\n" + trace;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException($"Play step {step} timed out");
            if (EditorApplication.isPaused && EditorApplication.isPlaying)
            {
                Require(firstError == null, firstError);
                EditorApplication.isPaused = false;
            }
            EditorApplication.QueuePlayerLoopUpdate();
            if (!EditorApplication.isPlaying || !Application.isPlaying || Time.frameCount <= frame) return;
            frame = Time.frameCount;
            if (frame == 1) Debug.Log("[Snowscape] player loop started");
            if (frame < 5) Application.runInBackground = true;
            RunStep();
        }
        catch (Exception e)
        {
            Debug.LogError($"[Snowscape] FAIL at step {step}: {e}");
            Finish(1);
        }
    }

    private static void Advance()
    {
        Debug.Log($"[Snowscape] completed step {step}, frame {frame}");
        step++;
        frame += 2;
    }

    private static void RunStep()
    {
        var game = GameRoundManager.Instance;
        switch (step)
        {
            case 0:
                if (frame < 5 || !GameSettings.Instance) return;
                var menu = Object.FindObjectOfType<MainMenuController>(true);
                if (!checkingRays)
                {
                    if (!SnowMenu.Get().Ready) return;
                    Require(menu && SnowMenu.Get().Page == SnowMenu.Screen.Home, "Home menu did not start.");
                    Require(SnowMenu.Get().GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)
                        .SequenceEqual(new[] { "雪 境 奇 遇", "开始冒险", "退出游戏" }), "Unexpected home menu text.");
                    Require(GameObject.Find("baofengxueren/Frostfolk/Body0"), "Menu snowman did not bind.");
                    var clips = Resources.Load<SnowMenuSounds>("SnowMenuSounds");
                    Require(clips && clips.hover && clips.click, "Missing XR button sounds.");
                    CheckLandscape();
                    Capture("home");
                    checkingRays = true;
                }
                if (!SnowscapeRayChecks.Tick()) return;
                Require(SnowMenu.Get().Page == SnowMenu.Screen.Difficulty, "Difficulty menu did not open.");
                var anchor = Camera.main.transform.InverseTransformPoint(SnowMenu.Get().transform.position);
                Require(anchor.z > 0f && Mathf.Abs(anchor.y / anchor.z) < .2f, "Panel drifted outside the eye line.");
                Require(SnowMenu.Get().GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)
                    .SequenceEqual(new[] { "选择难度", "简单", "普通", "困难", "无尽挑战", "返回" }),
                    "Expected difficulty title, four modes and a back button.");
                Capture("difficulty");
                menu.SelectDifficultyAndStart((int)DifficultyLevel.Normal);
                Advance();
                break;
            case 1:
                if (!game || SceneManager.GetActiveScene().path != Game || !game.IsWaiting || !SnowMenu.Get().Ready) return;
                Require(game.spawner && game.upgradeUI && game.gameInfoUI && PlayerUpgradeHandler.Instance,
                    "Missing scene references");
                Require(game.Difficulty == DifficultyLevel.Normal && SnowMenu.Get().Page == SnowMenu.Screen.Guide,
                    "Intro or difficulty did not survive load.");
                var weather = Object.FindObjectOfType<Snowfall>();
                Require(weather, "No snow controller in the game scene.");
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    Require(weather.GetComponentsInChildren<ParticleSystem>().Length == 3, "Missing weather layers.");
                CheckLandscape();
                firstManager = game.GetInstanceID();
                Capture("guide");
                expectedKills = GameSettings.Instance.normalRounds.Sum(w => w.enemyCount);
                game.SkipIntro();
                Require(game.IsFighting && game.currentRoundIndex == 0 && !game.startWall.activeSelf, "Intro did not end.");
                Require(game.RerollsRemaining == 1, "Initial reroll missing.");
                for (int i = 0; i < 4; ++i) game.OnCrystalCollected();
                Require(game.RerollsRemaining == 2, "Crystal award missing.");
                Advance();
                break;
            case 2:
                if (exploring)
                {
                    if (!SnowscapeExitChecks.Tick()) return;
                    SnowMenu.Get().Load("1");
                    Advance();
                    return;
                }
                Require(game && !game.SpawnFailed, "No valid spawn points in the live scene.");
                if (SnowMenu.Get().Page == SnowMenu.Screen.None && SnowMenu.BlocksGameplay) return;
                if (game.IsChoosingUpgrade)
                {
                    if (!SnowMenu.Get().Ready) return;
                    Require(game.Choices.Count == 3 && Time.timeScale == 0f, "Choices or pause failed.");
                    if (!rerolled)
                    {
                        Capture("upgrade");
                        int left = game.RerollsRemaining;
                        Require(game.TryReroll() && !game.TryReroll() && game.RerollsRemaining == left - 1, "Reroll is not atomic.");
                        rerolled = true;
                        game.upgradeUI.ShowUpgradePanel();
                        return;
                    }
                    Require(game.TryChooseUpgrade(0) && !game.TryChooseUpgrade(0) && game.IsFighting &&
                        Time.timeScale == 0f && SnowMenu.BlocksGameplay, "Upgrade exit did not lock input until fade-out.");
                    return;
                }
                if (game.HasEnded)
                {
                    Require(game.isGameComplete && game.TotalKills == expectedKills, "Victory or score incorrect.");
                    if (!SnowMenu.Get().Ready) return;
                    Require(SnowMenu.Get().Page == SnowMenu.Screen.Result && Time.timeScale == 0f, "No victory menu.");
                    Capture("victory");
                    SnowMenu.Get().Close();
                    exploring = true;
                    return;
                }
                Require(Time.timeScale > 0f, "Combat stayed paused after menu exit.");
                var enemy = game.spawner.GetNearestEnemy(Camera.main.transform.position);
                if (!enemy) return;
                var rig = enemy.Find("Frostfolk");
                // EditorApplication.update can fall between Instantiate and the first Start.
                if (!rig && waitingForRig != enemy.GetInstanceID())
                {
                    waitingForRig = enemy.GetInstanceID();
                    frame += 2;
                    return;
                }
                Require(rig && rig.GetComponent<LODGroup>().lodCount == 3, "No model on active enemy.");
                if (game.TotalKills == 0 && !shotTarget)
                {
                    // XRInputModalityManager disables the controller hierarchy when no hand is tracked.
                    var thrower = Object.FindObjectOfType<SnowballThrower>(true);
                    Require(thrower && thrower.snowballPrefab && thrower.gripAction && thrower.gripAction.action != null &&
                        thrower.gripAction.action.bindings.Count > 0,
                        "Missing thrower, prefab or grip action on the right controller.");
                    Debug.Log($"[Snowscape] controller {thrower.name}, active = {thrower.isActiveAndEnabled}");
                    var shot = Object.Instantiate(thrower.snowballPrefab);
                    Require(shot.GetComponent<MeshFilter>().sharedMesh.name == "Snowball", "Snowball mesh missing.");
                    var impact = shot.GetComponent<SnowballCollision>();
                    impact.LaunchEnemy(10f);
                    Require(impact.Parry() && !impact.Parry(), "Parry triggered twice.");
                    Debug.Log($"[Snowscape] enemy at {enemy.position}, camera at {Camera.main.transform.position}");
                    Capture("snowman", enemy);
                    shotTarget = Object.FindObjectOfType<PlayerHealth>();
                    attacker = enemy.GetComponent<AdvancedEnemyAI>();
                    Require(shotTarget && attacker && Object.FindObjectOfType<FixedHealthUI>() && Object.FindObjectOfType<HealthUI>(),
                        "Missing player, enemy or original health bars.");
                    PlaceAttacker(enemy);
                    shotStarted = Time.time;
                    return;
                }
                if (game.TotalKills == 0)
                {
                    if (!warned && attacker && attacker.IsCharging)
                    {
                        warned = true;
                        Debug.Log("[Snowscape] AI wind-up started");
                    }
                    if (shotTarget.CurrentHealth == shotTarget.MaxHealth)
                    {
                        Require(Time.time - shotStarted < 10f, $"No projectile hit. Warning = {warned}, attacker = {enemy.position}");
                        return;
                    }
                    Require(warned, "Enemy hit without winding up.");
                    Debug.Log($"[Snowscape] PASS enemy aim and projectile impact, remaining HP {shotTarget.CurrentHealth}");
                    TestGrip(Object.FindObjectOfType<SnowballThrower>(true));
                }
                if (game.TotalKills == 2) Capture("hud");
                if (game.TotalKills == expectedKills - 1 && !SnowscapeExitChecks.Tick()) return;
                int before = game.TotalKills;
                var health = enemy.GetComponent<SnowmanHealth>();
                health.TakeDamage(1000f);
                health.TakeDamage(1000f);
                Require(game.TotalKills == before + 1, "Repeated death miscounted.");
                break;
            case 3:
                if (!game || game.GetInstanceID() == firstManager) return;
                Require(game.TotalKills == 0 && game.currentRoundIndex == -1 && game.IsWaiting && !game.HasEnded &&
                    Object.FindObjectsOfType<ExperimentVisualControl>().Length == 1, "Run state leaked across reload.");
                game.SkipIntro();
                var hero = Object.FindObjectOfType<PlayerHealth>();
                hero.SetShield(game, true, null);
                hero.SetShield(game.spawner, true, null);
                hero.SetShield(game, false, null);
                hero.TakeDamage(1000f);
                Require(hero.CurrentHealth == 100f && hero.IsProtected, "Overlapping shields failed.");
                hero.SetShield(game.spawner, false, null);
                hero.TakeDamage(1000f);
                Require(hero.IsDead && game.HasEnded && !game.isGameComplete && !game.SpawnFailed, "Defeat did not terminate.");
                Require(SnowMenu.Get().Page == SnowMenu.Screen.Result, "Missing defeat menu.");
                SnowMenu.Get().Load("主菜单");
                Advance();
                break;
            case 4:
                if (SceneManager.GetActiveScene().path != Main || !SnowMenu.Get().Ready) return;
                Require(!game && Time.timeScale == 1f && SnowMenu.Get().Page == SnowMenu.Screen.Home,
                    "Return to menu did not reset the game.");
                Require(firstError == null, firstError);
                Debug.Log("[Snowscape] PASS menu, intro, physical spawns, model, parry, upgrades, victory, reload, defeat and return");
                Advance();
                break;
            case 5:
                if (Environment.GetCommandLineArgs().Contains("-snowModes") && !SnowscapeModeChecks.Tick()) return;
                Require(firstError == null, firstError);
                if (Environment.GetCommandLineArgs().Contains("-snowBenchmark"))
                {
                    SnowscapeRenderChecks.Begin();
                    Object.FindObjectOfType<MainMenuController>(true).SelectDifficultyAndStart((int)DifficultyLevel.Normal);
                    Advance();
                    return;
                }
                Finish(0);
                break;
            case 6:
                if (!SnowscapeRenderChecks.Tick()) return;
                Require(firstError == null, firstError);
                Finish(0);
                break;
        }
    }

    private static readonly string[] DetailedProps = { "SnowyWell", "SnowyBarrel1", "SnowyBarrels3" };

    private static void CheckWorkshop()
    {
        const string library = "Snowscape/Workshop";
        var material = Resources.LoadAll<Material>(library).Single();
        Require(material.shader && !ShaderUtil.ShaderHasError(material.shader) && material.enableInstancing &&
                material.GetTexture("_Surfaces") is Texture2DArray maps && maps.depth == 7 && maps.mipmapCount > 1,
                "Incomplete workshop surface array.");
        var meshes = Resources.LoadAll<Mesh>(library).ToDictionary(x => x.name);
        var sources = File.ReadAllLines(AssetDatabase.GetAssetPath(material))
            .Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
        Require(sources.Length >= 19 && meshes.Count == 2 * sources.Length + DetailedProps.Length,
                "Missing workshop variants.");
        foreach (string source in sources)
        {
            string key = Path.GetFileName(source.Trim());
            var close = meshes[key + "_0"];
            var far = meshes[key + "_1"];
            var original = AssetDatabase.LoadAllAssetsAtPath("Assets/场景文件/Lowpoly Style/Shared FBX Meshes/" +
                source.Trim() + ".fbx").OfType<Mesh>().OrderByDescending(m => m.vertexCount).First();
            var levels = new[] { close, far };
            if (DetailedProps.Contains(key))
            {
                var detail = meshes[key + "_Detail"];
                var finishes = detail.colors32.Select(c => c.a).Distinct().ToArray();
                Require(new byte[] { 0, 1, 3 }.All(id => finishes.Contains(id)) &&
                        finishes.All(id => id <= 11) && (key != "SnowyWell" || finishes.Contains((byte)9)),
                        "Lost Blender surface IDs on " + key);
                Require(detail.GetIndexCount(0) > close.GetIndexCount(0) &&
                        detail.GetIndexCount(0) <= 3 * (key == "SnowyBarrel1" ? 5600 : 15000) &&
                        detail.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0),
                        "Check detail budget or UVs on " + key);
                levels = new[] { detail, close, far };
                Debug.Log($"[Workshop] {key} triangles {detail.GetIndexCount(0)/3}, {close.GetIndexCount(0)/3}, {far.GetIndexCount(0)/3}.");
            }
            foreach (var mesh in levels)
            {
                Require(mesh.vertexCount > 10 && mesh.subMeshCount == 1 &&
                        mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
                        mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                        mesh.normals.All(n => n.sqrMagnitude > .98f && n.sqrMagnitude < 1.02f),
                        "Incomplete prop data on " + mesh.name);
                var reference = original.bounds;
                float tolerance = .11f * reference.size.magnitude;
                Require((mesh.bounds.min-reference.min).magnitude < tolerance &&
                        (mesh.bounds.max-reference.max).magnitude < tolerance, "Prop pivot/scale changed on " + mesh.name);
            }
            Require(far.GetIndexCount(0) < close.GetIndexCount(0), "Invalid LOD on " + key);
        }
        Debug.Log($"[Workshop] PASS {sources.Length} variants, {meshes.Count} meshes, one shared surface.");
    }

    private static void CheckValley()
    {
        var library = new[] { "Ridge", "Snowscape/AlpineFir", "Snowscape/Lodge", "Snowscape/Workshop", "Snowscape/Valley" }
            .SelectMany(path => Resources.LoadAll<Mesh>(path)).ToDictionary(m => m.name);
        int count = 0;
        foreach (string family in new[] { "Forest", "Lodges", "Market", "Terrain", "Landmarks" })
        {
            var path = "Assets/Snowscape/Valley/Editor/Models/" + family + ".fbx";
            var objects = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
            Require(objects.Length > 0, "Missing Blender file " + path);
            foreach (var source in objects)
            {
                Require(source.name.StartsWith("V_", StringComparison.Ordinal), "Unexpected mesh in " + path);
                string key = source.name.Substring(2);
                Require(library.TryGetValue(key, out var mesh) && mesh.vertexCount == source.vertexCount &&
                    mesh.bounds == source.bounds && mesh.subMeshCount == source.subMeshCount &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color), "Stale or incomplete mesh " + key);
                for (int s = 0; s < mesh.subMeshCount; s++)
                    Require(mesh.GetIndexCount(s) > 0 && mesh.GetIndexCount(s) == source.GetIndexCount(s),
                        "Empty or reordered material slot on " + key);
                count++;
            }
        }
        var chest = library["TreasureChest"];
        var weights = chest.boneWeights;
        Require(chest.subMeshCount == 1 && chest.bindposes.Length == 2 &&
                weights.Length == chest.vertexCount && weights.All(w => w.weight0 == 1f) &&
                weights.Any(w => w.boneIndex0 == 0) && weights.Any(w => w.boneIndex0 == 1),
                "Unbound chest lid or box.");
        Require(count == 54 && library["Igloo"].subMeshCount == 3 &&
            library["PineTree04b_LOD0"].subMeshCount == 3 && library["TreasureCoins"].subMeshCount == 2,
            "Incomplete valley libraries or lost material slots.");
        var fire = Resources.Load<Material>("Snowscape/Hearth");
        Require(fire && !ShaderUtil.ShaderHasError(fire.shader), "Missing hearth shader.");
        var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Snowscape/Weather/WinterSky.mat");
        Require(sky && !ShaderUtil.ShaderHasError(sky.shader) && sky.GetTexture("_Polar") is Texture2D lut &&
            lut.width == 3072 && lut.mipmapCount > 1 && lut.wrapModeU == TextureWrapMode.Repeat &&
            lut.wrapModeV == TextureWrapMode.Clamp && Resources.Load<Material>("AlpineGround").GetTexture("_Porches"),
            "Missing sky or lamp irradiance map.");
        Debug.Log($"[Valley] PASS {count} Blender models and sky textures");
    }

    private static void CheckTime(bool game)
    {
        var clock = Object.FindObjectOfType<Snowscape.ValleyTime>();
        Require(clock && clock.isActiveAndEnabled && Mathf.Approximately(clock.hour, 12) && !clock.cycle,
            "Unexpected starting hour or missing scene clock.");
        Color noon = RenderSettings.fogColor;
        clock.SetHour(17.25f);
        Require(Shader.GetGlobalVector("_ValleySun").w > .9f && RenderSettings.fogColor.g < noon.g,
            "Sunset did not affect the light and fog.");
        clock.SetHour(-2f);
        Require(Mathf.Approximately(clock.hour, 22) && Shader.GetGlobalFloat("_ValleyNight") > .99f &&
            Shader.GetGlobalVector("_ValleyMoon").w > 0 && RenderSettings.fogColor.b < noon.b * .5f,
            "Night lighting or hour wrapping failed.");
        clock.SetHour(36f);
        Require(Shader.GetGlobalFloat("_ValleyNight") == 0 && RenderSettings.fogColor == noon, "Failed to restore noon.");
        if (game)
        {
            var live = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var chest = Object.FindObjectsOfType<SkinnedMeshRenderer>().Single(r => r.name == "TreasureChest");
            Require(chest.sharedMesh == Resources.LoadAll<Mesh>("Snowscape/Valley").Single(m => m.name == "TreasureChest") &&
                chest.bones[0].name == "Bone001" && chest.bones[1].name == "Bone002", "Chest animation binding failed.");
            foreach (var mesh in Resources.LoadAll<Mesh>("Snowscape/Valley").Where(m => m.name != "TreasureChest"))
                Require(live.Any(f => f.sharedMesh == mesh && f.TryGetComponent<MeshRenderer>(out var r) &&
                    r.sharedMaterials.Length == mesh.subMeshCount && r.sharedMaterials.All(m => m)),
                    "Missing live mesh or material binding on " + mesh.name);
        }
        Debug.Log("[Valley] PASS sunset, midnight wrapping, aurora and noon restoration");
    }

    private static void CheckLandscape()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var scene = SceneManager.GetActiveScene();
        CheckTime(scene.path == Game);
        var shaders = new System.Collections.Generic.HashSet<string>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0,
                    $"Missing script on {node.name} in {scene.name}.");
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                // GetComponentsInChildren also returns renderers on an inactive root itself.
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                foreach (var m in renderer.sharedMaterials)
                {
                    Require(m && m.shader && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader",
                        $"Invalid material on {renderer.name} in {scene.name}.");
                    shaders.Add(m.shader.name);
                }
            }
        }
        Debug.Log($"[Snowscape] {scene.name} active renderer shaders: {string.Join(", ", shaders)}");
        if (scene.path == Game)
        {
            var props = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LODGroup>(true))
                .Where(g => g.name == "Winter Props").ToArray();
            Require(props.Length > 0 && props.All(g => g.lodCount is 2 or 3 &&
                    g.transform.parent.GetComponent<MeshRenderer>() is { enabled: false } &&
                    g.GetLODs().All(l => l.renderers.Length == 1 && l.renderers[0].sharedMaterial)),
                    "Missing or duplicate workshop renderers.");
            foreach (string key in DetailedProps)
            {
                var instances = props.Where(g => g.transform.Find(key + "_0")).ToArray();
                Require(instances.Length > 0 && instances.All(g => g.GetLODs()
                        .Select(l => l.renderers[0].name).SequenceEqual(new[] { key + "_Detail", key + "_0", key + "_1" })),
                        "Wrong near to far mesh order on " + key);
            }
            foreach (string key in new[] { "SnowyBarrel1", "SnowyBarrels3", "Cart", "SnowyCart", "SnowyWell",
                                            "MarketStand", "SnowyMarketStand", "SnowySignpost", "SnowyPier", "SnowyTent", "CampFireWinter" })
                Require(props.Any(g => g.transform.Find(key + "_0")), "No installed model for " + key);
            Debug.Log($"[Workshop] PASS {props.Length} installed props.");
        }
        if (shaders.Contains("Custom/WaterFall"))
            Require(Camera.main.GetUniversalAdditionalCameraData().requiresDepthTexture,
                "An active waterfall needs depth for edge foam.");
        foreach (string name in new[] { "Alpine rock", "Winter Lodge", "Alpine Fir" })
        {
            var root = GameObject.Find(name);
            Require(root && root.transform.parent.GetComponent<MeshRenderer>() is { enabled: false } &&
                    root.GetComponentInChildren<MeshFilter>().sharedMesh, $"No live replacement for {name}.");
        }
    }

    // The editor is unfocused in batch mode. Exercise the same grab and release methods
    // as the grip callbacks with the real prefab, without depending on a hardware event.
    private static void TestGrip(SnowballThrower source)
    {
        var hand = new GameObject("Test hand");
        hand.SetActive(false);
        hand.transform.position = Camera.main.transform.position + Camera.main.transform.forward * .6f;
        var grip = hand.AddComponent<SnowballThrower>();
        grip.snowballPrefab = source.snowballPrefab;
        try
        {
            hand.SetActive(true);
            var direct = hand.GetComponent<XRDirectInteractor>();
            Require(direct && direct.interactionManager && direct.isActiveAndEnabled && !SnowMenu.BlocksGameplay,
                $"No active hand/manager or menu blocking input ({SnowMenu.Get().Page}).");
            grip.BeginGrab();
            grip.BeginGrab();
            Require(direct.hasSelection && direct.interactablesSelected.Count == 1, "The grip did not select one ball.");
            var ball = direct.interactablesSelected[0].transform.GetComponent<Rigidbody>();
            Require(ball && !ball.detectCollisions, "Held ball can hit the player.");
            grip.Release();
            Require(!direct.hasSelection && !direct.isPerformingManualInteraction && ball && ball.detectCollisions &&
                !ball.isKinematic && !ball.useGravity, "Ball did not transition from hand to free flight.");
            ball.GetComponent<SnowballCollision>().Despawn();
            Debug.Log("[Snowscape] PASS XR manual selection, duplicate grip and release");
        }
        finally
        {
            hand.SetActive(false);
            Object.Destroy(hand);
        }
    }

    // Move only the first live spawn to clear ground in front of a stationary test player.
    // Perception, attack timing, projectile physics and damage all use normal runtime logic.
    private static void PlaceAttacker(Transform enemy)
    {
        var view = Camera.main.transform;
        var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
        var body = enemy.GetComponent<Rigidbody>();
        var ai = enemy.GetComponent<AdvancedEnemyAI>();
        int solids = 1 | (1 << 6);
        foreach (float yaw in new[] { 0f, -21f, 21f, -36f, 36f })
        {
            var dir = Quaternion.AngleAxis(yaw, Vector3.up) * forward;
            var from = view.position + dir * Mathf.Clamp(ai.attackRange * .72f, 3.9f, 5.4f);
            if (!Physics.Raycast(from, Vector3.down, out var ground, 3f, solids, QueryTriggerInteraction.Ignore) ||
                ground.normal.y < .85f || ground.distance < 1.1f || ground.collider.CompareTag("water")) continue;
            var point = ground.point + Vector3.up * .08f;
            if (Physics.Linecast(point + Vector3.up * 1.5f, view.position, solids, QueryTriggerInteraction.Ignore)) continue;
            body.velocity = Vector3.zero;
            body.position = point;
            body.rotation = Quaternion.LookRotation(-dir);
            Debug.Log($"[Snowscape] attack from {point}, range {ai.attackRange}, floor {ground.transform.name}");
            return;
        }
        throw new InvalidOperationException("No clear test firing position.");
    }

    private static void Capture(string label, Transform enemy = null)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
            !Environment.GetCommandLineArgs().Contains("-snowCapture")) return;
        var eye = Camera.main;
        var previous = RenderTexture.active;
        var previousTarget = eye.targetTexture;
        var position = eye.transform.position;
        var rotation = eye.transform.rotation;
        int mask = eye.cullingMask;
        float fov = eye.fieldOfView;
        var rt = RenderTexture.GetTemporary(1440, 900, 24);
        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            if (enemy)
            {
                var center = enemy.position + Vector3.up * 1.6f;
                eye.transform.position = center + enemy.forward * 5f + enemy.right * 1.25f;
                eye.transform.LookAt(center);
                eye.cullingMask &= ~(1 << 5);
            }
            eye.fieldOfView = label == "hud" ? 78f : 55f;
            eye.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            eye.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            System.IO.File.WriteAllBytes($"Logs/Snowscape-{label}.png", texture.EncodeToPNG());
        }
        finally
        {
            eye.transform.SetPositionAndRotation(position, rotation);
            eye.fieldOfView = fov;
            eye.cullingMask = mask;
            eye.targetTexture = previousTarget;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(texture);
        }
    }

    private static void Finish(int code)
    {
        SnowscapeRayChecks.Reset();
        SessionState.EraseBool(Active);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= RecordError;
        EditorApplication.Exit(code);
    }
}
