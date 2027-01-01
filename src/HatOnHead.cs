using System;
using System.Collections.Generic;
using System.Linq;
using Mimic.Actors;
using UnityEngine;
using UnityEngine.Rendering;

namespace MimesisColors
{
    /// <summary>Puts a hat on one character's head bone and keeps it as visible as the body.</summary>
    internal sealed class HatOnHead
    {
        private struct Fit
        {
            internal Transform Head;
            internal float Length;       // front to back, compared to the width
            internal Vector3 Position;   // of the hat band, in head bone space
            internal Quaternion Rotation;
            internal float Radius;       // head radius, in head bone space
        }

        // Cameras closer than this are looking out of the head. Others need a tighter limit, so that
        // someone standing right in front of you keeps their hat, but spectating them still works.
        private const float OwnHeadDistance = 0.55f, OtherHeadDistance = 0.25f;

        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, int[]> Parts = new Dictionary<string, int[]>(); // color of each submesh
        private static readonly Dictionary<int, Material> HatMaterials = new Dictionary<int, Material>();
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private static Shader? _shader;
        private static Texture2D? _grime;

        private static readonly HashSet<HatOnHead> OnHeads = new HashSet<HatOnHead>();

        private ProtoActor? _actor;
        private Transform? _root;
        private Fit? _fit;
        private MeshRenderer? _hat;
        private Look _worn;

        internal void Remove()
        {
            if (_hat != null) UnityEngine.Object.Destroy(_hat.gameObject);
            _hat = null;
            OnHeads.Remove(this);
        }

        internal void Apply(ProtoActor? actor, Transform root, Renderer[] body, BodyGeometry geometry, Look look)
        {
            if (root != _root)
            {
                Remove();
                _root = root;
                _fit = null;
            }

            Hat? hat = look.Hat.Length > 0 ? Hat.Find(look.Hat) : null;
            if (hat == null || body.Length == 0) { Remove(); return; }

            look = look with { Body = null, Parts = "", Pattern = "", PatternColor = null, PatternOpacity = 100, Patterns = "" }; // these do not concern the hat
            if (_hat == null || _worn != look)
            {
                _fit ??= Measure(root, geometry);
                if (_fit == null) return;
                PutOn(hat, look, _fit.Value, body);
                _worn = look;
            }

            _actor = actor;
            if (actor == null) return; // the preview

            // The game hides bodies while dead, spectating, invisible and so on.
            bool visible = !actor.isMaterialInvisible && body.Any(r => r != null && r.enabled && r.gameObject.activeInHierarchy);
            if (_hat!.enabled != visible) _hat.enabled = visible;
        }

        /// <summary>
        /// Seen from inside the head, a hat would only block the view. Decided anew for every camera about to draw:
        /// in splitscreen the other half must still show it.
        /// </summary>
        internal static void HideFrom(Camera camera)
        {
            Vector3 eye = camera.transform.position;
            bool second = camera != Camera.main; // such as player 2's eyes in splitscreen
            foreach (HatOnHead worn in OnHeads)
            {
                if (worn._hat == null || worn._actor == null || worn._fit == null || worn._fit.Value.Head == null) continue;
                float near = second || worn._actor.AmIAvatar() ? OwnHeadDistance : OtherHeadDistance;
                bool inside = (eye - worn._fit.Value.Head.position).sqrMagnitude < near * near;
                ShadowCastingMode shadows = inside ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                if (worn._hat.shadowCastingMode != shadows) worn._hat.shadowCastingMode = shadows;
            }
        }

        private void PutOn(Hat hat, Look look, Fit fit, Renderer[] body)
        {
            if (_hat == null || _worn.Hat != hat.Id)
            {
                Remove();
                var go = new GameObject("MimesisColors hat") { layer = body[0].gameObject.layer };
                go.AddComponent<MeshFilter>().sharedMesh = MeshOf(hat);
                _hat = go.AddComponent<MeshRenderer>();
                _hat.renderingLayerMask = body[0].renderingLayerMask;
                // Unity's GPU-driven drawing would settle once per frame who sees it, not per camera. It skips what has a property block.
                var block = new MaterialPropertyBlock();
                block.SetFloat("_MimesisHat", 1f);
                _hat.SetPropertyBlock(block);
                go.transform.SetParent(fit.Head, false);
                OnHeads.Add(this);
            }
            _hat.sharedMaterials = PartsOf(hat).Select(c => MaterialOf(c == HatMesh.Main ? look.HatColor ?? hat.Color : c, body[0])).ToArray();

            float size = fit.Radius * (1f + look.HatSize * 0.06f);
            Transform t = _hat.transform;
            t.localRotation = fit.Rotation;
            t.localPosition = fit.Position + fit.Rotation * new Vector3(0f, look.HatUp * 0.08f, look.HatForward * 0.06f) * fit.Radius;
            t.localScale = new Vector3(size, size, size * fit.Length);
        }

        private static int[] PartsOf(Hat hat)
        {
            MeshOf(hat);
            return Parts[hat.Id];
        }

