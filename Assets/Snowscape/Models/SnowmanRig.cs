using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowscape.Models
{
    /// <summary>Replace only the storm snowman's renderers. The scene owns its entire skeleton.</summary>
    public static class SnowmanRig
    {
        private const string ModelName = "Frostfolk";
        private const string ModelPath = "Snowscape/Frostfolk";
        private const string Menu = "Assets/Scenes/SnowmanGame/主菜单.unity";
        private static readonly Dictionary<string, Mesh> Parts = new Dictionary<string, Mesh>();
        private static Material snow, costume;
        private static string[] boneNames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            Parts.Clear();
            snow = costume = null;
            boneNames = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/SnowmanGame/1.unity" && scene.path != Menu) return;
            LoadParts();
            // The menu's actor uses the original disabled EnemyAI and a live Animator.
            foreach (var actor in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (actor.gameObject.scene == scene && !actor.GetComponent<AdvancedEnemyAI>()) Apply(actor.gameObject);
        }

        private static void LoadParts()
        {
            if (snow && costume && Parts.TryGetValue("Body0", out var body) && body) return;
            Parts.Clear();
            foreach (var mesh in Resources.LoadAll<Mesh>(ModelPath)) Parts[mesh.name] = mesh;
            var bindings = Resources.Load<TextAsset>(ModelPath);
            boneNames = bindings ? bindings.text.Split('\n') : null;
            snow = Resources.Load<Material>("Snowscape/FrostfolkSurface");
            costume = Resources.Load<Material>("Snowscape/StormSurface");
        }

        public static void ApplySnowball(GameObject projectile)
        {
            if (!projectile || !projectile.TryGetComponent(out MeshFilter filter) ||
                !projectile.TryGetComponent(out MeshRenderer renderer)) return;
            LoadParts();
            if (!snow || !Parts.TryGetValue("Snowball", out var ball)) return;
            filter.sharedMesh = ball;
            renderer.sharedMaterial = snow;
        }

        public static void Apply(GameObject actor)
        {
            if (!actor || actor.transform.Find(ModelName)) return;
            var group = actor.transform.Find("group1");
            if (!group || !actor.transform.Find("joint17")) return;
            LoadParts();
            if (!costume || boneNames == null || Parts.Count != 10) return;

            // Several bind matrices can refer to the same transform. Keep every entry.
            var nodes = new Dictionary<string,Transform>();
            foreach (var child in actor.GetComponentsInChildren<Transform>(true)) nodes[child.name] = child;
            var bones = new Transform[boneNames.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!nodes.TryGetValue(boneNames[i], out bones[i])) return;

            bool menu = actor.scene.path == Menu;
            var hat = group.Find("Hat");
            var scarf = group.Find("Scarf");
            var originals = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var root = new GameObject(ModelName) { layer = actor.layer };
            root.transform.SetParent(actor.transform, false);
            var lod = root.AddComponent<LODGroup>();
            var levels = new LOD[3];
            Color hatTint = Tint(hat);
            Color scarfTint = Tint(scarf);
            for (int i = 0; i < levels.Length; i++)
            {
                var skins = new List<Renderer>(3);
                void Add(string name, Color dye)
                {
                    var part = new GameObject(name) { layer = actor.layer };
                    part.transform.SetParent(root.transform, false);
                    var skin = part.AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMesh = Parts[name];
                    skin.bones = bones;
                    skin.rootBone = actor.transform;
                    skin.quality = SkinQuality.Bone4;
                    skin.sharedMaterial = costume;
                    // Include the throwing arc, loose hat and sideways fall.
                    skin.localBounds = new Bounds(new Vector3(.034f,.04f,0), new Vector3(.245f,.23f,.18f));
                    if (!menu && dye != Color.white)
                    {
                        var block = new MaterialPropertyBlock();
                        block.SetColor("_BaseColor", dye);
                        skin.SetPropertyBlock(block);
                    }
                    skins.Add(skin);
                }
                Add("Body"+i, Color.white);
                if (menu || (hat && hat.gameObject.activeSelf)) Add("Hat"+i, hatTint);
                if (menu || (scarf && scarf.gameObject.activeSelf)) Add("Scarf"+i, scarfTint);
                levels[i] = new LOD(i == 0 ? .22f : i == 1 ? .10f : .002f, skins.ToArray());
            }
            lod.SetLODs(levels);
            lod.localReferencePoint = Vector3.up * .052f;
            lod.size = .116f;
            foreach (var old in originals)
                if (old.transform.parent == group || (old.transform.parent == actor.transform &&
                    old.name == "polySurface143")) old.enabled = false;

            var shadow = new GameObject("雪地投影") { layer = 2 };
            shadow.transform.SetParent(actor.transform, false);
            shadow.transform.localScale = Vector3.one * .034f;
            shadow.AddComponent<SnowmanShadow>();
        }

        // Keep the original navy felt, silver ribbon and checked wool readable through
        // the spawn manager's per-enemy colour variations.
        private static Color Tint(Transform accessory)
        {
            if (!accessory || !accessory.TryGetComponent(out Renderer renderer)) return Color.white;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Color dye = block.HasColor("_BaseColor") ? block.GetColor("_BaseColor") :
                        block.HasColor("_Color") ? block.GetColor("_Color") : Color.white;
            return Color.Lerp(Color.white, dye, .18f);
        }
    }
}
