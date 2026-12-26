using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Snowscape.Forest
{
    public static class AlpineFir
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= Plant;
            SceneManager.sceneLoaded += Plant;
        }

        private static void Plant(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/SnowmanGame/1.unity" &&
                scene.path != "Assets/Scenes/SnowmanGame/主菜单.unity") return;

            Material bark = Resources.Load<Material>("Snowscape/FirSurface");
            Mesh[] assets = Resources.LoadAll<Mesh>("Snowscape/AlpineFir");
            Material foliage = null, endgrain = null;
            foreach (var mat in Resources.LoadAll<Material>("Snowscape/AlpineFir"))
            {
                if (mat.name == "FirSprays") foliage = mat;
                if (mat.name == "FirEndgrain") endgrain = mat;
            }
            if (!bark || !foliage || !endgrain || assets.Length != 21) return;
            var living = new[] { bark, foliage };
            var bare = new[] { bark };
            var timber = new[] { bark, endgrain };
            var meshes = new Mesh[7,3];
            for (int shape = 0; shape < 7; shape++)
            for (int level = 0; level < 3; level++)
            {
                string key = "Fir"+shape+"_"+level;
                foreach (var asset in assets)
                    if (asset.name == key) meshes[shape,level] = asset;
                if (!meshes[shape,level]) return;
            }

            // Match only the original arctic tree families, not unrelated vegetation.
            foreach (var source in Object.FindObjectsByType<MeshRenderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source.gameObject.scene != scene || !source.enabled) continue;
                string label = source.name;
                bool isBare = Matches(label, "SnowyDeadTree1") || Matches(label, "SnowyDeadTree2");
                int model = Matches(label, "SnowyTreeLog") ? 5 : Matches(label, "SnowyTreeStump") ? 6 : -1;
                if (model < 0 && !isBare && !Matches(label, "SnowyTree")) continue;
                if (source.TryGetComponent<LODGroup>(out _) || source.transform.Find("Alpine Fir")) continue;

                var p = source.transform.position;
                int seed = Mathf.RoundToInt(31*p.x + 83*p.z) & int.MaxValue;
                if (model < 0) model = isBare ? 3 + seed % 2 : seed % 3;
                Vary(source, model >= 5 ? timber : isBare ? bare : living, meshes, model, seed);
            }
        }

        private static bool Matches(string label, string name) =>
            label == name || label.StartsWith(name + " (", System.StringComparison.Ordinal);

        private static void Vary(MeshRenderer source, Material[] materials, Mesh[,] meshes, int shape, int seed)
        {
            // Rotate only the new crown around its axis. Leave physics, root scale,
            // hierarchy and baked static batches untouched.
            var root = new GameObject("Alpine Fir") { layer = source.gameObject.layer };
            root.transform.SetParent(source.transform, false);
            if (shape < 5)
            {
                root.transform.localRotation = Quaternion.Euler(0, seed % 360, 0);
                if (shape >= 3) root.transform.localScale = new Vector3(.91f, .846f, .91f);
            }
            else if (shape == 6)
            {
                // The stump's FBX pivot is nearly ten metres away from its mesh!
                // Prefer the original collision mesh even if rendering was statically batched.
                var bounds = source.TryGetComponent<MeshCollider>(out var collider) && collider.sharedMesh
                    ? collider.sharedMesh.bounds : source.localBounds;
                root.transform.localPosition = bounds.center - meshes[shape, 0].bounds.center;
            }
            var group = root.AddComponent<LODGroup>();
            var levels = new LOD[3];
            for (int i=0; i<3; i++)
            {
                var mesh = meshes[shape,i];
                var obj = new GameObject(mesh.name) { layer = root.layer };
                obj.transform.SetParent(root.transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var canopy = obj.AddComponent<MeshRenderer>();
                canopy.sharedMaterials = materials;
                canopy.renderingLayerMask = source.renderingLayerMask;
                canopy.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                canopy.shadowCastingMode = i < 2 ? source.shadowCastingMode : ShadowCastingMode.Off;
                canopy.receiveShadows = source.receiveShadows;
                float transition = shape < 5 ? (i == 0 ? .54f : .16f) : (i == 0 ? .25f : .072f);
                levels[i] = new LOD(i == 2 ? .006f : transition, new Renderer[] { canopy });
            }
            group.SetLODs(levels);
            var dimensions = meshes[shape, 0].bounds;
            group.localReferencePoint = dimensions.center;
            group.size = Mathf.Max(dimensions.size.x, Mathf.Max(dimensions.size.y, dimensions.size.z));
            source.enabled = false;
        }
    }
}
