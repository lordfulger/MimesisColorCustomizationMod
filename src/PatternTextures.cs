using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace MimesisColors
{
    /// <summary>
    /// Body textures in the chosen colors and pattern. A small draft is painted on the spot, so a choice shows in the same
    /// frame. Once the choice has stood for a moment, a sharp one is painted on other threads and takes its place.
    /// </summary>
    internal static class PatternTextures
    {
        private const float KeepSeconds = 30f, KeepDraftSeconds = 1f, SharpenAfter = 0.12f;
        private const int MaxJobs = 3;

        private sealed class Painted
        {
            internal Texture2D? Draft, Sharp;
            internal Task<byte[]>? Job;
            internal float AskedAt, UsedAt;
            internal bool Failed;
        }

        private sealed class Prepared<T>
        {
            internal Task<T> Job = null!;
            internal float UsedAt;
        }

        private static readonly Dictionary<(Texture, Mesh, int, Look), Painted> Cache = new Dictionary<(Texture, Mesh, int, Look), Painted>();
        // Neither depends on the chosen colors, so changing a color does not need this work again.
        private static readonly Dictionary<(Mesh, int, (string, int), int, int), Prepared<byte[]>> Masks = new Dictionary<(Mesh, int, (string, int), int, int), Prepared<byte[]>>();
        private static readonly Dictionary<(Texture, bool), Prepared<PaintBase>> Bases = new Dictionary<(Texture, bool), Prepared<PaintBase>>();
        private static int _uploadedInFrame = -1;
        private static Task _lastMask = Task.CompletedTask;

        /// <summary>The texture to wear right now, or null if painting failed.</summary>
        internal static Texture2D? Get(Texture source, BodyGeometry geometry, Renderer renderer, int slot, Look look, out bool failed)
        {
            Mesh mesh = ((SkinnedMeshRenderer)renderer).sharedMesh;
            // Only what shows on the body, so that a new hat does not repaint it.
            bool patterned = Pattern.Find(look.Pattern) != null;
            look = Look.Original with
            {
                Body = look.Body, Parts = look.Parts, Patterns = look.Patterns,
                Pattern = patterned ? look.Pattern : "", PatternColor = patterned ? look.PatternColor : null, PatternOpacity = patterned ? look.PatternOpacity : 100,
            };
            var key = (source, mesh, slot, look);
            float now = Time.unscaledTime;
            if (!Cache.TryGetValue(key, out Painted painted))
            {
                Cache[key] = painted = new Painted { AskedAt = now, Failed = true };
                PaintBase small = Base(true).GetAwaiter().GetResult();
                var masks = PatternPainter.MasksOf(look).ToDictionary(m => m, m => Mask(m, small.Width, small.Height, true).GetAwaiter().GetResult());
                painted.Draft = GrayTextures.Upload(source, small.Width, small.Height, PatternPainter.Colorize(small, masks, look));
                painted.Failed = false;
            }
            painted.UsedAt = now;

            if (painted.Job == null && painted.Sharp == null && !painted.Failed && now - painted.AskedAt > SharpenAfter && Cache.Values.Count(p => p.Job != null) < MaxJobs)
            {
                Task<PaintBase> full = Base(false);
                GrayTextures.Pixels size = GrayTextures.PixelsOf(source, false);
                var masks = PatternPainter.MasksOf(look).ToDictionary(m => m, m => Mask(m, size.Width, size.Height, false));
                painted.Job = Task.Run(async () =>
                {
                    var ready = new Dictionary<(string, int), byte[]>();
                    foreach (var mask in masks) ready[mask.Key] = await mask.Value.ConfigureAwait(false);
                    return PatternPainter.Colorize(await full.ConfigureAwait(false), ready, look);
                });
            }
            if (painted.Job != null && painted.Job.IsCompleted && _uploadedInFrame != Time.frameCount)
            {
                Task<byte[]> job = painted.Job;
                painted.Job = null;
                _uploadedInFrame = Time.frameCount;
                painted.Failed = job.IsFaulted;
                if (job.IsFaulted) ModMain.Log.Error($"Could not paint patterns '{look.Pattern}' '{look.Patterns}': {job.Exception?.InnerException}");
                else
                {
                    GrayTextures.Pixels size = GrayTextures.PixelsOf(source, false);
                    painted.Sharp = GrayTextures.Upload(source, size.Width, size.Height, job.Result);
                }
            }
            failed = painted.Failed && painted.Draft == null;
            return painted.Sharp != null ? painted.Sharp : painted.Draft;

            // The sharp one leaves some processor cores to the game.
            int Workers(bool rightNow) => rightNow ? Environment.ProcessorCount : Math.Max(1, Environment.ProcessorCount / 2);

            Task<T> Run<T>(Func<T> work, bool rightNow) => rightNow ? Task.FromResult(work()) : Task.Run(work);

            BodyShape? Shape()
            {
                try { return geometry.ShapeOf(renderer, slot); }
                catch (Exception e)
                {
                    ModMain.Log.Warning($"The body's triangles could not be read, so patterns are laid flat: {e.Message}");
                    return null;
                }
            }

            Task<PaintBase> Base(bool rightNow)
            {
                var baseKey = (source, rightNow);
                if (!Bases.TryGetValue(baseKey, out Prepared<PaintBase> found) || found.Job.IsFaulted)
                {
                    GrayTextures.Pixels pixels = GrayTextures.PixelsOf(source, rightNow);
                    byte[]? pieces = BodyParts.Map(pixels.Rgba, pixels.Width, pixels.Height);
                    if (pieces == null && !rightNow) ModMain.Log.Warning($"Texture '{source.name}' is not the one the clothing map was made for, so only the whole outfit can be colored.");
                    Bases[baseKey] = found = new Prepared<PaintBase> { Job = Run(() => new PaintBase(pixels.Rgba, pixels.Width, pixels.Height, pieces), rightNow) };
                }
                found.UsedAt = now;
                return found.Job;
            }

            Task<byte[]> Mask((string Pattern, int Piece) which, int width, int height, bool rightNow)
            {
                var maskKey = (mesh, slot, which, width, height);
                if (!Masks.TryGetValue(maskKey, out Prepared<byte[]> found) || found.Job.IsFaulted)
                {
                    Pattern pattern = Pattern.Find(which.Pattern)!;
                    BodyShape? shape = Shape();
                    if (shape != null && which.Piece >= 0) shape = PatternPainter.Fit(shape, Base(true).GetAwaiter().GetResult(), which.Piece);
                    byte[] Work() => PatternPainter.Mask(pattern, shape, width, height, Workers(rightNow));
                    // Every piece may have its own pattern. Sharp ones are painted one after another, to leave the game its share.
                    Task<byte[]> job = rightNow ? Task.FromResult(Work()) : _lastMask.ContinueWith(_ => Work(), TaskScheduler.Default);
                    if (!rightNow) _lastMask = job;
                    Masks[maskKey] = found = new Prepared<byte[]> { Job = job };
                }
                found.UsedAt = now;
                return found.Job;
            }
        }

        internal static void DropUnused()
        {
            float now = Time.unscaledTime;
            foreach (var old in Cache.Where(p => p.Value.Job == null && now - p.Value.UsedAt > (p.Value.Sharp != null ? KeepSeconds : KeepDraftSeconds)).ToList())
            {
                Cache.Remove(old.Key);
                if (old.Value.Draft != null) UnityEngine.Object.Destroy(old.Value.Draft);
                if (old.Value.Sharp != null) UnityEngine.Object.Destroy(old.Value.Sharp);
            }
            foreach (var old in Masks.Where(p => p.Value.Job.IsCompleted && now - p.Value.UsedAt > 2 * KeepSeconds).ToList()) Masks.Remove(old.Key);
            foreach (var old in Bases.Where(p => p.Value.Job.IsCompleted && now - p.Value.UsedAt > 2 * KeepSeconds).ToList()) Bases.Remove(old.Key);
        }
    }
}
