using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Snowscape.Props.Editor
{
    [ScriptedImporter(3, "winterprops")]
    public sealed class WorkshopImporter : ScriptedImporter
    {
        private const string Models = "Assets/场景文件/Lowpoly Style/Shared FBX Meshes/";
        private const string Folder = "Assets/Snowscape/Props/";

        public override void OnImportAsset(AssetImportContext context)
        {
            // Generators live in separate scripts. A change to any recipe must also
            // invalidate the mesh cache on an existing checkout.
            foreach (var script in new[] { "PropMesh","Cooperage","Market","Village","Jetty","Campsite","WorkshopSurfaces" })
                context.DependsOnSourceAsset(Folder + "Editor/" + script + ".cs");
            const string shaderPath = Folder + "Workshop.shader";
            context.DependsOnArtifact(shaderPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (!shader) { context.LogImportError("Missing Workshop shader"); return; }

            var grain = WorkshopSurfaces.Create(93041);
            var surface = new Material(shader) { name = "Workshop", enableInstancing = true };
            surface.SetTexture("_Surfaces",grain);
            context.AddObjectToAsset("Finishes",grain);
            context.AddObjectToAsset("Workshop",surface);
            context.SetMainObject(surface);
            var market = new ValleyLibrary(context, "Market");

            foreach (var line in File.ReadAllLines(context.assetPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string path = Models + line.Trim() + ".fbx";
                context.DependsOnArtifact(path);
                var original = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()
                    .OrderByDescending(x => x.vertexCount).FirstOrDefault();
                if (!original) { context.LogImportError("Missing source mesh " + path); continue; }
                string key = Path.GetFileNameWithoutExtension(path);
                bool hasDetail = key is "SnowyWell" or "SnowyBarrel1" or "SnowyBarrels3";
                if (hasDetail) AddDetail(context, key, original.bounds.center);
                else
                {
                    var close = market.Get(key + "_0");
                    context.AddObjectToAsset(close.name, close);
                }
                for (int level = hasDetail ? 0 : 1; level < 2; level++)
                {
                    var builder = new PropMesh();
                    bool near = level == 0;
                    if (key.Contains("MarketStand")) Market.Build(builder,key,original,near);
                    else if (key.StartsWith("SnowyPier")) Jetty.Build(builder,key,original,near);
                    else if (key == "SnowyTent" || key == "CampFireWinter") Campsite.Build(builder,key,original,near);
                    else if (key.Contains("Barrel") || key.EndsWith("Cart")) Cooperage.Build(builder,key,original,near);
                    else Village.Build(builder,key,original,near);
                    var mesh = builder.Bake(key + "_" + level);
                    if (mesh.vertexCount == 0) context.LogImportError("Empty model " + mesh.name);
                    context.AddObjectToAsset(mesh.name,mesh);
                }
            }
        }

        private static void AddDetail(AssetImportContext context, string key, Vector3 sourceCenter)
        {
            string path = Folder + "Editor/Blender/" + key + ".fbx";
            context.DependsOnArtifact(path);
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!source || source.subMeshCount != 1 || !source.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color))
            {
                context.LogImportError("Expected one vertex-coloured mesh in " + path);
                return;
            }

            // Only this copy ships. The FBX, Blender sources and material slots stay out of the player.
            var detail = Object.Instantiate(source);
            detail.name = key + "_Detail";
            if (key == "SnowyBarrels3")
            {
                // The horizontal stack is authored around its centre, unlike the offset Arctic prefab.
                var vertices = detail.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] += sourceCenter;
                detail.vertices = vertices;
                detail.RecalculateBounds();
            }
            context.AddObjectToAsset(detail.name, detail);
        }
    }
}
