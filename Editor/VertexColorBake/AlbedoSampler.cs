using UnityEngine;
using System.Collections.Generic;

namespace UnityToRebelFork.VertexColorBake
{
    /// <summary>
    /// Reads the albedo of a material (its texture times its tint) at a UV, in the colour space the shaders work in (linear in a linear project): the colour a vertex gets when the texture is baked into
    /// vertex colours. A material without an albedo texture is a constant colour.
    /// </summary>
    public sealed class AlbedoSampler
    {
        private static readonly string[] TextureNames = { "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo", "_DiffuseMap" };
        private static readonly string[] ColorNames = { "_BaseColor", "_Color", "_Tint" };

        private static readonly Dictionary<int, (Color[] Pixels, int Width, int Height)> TextureCache = new Dictionary<int, (Color[], int, int)>();

        private readonly Color[] _pixels;
        private readonly int _width;
        private readonly int _height;
        private readonly bool _repeat;
        private readonly Vector2 _scale = Vector2.one;
        private readonly Vector2 _offset = Vector2.zero;
        private readonly Color _tint = Color.white;

        public bool HasTexture => _pixels != null;

        public AlbedoSampler(Material material, int maxTextureSize)
        {
            if (material == null) return;

            foreach (var name in ColorNames)
            {
                if (!material.HasProperty(name)) continue;
                _tint = ToWorkingSpace(material.GetColor(name));
                break;
            }

            foreach (var name in TextureNames)
            {
                if (!material.HasProperty(name)) continue;
                var texture = material.GetTexture(name);
                if (texture == null) continue;
                var read = Read(texture, maxTextureSize);
                if (read.Pixels == null) continue;
                _pixels = read.Pixels;
                _width = read.Width;
                _height = read.Height;
                _repeat = texture.wrapMode != TextureWrapMode.Clamp;
                _scale = material.GetTextureScale(name);
                _offset = material.GetTextureOffset(name);
                break;
            }
        }

        /// <summary>The colour of the material at the UV: the texel (bilinear), multiplied by the tint.</summary>
        public Color Sample(Vector2 uv)
        {
            if (_pixels == null) return _tint;

            var u = uv.x * _scale.x + _offset.x;
            var v = uv.y * _scale.y + _offset.y;
            var x = u * _width - 0.5f;
            var y = v * _height - 0.5f;
            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            var fx = x - x0;
            var fy = y - y0;
            var c00 = Texel(x0, y0);
            var c10 = Texel(x0 + 1, y0);
            var c01 = Texel(x0, y0 + 1);
            var c11 = Texel(x0 + 1, y0 + 1);
            var color = Color.Lerp(Color.Lerp(c00, c10, fx), Color.Lerp(c01, c11, fx), fy);
            return new Color(color.r * _tint.r, color.g * _tint.g, color.b * _tint.b, color.a * _tint.a);
        }

        private Color Texel(int x, int y)
        {
            if (_repeat)
            {
                x = ((x % _width) + _width) % _width;
                y = ((y % _height) + _height) % _height;
            }
            else
            {
                x = Mathf.Clamp(x, 0, _width - 1);
                y = Mathf.Clamp(y, 0, _height - 1);
            }
            return _pixels[y * _width + x];
        }

        /// <summary>Inspector colours are gamma values; a linear project's shaders work in linear space.</summary>
        public static Color ToWorkingSpace(Color color) => QualityColorSpace.IsLinear ? color.linear : color;

        /// <summary>
        /// The pixels of a texture, decoded the way a shader reads them (an sRGB texture arrives as linear values in a linear project), whether or not the texture is readable: the blit goes through the GPU.
        /// </summary>
        private static (Color[] Pixels, int Width, int Height) Read(Texture texture, int maxSize)
        {
            var key = texture.GetInstanceID() ^ (maxSize << 20);
            if (TextureCache.TryGetValue(key, out var cached)) return cached;

            (Color[], int, int) result = (null, 0, 0);
            if (texture.dimension == UnityEngine.Rendering.TextureDimension.Tex2D)
            {
                var width = Mathf.Min(texture.width, maxSize);
                var height = Mathf.Min(texture.height, maxSize);
                var previous = RenderTexture.active;
                var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                Texture2D readback = null;
                try
                {
                    Graphics.Blit(texture, target);
                    RenderTexture.active = target;
                    readback = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true);
                    readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    var pixels = readback.GetPixels();
                    if (!QualityColorSpace.IsLinear)
                        for (var i = 0; i < pixels.Length; i++) pixels[i] = pixels[i].gamma;
                    result = (pixels, width, height);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(target);
                    if (readback != null) Object.DestroyImmediate(readback);
                }
            }
            TextureCache[key] = result;
            return result;
        }

        public static void ClearCache() => TextureCache.Clear();
    }

    internal static class QualityColorSpace
    {
        public static bool IsLinear => UnityEditor.PlayerSettings.colorSpace == ColorSpace.Linear;
    }
}
