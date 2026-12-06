using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityToRebelFork.Editor.ShaderGraphs
{
    /// <summary>
    /// The average colour of textures (linear space, as a shader reads them), which stands in for "the texture" when a Shader Graph is analysed, and which of their channels
    /// are the same all over.
    /// </summary>
    public static class TextureStatistics
    {
        private const int Size = 32;

        /// <summary>The spread (max - min, 0..1) under which a channel counts as uniform: a solid placeholder, not a picture.</summary>
        private const float UniformSpread = 1f / 512f;

        private struct Stats
        {
            public Vector4 Mean, Min, Max;
        }

        private static readonly Dictionary<int, Stats> Cache = new Dictionary<int, Stats>();

        public static Vector4 Mean(UnityEngine.Texture texture) => texture == null ? Vector4.one : Get(texture).Mean;

        /// <summary>Whether a channel (0..3) of the texture has one value all over (measured on a 32x32 reduction of it).</summary>
        public static bool IsUniform(UnityEngine.Texture texture, int channel)
        {
            if (texture == null) return true;
            var stats = Get(texture);
            return stats.Max[channel] - stats.Min[channel] < UniformSpread;
        }

        private static Stats Get(UnityEngine.Texture texture)
        {
            var key = texture.GetInstanceID();
            if (Cache.TryGetValue(key, out var cached)) return cached;
            return Cache[key] = Compute(texture);
        }

        private static Stats Compute(UnityEngine.Texture texture)
        {
            if (texture.dimension != TextureDimension.Tex2D)
                return new Stats { Mean = new Vector4(0.5f, 0.5f, 0.5f, 1f), Min = Vector4.zero, Max = Vector4.one };

            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            UnityEngine.Texture2D readback = null;
            try
            {
                // The blit samples the texture (with its mip chain, so a few pixels stand for the whole texture) the way a shader does: sRGB textures arrive decoded.
                UnityEngine.Graphics.Blit(texture, target);
                RenderTexture.active = target;
                readback = new UnityEngine.Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                var sum = Vector4.zero;
                var min = Vector4.positiveInfinity;
                var max = Vector4.negativeInfinity;
                foreach (var pixel in readback.GetPixels())
                {
                    var v = new Vector4(pixel.r, pixel.g, pixel.b, pixel.a);
                    sum += v;
                    min = Vector4.Min(min, v);
                    max = Vector4.Max(max, v);
                }
                return new Stats { Mean = sum / (Size * Size), Min = min, Max = max };
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
            }
        }
    }
}
