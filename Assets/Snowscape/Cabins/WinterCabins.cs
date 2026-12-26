using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowscape.Cabins
{
    public static class WinterCabins
    {
        private const string Root = "Winter Lodge";

        public static void Apply(Scene scene)
        {
            var library = Resources.LoadAll("Snowscape/Lodge");
            var pieces = new Mesh[4, 2];
            Material surface = null;
            foreach (var resource in library)
            {
                if (resource is Material mat) surface = mat;
                if (!(resource is Mesh mesh)) continue;
                for (int style = 0; style < 4; style++)
                    for (int lod = 0; lod < 2; lod++)
                        if (mesh.name == $"Lodge{style}_{lod}") pieces[style, lod] = mesh;
            }
            if (!surface || !surface.shader || !surface.shader.isSupported) return;

            foreach (var old in Object.FindObjectsByType<MeshRenderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!old.enabled || old.gameObject.scene != scene) continue;
                string label = old.name;
                // Six village houses have the negative scale on a renderer child.
                // Use the parent's family, but keep that child's transform as the pivot.
                if (label == "Mirrored facade" && old.transform.parent) label = old.transform.parent.name;
                int suffix = label.IndexOf(" (", System.StringComparison.Ordinal);
                if (suffix > 0) label = label.Substring(0, suffix);
                int kind;
                switch (label)
                {
                    case "SnowyHouse1": kind = 0; break;
                    case "SnowyTownHouse1": kind = 1; break;
                    case "SnowyTownHouse2": kind = 2; break;
                    case "SnowyTownHouseTower": kind = 3; break;
                    default: continue;
                }
                if (!pieces[kind, 0] || !pieces[kind, 1] || old.transform.Find(Root)) continue;

                // Keep even statically batched source meshes, colliders and scripts intact.
                var root = new GameObject(Root) { layer = old.gameObject.layer };
                root.transform.SetParent(old.transform, false);
                var group = root.AddComponent<LODGroup>();
                var levels = new LOD[2];
                for (int lod = 0; lod < levels.Length; lod++)
                {
                    var mesh = pieces[kind, lod];
                    var part = new GameObject(mesh.name) { layer = root.layer };
                    part.transform.SetParent(root.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var skin = part.AddComponent<MeshRenderer>();
                    skin.sharedMaterial = surface;
                    skin.receiveShadows = old.receiveShadows;
                    skin.shadowCastingMode = old.shadowCastingMode;
                    skin.renderingLayerMask = old.renderingLayerMask;
                    skin.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    levels[lod] = new LOD(lod == 0 ? .22f : .002f, new Renderer[] { skin });
                }
                group.SetLODs(levels);
                group.RecalculateBounds();
                old.enabled = false;
            }
        }
    }
}
