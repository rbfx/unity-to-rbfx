using UnityEngine;

namespace UnityToRebelFork.Editor
{
    /// <summary>
    /// Roughness, metallic and occlusion of Unity's metallic workflow (Standard, URP Lit) as rbfx reads them: one Properties texture (R roughness, G metallic, A occlusion)
    /// that the Roughness and Metallic parameters multiply, or the two constants when the material has no map.
    /// <list type="bullet">
    /// <item>With a metallic map Unity takes metallic from its red channel and smoothness from its alpha (or the albedo's alpha) times a scale; the material's metallic
    /// value is not used then. Without one, the constants (a constant channel of the texture when an occlusion map needs it).</item>
    /// <item>Occlusion is the map's green channel, faded to white by the occlusion strength.</item>
    /// </list>
    /// </summary>
    public static class MetallicWorkflow
    {
        /// <param name="metallicGloss">The metallic map (R metallic, A smoothness), or null.</param>
        /// <param name="smoothnessSource">The texture whose alpha holds the smoothness: the metallic map, or the albedo when the material says so; null for the constant.</param>
        /// <param name="smoothnessScale">What the smoothness of <paramref name="smoothnessSource"/> is multiplied by.</param>
        /// <param name="metallic">The metallic without a map.</param>
        /// <param name="smoothness">The smoothness without a source texture.</param>
        public static void Map(ExportOrchestrator orchestrator, MaterialModel model, UnityEngine.Texture metallicGloss, UnityEngine.Texture smoothnessSource, float smoothnessScale,
            float metallic, float smoothness, UnityEngine.Texture occlusion, float occlusionStrength)
        {
            metallic = Mathf.Clamp01(metallic);
            smoothness = Mathf.Clamp01(smoothness);
            if (metallicGloss == null && smoothnessSource == null && occlusion == null)
            {
                model.Metallic = metallic;
                model.Roughness = 1f - smoothness;
                return;
            }

            var host = metallicGloss ?? smoothnessSource ?? occlusion;
            var recipe = new TextureRecipe();

            // R - roughness: 1 - alpha * scale, or the constant.
            if (smoothnessSource != null)
            {
                recipe.RChannel = smoothnessSource;
                recipe.RMask = new Vector4(0f, 0f, 0f, 1f);
                recipe.RDestinationRange = new Vector2(1f, 1f - Mathf.Clamp01(smoothnessScale));
            }
            else Constant(host, 1f - smoothness, out recipe.RChannel, out recipe.RMask, out recipe.RDestinationRange);

            // G - metallic: the map's red channel, or the constant.
            if (metallicGloss != null)
            {
                recipe.GChannel = metallicGloss;
                recipe.GMask = new Vector4(1f, 0f, 0f, 0f);
            }
            else Constant(host, metallic, out recipe.GChannel, out recipe.GMask, out recipe.GDestinationRange);

            // A - occlusion: the map's green channel, lerped from white by the strength.
            if (occlusion != null)
            {
                recipe.AChannel = occlusion;
                recipe.AMask = new Vector4(0f, 1f, 0f, 0f);
                recipe.ADestinationRange = new Vector2(1f - Mathf.Clamp01(occlusionStrength), 1f);
            }
            else Constant(host, 1f, out recipe.AChannel, out recipe.AMask, out recipe.ADestinationRange);

            model.Properties = orchestrator.ScheduleExport(recipe);
            model.Roughness = 1f;
            model.Metallic = 1f;
        }

        /// <summary>A channel of one value: any texture with a zero mask and a destination range (c, c).</summary>
        private static void Constant(UnityEngine.Texture host, float value, out UnityEngine.Texture channel, out Vector4 mask, out Vector2 destination)
        {
            channel = host;
            mask = Vector4.zero;
            destination = new Vector2(value, value);
        }
    }
}
