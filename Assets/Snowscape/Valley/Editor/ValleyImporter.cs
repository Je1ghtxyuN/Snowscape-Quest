using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowscape
{
    // Share the same Blender files across importers. Only the meshes assigned to
    // a runtime library are shipped, never the editor FBX hierarchy or its slots.
    internal sealed class ValleyLibrary
    {
        private readonly Dictionary<string, Mesh> meshes;
        private readonly string path;

        internal ValleyLibrary(AssetImportContext context, string family)
        {
            path = "Assets/Snowscape/Valley/Editor/Models/" + family + ".fbx";
            context.DependsOnArtifact(path);
            meshes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()
                .Where(m => m.name.StartsWith("V_", StringComparison.Ordinal))
                .ToDictionary(m => m.name.Substring(2));
        }

        internal Mesh Get(string key)
        {
            if (!meshes.TryGetValue(key, out var source) || source.vertexCount == 0 ||
                !source.HasVertexAttribute(VertexAttribute.Color) ||
                !source.HasVertexAttribute(VertexAttribute.TexCoord0))
                throw new InvalidDataException($"Missing Blender attributes or mesh {key} in {path}.");
            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = key;
            return mesh;
        }
    }

    [ScriptedImporter(3, "valley")]
    public sealed class ValleyImporter : ScriptedImporter
    {
        private static void BindChest(AssetImportContext context, Mesh mesh)
        {
            const string path = "Assets/场景文件/low-poly-treasure-chest-set/source/Chest/Models/TreasureChest.FBX";
            context.DependsOnArtifact(path);
            var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Single(m => m.name == "TreasureChest");
            if (source.bindposes.Length != 2) throw new InvalidDataException("Expected the original two chest bones.");
            // In Blender the high bit selects the rigid lid. The low bits select
            // the same oak, brass and steel finishes as the rest of the workshop.
            var paints = mesh.colors32;
            var weights = new BoneWeight[paints.Length];
            for (int i = 0; i < paints.Length; i++)
            {
                weights[i] = new BoneWeight { boneIndex0 = paints[i].a >> 7, weight0 = 1 };
                paints[i].a &= 127;
            }
            mesh.bindposes = source.bindposes;
            mesh.boneWeights = weights;
            mesh.colors32 = paints;
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            var index = new TextAsset(File.ReadAllText(context.assetPath)) { name = "Valley" };
            context.AddObjectToAsset("Index", index);
            context.SetMainObject(index);
            var families = new Dictionary<string, ValleyLibrary>();
            foreach (var row in index.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(row)) continue;
                var fields = row.Trim().Split('/');
                if (!families.TryGetValue(fields[0], out var source))
                    families[fields[0]] = source = new ValleyLibrary(context, fields[0]);
                var model = source.Get(fields[1]);
                if (model.name == "TreasureChest") BindChest(context, model);
                context.AddObjectToAsset(model.name, model);
            }
            const string groundPath = "Assets/Snowscape/Weather/Resources/AlpineGround.mat";
            context.DependsOnArtifact(groundPath);
            var ground = AssetDatabase.LoadAssetAtPath<Material>(groundPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            void Finish(string key, Color color, float metallic, float gloss)
            {
                var mat = new Material(lit) { name = key, enableInstancing = true };
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", gloss);
                if (key == "Rime")
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", ground.GetTexture("_Snow"));
                    mat.SetFloat("_BumpScale", .28f);
                    mat.SetTextureScale("_BaseMap", Vector2.one * .43f);
                }
                context.AddObjectToAsset(key, mat);
            }
            Finish("Gold", new Color(.99f,.69f,.22f), .73f, .62f);
            Finish("Iron", new Color(.35f,.29f,.275f), .73f, .46f);
            Finish("Rime", new Color(.855f,.894f,.924f), 0f, .21f);
            Finish("Packed ice", new Color(.57f,.697f,.79f), .04f, .31f);
            Finish("Ice", new Color(.64f,.85f,.94f), .14f, .81f);
        }
    }
}
