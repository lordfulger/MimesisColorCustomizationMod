using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MimesisColors
{
    /// <summary>Reads the character textures and makes new ones like them.</summary>
    internal static class GrayTextures
    {
        internal sealed class Pixels
        {
            internal int Width, Height;
            internal byte[] Rgba = Array.Empty<byte>();
        }

        private const int MaxSize = 1024, SmallSize = 256;
        private static readonly Dictionary<(Texture texture, bool small), Pixels> PixelCache = new Dictionary<(Texture, bool), Pixels>();

        internal static Pixels PixelsOf(Texture source, bool small)
        {
            if (PixelCache.TryGetValue((source, small), out Pixels pixels)) return pixels;
            int max = small ? SmallSize : MaxSize;
            int width = Mathf.Min(source.width, max), height = Mathf.Min(source.height, max);
            RenderTexture previous = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                byte[] rgba = copy.GetRawTextureData();
                pixels = new Pixels { Width = width, Height = height, Rgba = rgba };
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(copy);
            }
            return PixelCache[(source, small)] = pixels;
        }

        /// <summary>Makes a texture from RGBA pixels that behaves like the one it replaces.</summary>
        internal static Texture2D Upload(Texture source, int width, int height, byte[] rgba)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, false)
            {
                name = source.name + " (MimesisColors)",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = source.wrapMode,
                filterMode = source.filterMode,
                anisoLevel = source.anisoLevel,
            };
            texture.SetPixelData(rgba, 0);
            texture.Apply(true, true);
            return texture;
        }

        internal static void DropUnloaded()
        {
            foreach (var dead in PixelCache.Keys.Where(k => k.texture == null).ToList()) PixelCache.Remove(dead);
        }
    }
}
