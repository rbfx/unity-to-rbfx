using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityToRebelFork.VertexColorBake
{
    /// <summary>
    /// Builds a satellite of a material that uses a shader of this package (<c>RBFX/URP/LitOpaque</c>, <c>RBFX/URP/LitTransparent</c>, or the built-in pipeline's <c>RBFX/LitOpaque</c> and
    /// <c>RBFX/LitTransparent</c>), which the exporter maps to the rbfx / Toe lit technique, and which Unity draws correctly in URP (the Standard shader of the packs is magenta there).
    /// </summary>
    public static class SatelliteMaterialBuilder
    {
        public enum Mode
        {
            /// <summary>The same look as the source: the albedo texture, the tint, the normal map.</summary>
            Textured,

            /// <summary>No albedo texture and a white tint: the colour comes from the vertices (bake the mesh with <see cref="VertexColorBaker"/>), the tint is baked in.</summary>
            VertexColor,
        }

        private static readonly string[] NormalNames = { "_BumpMap", "_NormalMap" };

        public static Material Build(Material source, Mode mode)
        {
            var transparent = IsTransparent(source);
            var shader = Shader.Find(ShaderName(transparent));
            if (shader == null) throw new FileNotFoundException($"The shader '{ShaderName(transparent)}' of unity-to-rbfx was not found.");

            var material = new Material(shader) { name = source.name + (mode == Mode.VertexColor ? "_vcol" : "_rbfx") };

            if (mode == Mode.Textured)
            {
                foreach (var name in new[] { "_BaseMap", "_MainTex" })
                {
                    if (!source.HasProperty(name) || source.GetTexture(name) == null) continue;
                    material.SetTexture("_MainTex", source.GetTexture(name));
                    material.SetTextureScale("_MainTex", source.GetTextureScale(name));
                    material.SetTextureOffset("_MainTex", source.GetTextureOffset(name));
                    break;
                }
                foreach (var name in new[] { "_BaseColor", "_Color" })
                {
                    if (!source.HasProperty(name)) continue;
                    material.SetColor("_Color", source.GetColor(name));
                    break;
                }
                material.SetFloat("_IgnoreVertexColor", 1f);
            }
            else
            {
                material.SetColor("_Color", Color.white);
                material.SetFloat("_IgnoreVertexColor", 0f);
            }

            foreach (var name in NormalNames)
            {
                if (!source.HasProperty(name) || source.GetTexture(name) == null) continue;
                material.SetTexture("_BumpMap", source.GetTexture(name));
                if (source.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", source.GetFloat("_BumpScale"));
                break;
            }

            if (source.HasProperty("_Metallic")) material.SetFloat("_Metallic", source.GetFloat("_Metallic"));
            if (source.HasProperty("_Glossiness")) material.SetFloat("_Roughness", 1f - source.GetFloat("_Glossiness"));
            else if (source.HasProperty("_Smoothness")) material.SetFloat("_Roughness", 1f - source.GetFloat("_Smoothness"));
            if (source.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
            if (source.HasProperty("_EmissionColor") && source.IsKeywordEnabled("_EMISSION"))
                material.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
            return material;
        }

        /// <summary>Builds the satellite and saves it at <paramref name="path"/> (an existing asset there is updated in place, so references to it stay).</summary>
        public static Material BuildAsset(Material source, Mode mode, string path)
        {
            var built = Build(source, mode);
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "Assets");
                AssetDatabase.CreateAsset(built, path);
                return built;
            }
            EditorUtility.CopySerialized(built, existing);
            Object.DestroyImmediate(built);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>A string that is equal for materials that look the same: the shader, the queue, the keywords and every property value (textures by asset path, scale and offset).</summary>
        public static string ContentKey(Material material)
        {
            var sb = new System.Text.StringBuilder();
            var shader = material.shader;
            sb.Append(shader.name).Append('|').Append(material.renderQueue).Append('|');
            var keywords = new System.Collections.Generic.List<string>(material.shaderKeywords);
            keywords.Sort(System.StringComparer.Ordinal);
            sb.Append(string.Join(",", keywords));
            for (var i = 0; i < shader.GetPropertyCount(); i++)
            {
                var name = shader.GetPropertyName(i);
                sb.Append('|').Append(name).Append('=');
                switch (shader.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color: sb.Append(material.GetColor(name)); break;
                    case ShaderPropertyType.Vector: sb.Append(material.GetVector(name)); break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range: sb.Append(material.GetFloat(name).ToString("R", System.Globalization.CultureInfo.InvariantCulture)); break;
                    case ShaderPropertyType.Texture:
                        var texture = material.GetTexture(name);
                        sb.Append(texture == null ? "" : AssetDatabase.GetAssetPath(texture) + ":" + texture.name)
                          .Append(material.GetTextureScale(name)).Append(material.GetTextureOffset(name));
                        break;
                }
            }
            return sb.ToString();
        }

        private static bool IsTransparent(Material source)
        {
            if (source.HasProperty("_Surface")) return source.GetFloat("_Surface") > 0.5f;
            if (source.HasProperty("_Mode")) return source.GetFloat("_Mode") >= 2f; // The Standard shader: 0 opaque, 1 cutout, 2 fade, 3 transparent.
            return source.renderQueue >= 3000;
        }

        private static string ShaderName(bool transparent)
        {
            var urp = GraphicsSettings.currentRenderPipeline != null;
            return (urp ? "RBFX/URP/" : "RBFX/") + (transparent ? "LitTransparent" : "LitOpaque");
        }

        [MenuItem("Assets/RBFX/Create Satellite Material", true)]
        private static bool ValidateMenu() => Selection.activeObject is Material;

        [MenuItem("Assets/RBFX/Create Satellite Material")]
        private static void Menu()
        {
            foreach (var guid in Selection.assetGUIDs)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var source = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (source == null) continue;
                var target = Path.ChangeExtension(path, null) + ".rbfx.mat";
                BuildAsset(source, Mode.Textured, target);
                Debug.Log($"Satellite material of {path}: {target}");
            }
            AssetDatabase.SaveAssets();
        }
    }
}
