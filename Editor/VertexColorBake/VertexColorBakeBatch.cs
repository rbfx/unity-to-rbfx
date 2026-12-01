using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityToRebelFork.VertexColorBake
{
    /// <summary>
    /// Batch entry: <c>-executeMethod UnityToRebelFork.VertexColorBake.VertexColorBakeBatch.BakeList -bakeList &lt;file&gt; -bakeOut Assets/Obby/Kit [-bakeFlat]</c>.
    /// The list names one prefab or model asset per line (<c>#</c> starts a comment); each becomes <c>&lt;out&gt;/&lt;name&gt;_VCol.prefab</c> (<c>_VColFlat</c> with <c>-bakeFlat</c>) with baked meshes under <c>&lt;out&gt;/Baked/&lt;name&gt;_VCol</c> and the materials embedded in models shared under <c>&lt;out&gt;/Baked/Materials</c>.
    /// </summary>
    public static class VertexColorBakeBatch
    {
        public static void BakeList()
        {
            var args = Environment.GetCommandLineArgs();
            string Value(string name)
            {
                var i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }

            var list = Value("-bakeList");
            var outFolder = Value("-bakeOut") ?? "Assets/Obby/Kit";
            if (list == null) throw new ArgumentException("-bakeList <file> is required.");

            var options = new VertexColorBakeOptions { FlatShading = args.Contains("-bakeFlat") };
            var failed = 0;
            var paths = File.ReadAllLines(list).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
            AlbedoSampler.ClearCache();
            var cache = new PrefabVertexColorBaker.SatelliteCache();
            {
                // Not inside StartAssetEditing: a deleted and recreated Baked folder would still count as existing, and its meshes could not be saved.
                foreach (var path in paths)
                {
                    try
                    {
                        PrefabVertexColorBaker.Process(path, SatelliteMaterialBuilder.Mode.VertexColor, options, outFolder, false, cache);
                    }
                    catch (Exception e)
                    {
                        failed++;
                        Debug.LogError($"Baking '{path}' failed: {e}");
                    }
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Vertex colour bake: {paths.Count - failed} of {paths.Count} baked into {outFolder}.");
            if (failed > 0) EditorApplication.Exit(1);
        }
    }
}
