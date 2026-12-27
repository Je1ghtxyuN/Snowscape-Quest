using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowscape
{
    internal static class ValleyScenery
    {
        // The other libraries have custom LOD builders. Keep existing native LODs,
        // rigged actors and scripted pivots intact for individual landmarks.
        internal static void Apply(Scene scene, MeshRenderer[] scenery)
        {
            var models = new Dictionary<string, Mesh>();
            var finishes = new Dictionary<string, Material>();
            foreach (var obj in Resources.LoadAll("Snowscape/Valley"))
            {
                if (obj is Mesh mesh) models.Add(mesh.name, mesh);
                if (obj is Material mat) finishes.Add(mat.name, mat);
            }

            foreach (var renderer in scenery)
            {
                if (!renderer || !renderer.enabled || renderer.gameObject.scene != scene) continue;
                string label = renderer.name;
                int suffix = label.IndexOf(" (", StringComparison.Ordinal);
                if (suffix >= 0) label = label.Substring(0, suffix);
                if (label == "icehouse") label = "Igloo";
                if (label == "TreasureCoins" && renderer.transform.parent && renderer.transform.parent.parent &&
                    models.TryGetValue("TreasureChest", out var chest))
                {
                    var skin = renderer.transform.parent.parent.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    var workshop = Resources.Load<Material>("Snowscape/Workshop");
                    if (skin && skin.name == "TreasureChest" && skin.bones.Length == 2 && workshop)
                    {
                        skin.sharedMesh = chest;
                        skin.sharedMaterial = workshop;
                    }
                }
                if (!models.TryGetValue(label, out Mesh replacement) ||
                    !renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                var materials = renderer.sharedMaterials;
                string finish = label switch
                {
                    "Igloo" => "Ice",
                    "TreasureCoins" => "Gold",
                    "large_castle_door_frame" or "large_castle_door_left" or "large_castle_door_right" => "Iron",
                    _ => null
                };
                if (finish != null)
                {
                    if (!finishes.TryGetValue(finish, out var extra)) continue;
                    Array.Resize(ref materials, materials.Length + 1);
                    materials[materials.Length - 1] = extra;
                    if (label == "Igloo")
                    {
                        materials[0] = finishes["Rime"];
                        materials[1] = finishes["Packed ice"];
                    }
                }
                if (materials.Length != replacement.subMeshCount) continue;
                if (!renderer.isPartOfStaticBatch)
                {
                    filter.sharedMesh = replacement;
                    if (finish != null) renderer.sharedMaterials = materials;
                    continue;
                }

                // A combined batch has world coordinates. Render a local child instead
                // of replacing its shared buffer or changing physics for the whole batch.
                var node = new GameObject("Valley " + label) { layer = renderer.gameObject.layer };
                node.transform.SetParent(renderer.transform, false);
                node.AddComponent<MeshFilter>().sharedMesh = replacement;
                var visual = node.AddComponent<MeshRenderer>();
                visual.sharedMaterials = materials;
                visual.renderingLayerMask = renderer.renderingLayerMask;
                visual.receiveShadows = renderer.receiveShadows;
                visual.shadowCastingMode = renderer.shadowCastingMode;
                visual.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                var group = renderer.GetComponentInParent<LODGroup>(true);
                if (group)
                {
                    var levels = group.GetLODs();
                    foreach (var level in levels)
                        for (int k = 0; k < level.renderers.Length; k++)
                            if (level.renderers[k] == renderer) level.renderers[k] = visual;
                    group.SetLODs(levels);
                }
                renderer.enabled = false;
            }
        }
    }
}
