using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityToRebelFork.VertexColorBake
{
    /// <summary>
    /// Makes a copy of a prefab (or of a model file, such as an FBX) whose renderers use satellite materials of the exporter's shaders: either the same look as before
    /// (<see cref="SatelliteMaterialBuilder.Mode.Textured"/>) or with no albedo texture and the albedo baked into new meshes' vertex colours (<see cref="SatelliteMaterialBuilder.Mode.VertexColor"/>).
    /// The copy is a prefab of its own; the new meshes are saved under <c>&lt;outFolder&gt;/Baked/&lt;name&gt;</c>. A satellite of a material asset is saved next to that asset;
    /// a satellite of a material embedded in a model goes to <c>&lt;outFolder&gt;/Baked/Materials</c>, once for every look.
    /// </summary>
    public static class PrefabVertexColorBaker
    {
        /// <summary>The shared satellites of materials embedded in models, found by their content; pass one to every <see cref="Process"/> of a batch.</summary>
        public sealed class SatelliteCache
        {
            internal readonly Dictionary<string, Material> ByKey = new Dictionary<string, Material>();
            private bool _loaded;

            internal void Load(string folder)
            {
                if (_loaded) return;
                _loaded = true;
                foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (material != null) ByKey[SatelliteMaterialBuilder.ContentKey(material)] = material;
                }
            }
        }

        public static GameObject Process(string assetPath, SatelliteMaterialBuilder.Mode mode, VertexColorBakeOptions options, string outFolder, bool replaceOriginal = false, SatelliteCache cache = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) throw new ArgumentException($"'{assetPath}' is not a prefab or a model.");
            if (replaceOriginal && !assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Only a prefab can be replaced in place; a model file is not touched.");

            var suffix = mode == SatelliteMaterialBuilder.Mode.Textured ? "_Textured" : options.FlatShading ? "_VColFlat" : "_VCol";
            var baseName = Path.GetFileNameWithoutExtension(assetPath);
            var bakedFolder = outFolder + "/Baked/" + baseName + suffix;
            AssetDatabase.DeleteAsset(bakedFolder); // A rerun starts clean: no stale copies of the meshes and materials.
            EnsureFolder(bakedFolder);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            try
            {
                if (PrefabUtility.IsPartOfPrefabInstance(instance))
                    PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                var materials = new Dictionary<Material, Material>();
                var meshes = new Dictionary<string, Mesh>();

                var materialSuffix = mode == SatelliteMaterialBuilder.Mode.VertexColor ? "_vcol.mat" : "_rbfx.mat";
                var sharedFolder = outFolder + "/Baked/Materials";
                cache ??= new SatelliteCache();

                Material Satellite(Material source)
                {
                    if (source == null) return null;
                    if (materials.TryGetValue(source, out var existing)) return existing;

                    // A material asset of its own gets its satellite next to it; the GUID stays when it is baked again.
                    var sourcePath = AssetDatabase.GetAssetPath(source);
                    if (sourcePath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsMainAsset(source))
                    {
                        var beside = Path.ChangeExtension(sourcePath, null) + materialSuffix;
                        return materials[source] = SatelliteMaterialBuilder.BuildAsset(source, mode, beside);
                    }

                    // A material embedded in a model: the same look is one shared asset, not a copy per prefab.
                    EnsureFolder(sharedFolder);
                    cache.Load(sharedFolder);
                    var built = SatelliteMaterialBuilder.Build(source, mode);
                    var key = SatelliteMaterialBuilder.ContentKey(built);
                    if (cache.ByKey.TryGetValue(key, out var shared))
                    {
                        UnityEngine.Object.DestroyImmediate(built);
                        return materials[source] = shared;
                    }
                    var path = AssetDatabase.GenerateUniqueAssetPath(sharedFolder + "/" + Sanitize(source.name) + materialSuffix);
                    AssetDatabase.CreateAsset(built, path);
                    return materials[source] = cache.ByKey[key] = built;
                }

                Mesh Baked(Mesh source, Material[] originals)
                {
                    if (mode == SatelliteMaterialBuilder.Mode.Textured || source == null) return source;
                    var key = source.GetInstanceID() + ":" + string.Join(",", Array.ConvertAll(originals, m => m == null ? "0" : m.GetInstanceID().ToString()));
                    if (meshes.TryGetValue(key, out var existing)) return existing;
                    var baked = VertexColorBaker.Bake(source, originals, options);
                    var path = AssetDatabase.GenerateUniqueAssetPath(bakedFolder + "/" + Sanitize(baked.name) + ".asset");
                    AssetDatabase.CreateAsset(baked, path);
                    return meshes[key] = baked;
                }

                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var originals = renderer.sharedMaterials;
                    switch (renderer)
                    {
                        case SkinnedMeshRenderer skinned:
                            skinned.sharedMesh = Baked(skinned.sharedMesh, originals);
                            break;
                        case MeshRenderer _:
                            var filter = renderer.GetComponent<MeshFilter>();
                            if (filter != null) filter.sharedMesh = Baked(filter.sharedMesh, originals);
                            break;
                        default:
                            continue;
                    }
                    renderer.sharedMaterials = Array.ConvertAll(originals, Satellite);
                }

                var outPath = replaceOriginal ? assetPath : outFolder + "/" + baseName + suffix + ".prefab";
                EnsureFolder(Path.GetDirectoryName(outPath)?.Replace('\\', '/'));
                instance.name = Path.GetFileNameWithoutExtension(outPath);
                var saved = PrefabUtility.SaveAsPrefabAsset(instance, outPath);
                AssetDatabase.SaveAssets();
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        public static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }
    }
}
