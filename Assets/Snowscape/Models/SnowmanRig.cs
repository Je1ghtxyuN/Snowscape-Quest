using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowscape.Models
{
    /// <summary>Dress the storm rig without replacing its animator, hand socket or physics.</summary>
    public static class SnowmanRig
    {
        // Skinned mesh bindpose indices. The two arm chains terminate at joint12 and joint16.
        public static readonly string[] Joints = {
            "joint17", "joint1", "joint4", "joint6",
            "joint9", "joint10", "joint11", "joint13", "joint14", "joint15"
        };

        private const string ModelName = "Frostfolk";
        private static readonly Dictionary<string, Mesh> Parts = new Dictionary<string, Mesh>();
        private static Material surface;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            Parts.Clear();
            surface = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static bool LoadParts()
        {
            if (surface && Parts.TryGetValue("Body0", out var body) && body) return true;
            Parts.Clear();
            foreach (Mesh mesh in Resources.LoadAll<Mesh>("Snowscape/Frostfolk"))
                Parts[mesh.name] = mesh;
            surface = Resources.Load<Material>("Snowscape/FrostfolkSurface");
            if (surface && Parts.ContainsKey("Body0")) return true;
            Debug.LogWarning("Frostfolk assets missing. Keeping the original snowman.");
            return false;
        }

        public static void ApplySnowball(GameObject projectile)
        {
            if (!projectile || !projectile.TryGetComponent(out MeshFilter filter) ||
                !projectile.TryGetComponent(out MeshRenderer renderer) ||
                !LoadParts() || !Parts.TryGetValue("Snowball", out var ball)) return;
            filter.sharedMesh = ball;
            renderer.sharedMaterial = surface;
        }

        public static void Apply(GameObject actor)
        {
            if (!actor || actor.transform.Find(ModelName)) return;
            Transform group = actor.transform.Find("group1");
            if (!group || !LoadParts()) return;

            var bones = new Transform[Joints.Length];
            foreach (var child in actor.GetComponentsInChildren<Transform>(true))
            {
                int slot = System.Array.IndexOf(Joints, child.name);
                if (slot >= 0) bones[slot] = child;
            }
            foreach (var bone in bones)
                if (!bone) return;

            // The spawn manager has already rolled both accessories. Do not consume gameplay RNG.
            int style = (actor.GetInstanceID() & int.MaxValue) % 3;
            Color? hat = Dye(group.Find("Hat"), HatColors[style]);
            Color? scarf = Dye(group.Find("Scarf"), ScarfColors[style]);
            if (actor.scene.path == "Assets/Scenes/SnowmanGame/主菜单.unity")
            {
                style = 0;
                hat = new Color(.18f, .36f, .47f);
                scarf = new Color(.83f, .22f, .13f);
            }
            if (!Dress(actor.transform, bones, style, hat, scarf, 1)) return;
            var shadow = new GameObject("雪地投影") { layer = 2 };
            shadow.transform.SetParent(actor.transform, false);
            shadow.transform.localScale = Vector3.one * .034f;
            shadow.AddComponent<SnowmanShadow>();
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin.transform.parent == group ||
                    (skin.transform.parent == actor.transform && skin.name == "polySurface143"))
                    skin.enabled = false;
        }

        private static readonly Color[] HatColors = {
            new Color(.54f,.18f,.13f), new Color(.15f,.29f,.37f), new Color(.23f,.37f,.29f)
        };
        private static readonly Color[] ScarfColors = {
            new Color(.18f,.37f,.43f), new Color(.76f,.40f,.14f), new Color(.63f,.19f,.15f)
        };

        private static Color? Dye(Transform part, Color fallback)
        {
            if (!part || !part.gameObject.activeSelf) return null;
            var block = new MaterialPropertyBlock();
            if (part.TryGetComponent(out Renderer renderer)) renderer.GetPropertyBlock(block);
            // Map the legacy scene's pure RGB primaries to dyed wool. Keep authored
            // midtones untouched so future palettes still work from the inspector.
            if (block.HasColor("_BaseColor")) return Wool(block.GetColor("_BaseColor"));
            if (block.HasColor("_Color")) return Wool(block.GetColor("_Color"));
            return fallback;
        }

        private static Color Wool(Color tint)
        {
            Color.RGBToHSV(tint, out float hue, out float saturation, out float value);
            if (value < .06f) return new Color(.19f, .21f, .24f);
            if (saturation < .8f || value < .88f) return tint;
            if (hue < .07f || hue > .94f) return new Color(.78f, .21f, .14f);
            if (hue < .21f) return new Color(.92f, .59f, .17f);
            if (hue < .43f) return new Color(.21f, .47f, .32f);
            if (hue < .59f) return new Color(.16f, .55f, .59f);
            if (hue < .77f) return new Color(.21f, .38f, .59f);
            return new Color(.59f, .24f, .37f);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/SnowmanGame/1.unity" &&
                scene.path != "Assets/Scenes/SnowmanGame/主菜单.unity") return;
            if (!LoadParts()) return;
            // The menu uses an animated scene instance with its legacy EnemyAI disabled.
            foreach (var actor in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (actor.gameObject.scene == scene && !actor.GetComponent<AdvancedEnemyAI>()) Apply(actor.gameObject);
            foreach (LODGroup old in Object.FindObjectsByType<LODGroup>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (old.gameObject.scene != scene || !old.transform.Find("SnowmanBase_LOD0") ||
                    old.transform.Find(ModelName)) continue;
                int style = old.name == "SnowmanSmall" ? 0 : old.name == "Snowman" ? 1 :
                    old.name == "SnowmanLarge" ? 2 : -1;
                if (style < 0 || !old.transform.Find(old.name + "_LOD0")) continue;
                float height = old.localReferencePoint.y * 2;
                if (!Dress(old.transform, null, style, HatColors[style], ScarfColors[style],
                           height / .112f)) continue;
                old.enabled = false;
                foreach (LOD level in old.GetLODs())
                    foreach (var r in level.renderers)
                        if (r) r.enabled = false;
            }
        }

        private static bool Dress(Transform parent, Transform[] bones, int style,
                                  Color? hat, Color? scarf, float scale)
        {
            string cap = "Cap" + style + "_";
            string wrap = "Wrap" + (style % 2) + "_";
            var levels = new LOD[3];
            for (int i = 0; i < levels.Length; i++)
                if (!Parts.ContainsKey("Body" + i) || (hat.HasValue && !Parts.ContainsKey(cap + i)) ||
                    (scarf.HasValue && !Parts.ContainsKey(wrap + i))) return false;

            var root = new GameObject(ModelName) { layer = parent.gameObject.layer };
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            var group = root.AddComponent<LODGroup>();
            for (int i = 0; i < levels.Length; i++)
            {
                var renderers = new List<Renderer>(3);
                void AddPart(string key, Color? dye)
                {
                    var go = new GameObject(key) { layer = root.layer };
                    go.transform.SetParent(root.transform, false);
                    Renderer result;
                    if (bones != null)
                    {
                        var skin = go.AddComponent<SkinnedMeshRenderer>();
                        skin.sharedMesh = Parts[key];
                        skin.bones = bones;
                        skin.rootBone = parent;
                        skin.quality = SkinQuality.Bone1;
                        // Include the throwing arc and the fall, even at the edge of either eye.
                        skin.localBounds = new Bounds(new Vector3(.034f, .04f, 0),
                                                      new Vector3(.235f, .225f, .17f));
                        result = skin;
                    }
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = Parts[key];
                        result = go.AddComponent<MeshRenderer>();
                    }
                    result.sharedMaterial = surface;
                    if (dye.HasValue)
                    {
                        var block = new MaterialPropertyBlock();
                        block.SetColor("_BaseColor", dye.Value);
                        result.SetPropertyBlock(block);
                    }
                    renderers.Add(result);
                }
                AddPart("Body" + i, null);
                if (hat.HasValue) AddPart(cap + i, hat);
                if (scarf.HasValue) AddPart(wrap + i, scarf);
                levels[i] = new LOD(i == 0 ? .24f : i == 1 ? .095f : .002f, renderers.ToArray());
            }
            group.SetLODs(levels);
            group.localReferencePoint = new Vector3(0, .055f, 0);
            group.size = .125f;
            return true;
        }
    }
}