        private static Mesh MeshOf(Hat hat)
        {
            if (Meshes.TryGetValue(hat.Id, out Mesh mesh) && mesh != null) return mesh;
            HatMesh shape = hat.Build();
            mesh = new Mesh { name = "MimesisColors " + hat.Id, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(shape.Vertices.ConvertAll(v => new Vector3(v.X, v.Y, v.Z)));
            mesh.SetNormals(shape.Normals.ConvertAll(v => new Vector3(v.X, v.Y, v.Z)));
            mesh.SetUVs(0, shape.Vertices.ConvertAll(v => new Vector2(v.X * 0.23f + v.Z * 0.17f, v.Y * 0.25f + (v.X - v.Z) * 0.08f)));
            mesh.subMeshCount = shape.Triangles.Count;
            int i = 0;
            foreach (List<int> triangles in shape.Triangles.Values) mesh.SetTriangles(triangles, i++);
            mesh.RecalculateBounds();
            Parts[hat.Id] = shape.Triangles.Keys.ToArray();
            return Meshes[hat.Id] = mesh;
        }

        private static Material MaterialOf(int rgb, Renderer body)
        {
            if (HatMaterials.TryGetValue(rgb, out Material material) && material != null) return material;
            if (_shader == null)
            {
                // The standard lit shader may be missing from the game; the character's own always works there.
                _shader = Shader.Find("Universal Render Pipeline/Lit");
                if (_shader == null || !_shader.isSupported) _shader = body.sharedMaterial.shader;
                ModMain.Log.Msg($"Hats use shader '{_shader.name}'.");
            }
            material = new Material(_shader) { name = "MimesisColors hat", hideFlags = HideFlags.HideAndDontSave };
            Color color = ActorLook.ToColor(rgb);
            foreach (string name in new[] { "_BaseColor", "_Color", "_MainColor" }) if (material.HasProperty(name)) material.SetColor(name, color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (rgb >= HatMesh.Glow)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 1.4f);
            }
            else
            {
                foreach (string name in new[] { "_BaseMap", "_MainTex" }) if (material.HasProperty(name)) material.SetTexture(name, GrimeTexture());
            }
            return HatMaterials[rgb] = material;
        }

        /// <summary>Faint blotches, so hats look as worn and hand-painted as the rest of the game.</summary>
        private static Texture2D GrimeTexture()
        {
            if (_grime != null) return _grime;
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)(255f * (0.72f + 0.28f * Pattern.Grime(new System.Numerics.Vector3(i % size, i / size, 0f) * (4f / size))));
                pixels[i] = new Color32(v, v, v, 255);
            }
            _grime = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "MimesisColors grime", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Mirror };
            _grime.SetPixels32(pixels);
            _grime.Apply(true, true);
            return _grime;
        }

        /// <summary>Works out where the head is from the model's rest pose, so any body shape gets a fitting hat.</summary>
        private static Fit? Measure(Transform root, BodyGeometry geometry)
        {
            Transform? head = geometry.Head;
            if (head == null) { Report(root, "no head bone found, so no hat"); return null; }

            Fit fit = default;
            string how = "measured";
            HeadFit? size = null;
            if (geometry.BodyToHead is Matrix4x4 toHead)
            {
                size = HeadFit.Measure(geometry.Points);
                if (size == null) { how = "guessed from body size"; size = HeadFit.Guess(geometry.Top, geometry.Top - geometry.Bottom); }
                if (size is HeadFit s)
                {
                    Vector3 up = toHead.MultiplyVector(Vector3.up);
                    fit.Position = toHead.MultiplyPoint3x4(new Vector3(0f, s.Band, s.Forward));
                    fit.Rotation = Quaternion.LookRotation(toHead.MultiplyVector(Vector3.forward), up);
                    fit.Radius = up.magnitude * s.Radius;
                    fit.Length = s.Length;
                }
            }

            // The rest pose must roughly agree with how the character stands right now.
            if (size == null || !(fit.Radius > 0f) || float.IsInfinity(fit.Position.sqrMagnitude) || Vector3.Dot(head.rotation * fit.Rotation * Vector3.up, root.up) < 0.3f)
            {
                how = size == null ? "guessed from current pose" : "guessed from current pose, rest pose disagreed";
                fit = new Fit
                {
                    Position = head.InverseTransformPoint(head.position + root.up * 0.24f + root.forward * 0.02f),
                    Rotation = Quaternion.Inverse(head.rotation) * root.rotation,
                    Radius = 0.14f / Mathf.Max(1e-4f, Mathf.Abs(head.lossyScale.y)),
                    Length = 1.1f,
                };
            }
            fit.Head = head;
            Report(root, $"head bone '{head.name}', radius {fit.Radius * Mathf.Abs(head.lossyScale.y):0.000} m, {how}");
            return fit;
        }

        private static void Report(Transform root, string text)
        {
            if (Reported.Add(root.name + text)) ModMain.Log.Msg($"Hat fit for {root.name}: {text}");
        }
    }
}
