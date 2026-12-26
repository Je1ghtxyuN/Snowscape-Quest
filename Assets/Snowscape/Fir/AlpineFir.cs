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
            if (!bark || assets.Length != 9) return;
            var meshes = new Mesh[3,3];
            for (int shape = 0; shape < 3; shape++)
            for (int level = 0; level < 3; level++)
            {
                string key = "Fir"+shape+"_"+level;
                foreach (var asset in assets)
                    if (asset.name == key) meshes[shape,level] = asset;
                if (!meshes[shape,level]) return;
            }

            // No per-frame scan. Match the exact living-tree family, excluding logs,
            // stumps and dead trees. In builds the original mesh may be statically batched.
            foreach (var source in Object.FindObjectsByType<MeshRenderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source.gameObject.scene != scene || !source.enabled) continue;
                string label = source.name;
                if (label != "SnowyTree" && !label.StartsWith("SnowyTree (", System.StringComparison.Ordinal))
                    continue;
                if (source.TryGetComponent<LODGroup>(out _) || source.transform.Find("Alpine Fir")) continue;

                Vary(source, bark, meshes);
            }
        }

        private static void Vary(MeshRenderer source, Material material, Mesh[,] meshes)
        {
            // Rotate only the new crown around its axis. Leave physics, root scale,
            // hierarchy and baked static batches untouched.
            var p = source.transform.position;
            int seed = Mathf.RoundToInt(31*p.x + 83*p.z) & int.MaxValue;
            int shape = seed % 3;
            var root = new GameObject("Alpine Fir") { layer = source.gameObject.layer };
            root.transform.SetParent(source.transform, false);
            root.transform.localRotation = Quaternion.Euler(0, seed % 360, 0);
            var group = root.AddComponent<LODGroup>();
            var levels = new LOD[3];
            for (int i=0; i<3; i++)
            {
                var mesh = meshes[shape,i];
                var obj = new GameObject(mesh.name) { layer = root.layer };
                obj.transform.SetParent(root.transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var canopy = obj.AddComponent<MeshRenderer>();
                canopy.sharedMaterial = material;
                canopy.renderingLayerMask = source.renderingLayerMask;
                canopy.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                canopy.shadowCastingMode = i < 2 ? source.shadowCastingMode : ShadowCastingMode.Off;
                canopy.receiveShadows = source.receiveShadows;
                levels[i] = new LOD(i == 0 ? .48f : i == 1 ? .145f : .004f, new Renderer[] { canopy });
            }
            group.SetLODs(levels);
            group.localReferencePoint = Vector3.up*4.25f;
            group.size = 9.07f;
            source.enabled = false;
        }
    }
}
