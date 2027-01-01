using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MimesisColors
{
    /// <summary>
    /// The shape of one character model in its rest pose, with the head joint at zero, y up and +z the face.
    /// Used to run patterns around the body and to size hats.
    /// </summary>
    internal sealed class BodyGeometry
    {
        private sealed class Part
        {
            internal Mesh Mesh = null!;
            internal System.Numerics.Vector3[]? Points; // null when the game does not let us read the mesh
            internal System.Numerics.Vector2[] Uvs = Array.Empty<System.Numerics.Vector2>();
        }

        // Everyone wears the same few models, so each is read only once. Points are null if it could not be read.
        private static readonly Dictionary<Mesh, (Vector3[]? points, Vector2[] uvs)> MeshPoints = new Dictionary<Mesh, (Vector3[]?, Vector2[])>();
        private readonly Dictionary<(Renderer, int), BodyShape?> _shapes = new Dictionary<(Renderer, int), BodyShape?>();
        private readonly Dictionary<Renderer, Part> _parts = new Dictionary<Renderer, Part>();

        internal Transform? Head { get; private set; }
        internal float Top { get; private set; } = float.MinValue;
        internal float Bottom { get; private set; } = float.MaxValue;
        /// <summary>From body space to head bone space, or null if no part is attached to the head bone.</summary>
        internal Matrix4x4? BodyToHead { get; private set; }

        internal IEnumerable<System.Numerics.Vector3> Points => _parts.Values.Where(p => p.Points != null).SelectMany(p => p.Points);

        internal BodyGeometry(Transform root, Renderer[] body)
        {
            SkinnedMeshRenderer[] skins = body.OfType<SkinnedMeshRenderer>().Where(s => s != null && s.sharedMesh != null).ToArray();
            Animator animator = root.GetComponent<Animator>();
            Dictionary<string, Transform>? named = null;
            Transform? Bone(HumanBodyBones bone)
            {
                Transform? found = animator != null && animator.isActiveAndEnabled && animator.isHuman ? animator.GetBoneTransform(bone) : null;
                if (found != null || animator == null || animator.avatar == null || !animator.avatar.isHuman) return found;
                // A model that is not in the scene, or whose animator still sleeps: the avatar lists the bones by name.
                if (named == null)
                {
                    named = new Dictionary<string, Transform>();
                    ILookup<string, Transform> all = root.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
                    foreach (HumanBone human in animator.avatar.humanDescription.human)
                        if (all[human.boneName].FirstOrDefault() is Transform t) named[human.humanName.Replace(" ", "")] = t;
                }
                return named.TryGetValue(bone.ToString(), out Transform byName) ? byName : null;
            }
            Head = Bone(HumanBodyBones.Head);
            if (Head == null)
                Head = skins.SelectMany(s => s.bones).Concat(root.GetComponentsInChildren<Transform>(true))
                    .Where(b => b != null && b.name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(b => b.name.Length).FirstOrDefault();
            Transform? hips = Bone(HumanBodyBones.Hips), left = Bone(HumanBodyBones.LeftUpperArm), right = Bone(HumanBodyBones.RightUpperArm);

            Vector3 joint = Vector3.zero; // of the head, in root space
            foreach (SkinnedMeshRenderer s in skins)
                if (RestPosition(s, Head) is Vector3 at) { joint = (root.worldToLocalMatrix * s.transform.localToWorldMatrix).MultiplyPoint3x4(at); break; }

            foreach (SkinnedMeshRenderer s in skins)
            {
                Matrix4x4 toRoot = root.worldToLocalMatrix * s.transform.localToWorldMatrix;
                Matrix4x4 toBody = Matrix4x4.Translate(-joint) * toRoot;
                // The skeleton itself says which way is up and which way is right, however the model was exported.
                if (RestPosition(s, Head) is Vector3 h && RestPosition(s, hips) is Vector3 p && RestPosition(s, left) is Vector3 l && RestPosition(s, right) is Vector3 r)
                {
                    Vector3 up = (h - p).normalized, forward = Vector3.Cross(r - l, up).normalized;
                    if (up != Vector3.zero && forward != Vector3.zero)
                        toBody = Matrix4x4.Scale(Vector3.one * toRoot.MultiplyVector(up).magnitude)
                            * Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(forward, up))) * Matrix4x4.Translate(-h);
                }

                var part = _parts[s] = new Part { Mesh = s.sharedMesh };
                int bone = Array.IndexOf(s.bones, Head);
                if (BodyToHead == null && Head != null && bone >= 0 && bone < s.sharedMesh.bindposes.Length)
                    BodyToHead = s.sharedMesh.bindposes[bone] * toBody.inverse;

                if (!MeshPoints.TryGetValue(s.sharedMesh, out var raw))
                {
                    string how;
                    raw = (null, Array.Empty<Vector2>());
                    try { how = ReadPoints(s.sharedMesh, ref raw); }
                    catch (Exception e) { how = "failed, " + e.GetType().Name + ": " + e.Message; }
                    MeshPoints[s.sharedMesh] = raw;
                    ModMain.Log.Msg($"Body mesh '{s.sharedMesh.name}': {s.sharedMesh.vertexCount} points, {how}.");
                }
                if (raw.points != null)
                {
                    part.Points = Array.ConvertAll(raw.points, v => { Vector3 b = toBody.MultiplyPoint3x4(v); return new System.Numerics.Vector3(b.x, b.y, b.z); });
                    part.Uvs = Array.ConvertAll(raw.uvs, u => new System.Numerics.Vector2(u.x, u.y));
                }

                if (part.Points != null)
                    foreach (var point in part.Points) Grow(point.Y);
                else
                    for (int i = 0; i < 8; i++)
                        Grow(toBody.MultiplyPoint3x4(s.sharedMesh.bounds.center + Vector3.Scale(s.sharedMesh.bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))).y);
            }
        }

        private void Grow(float y) { Top = Mathf.Max(Top, y); Bottom = Mathf.Min(Bottom, y); }

        /// <summary>The triangles of one material, in the units patterns use. Null if the mesh cannot be read.</summary>
        internal BodyShape? ShapeOf(Renderer renderer, int slot)
        {
            if (!_shapes.TryGetValue((renderer, slot), out BodyShape? shape)) _shapes[(renderer, slot)] = shape = ReadShape(renderer, slot);
            return shape;
        }

        private BodyShape? ReadShape(Renderer renderer, int slot)
        {
            float height = Top - Bottom;
            if (!_parts.TryGetValue(renderer, out Part part) || part.Points == null || part.Mesh == null || !(height > 0f)) return null;
            int[] triangles = ReadTriangles(part.Mesh, Mathf.Min(slot, part.Mesh.subMeshCount - 1));
            if (part.Uvs.Length != part.Points.Length) return null;
            if (triangles.Length == 0 || triangles.Any(i => i < 0 || i >= part.Points.Length)) return null;
            return new BodyShape
            {
                Positions = Array.ConvertAll(part.Points, p => new System.Numerics.Vector3(p.X, p.Y - Bottom, p.Z) / height),
                Uvs = part.Uvs,
                Triangles = triangles,
            };
        }

        private static Vector3? RestPosition(SkinnedMeshRenderer skin, Transform? bone)
        {
            int index = bone != null ? Array.IndexOf(skin.bones, bone) : -1;
            Matrix4x4[] rest = skin.sharedMesh.bindposes;
            return index >= 0 && index < rest.Length ? (Vector3?)rest[index].inverse.GetColumn(3) : null;
        }

        private static string ReadPoints(Mesh mesh, ref (Vector3[]?, Vector2[]) result)
        {
            string how = "readable";
            Vector3[] points;
            Vector2[] uvs;
            if (mesh.isReadable)
            {
                points = mesh.vertices;
                var list = new List<Vector2>();
                mesh.GetUVs(0, list);
                uvs = list.ToArray();
            }
            else
            {
                // The game keeps most meshes on the graphics card only, so fetch them from there.
                how = "read from the graphics card";
                points = Array.ConvertAll(ReadAttribute(mesh, VertexAttribute.Position, 3), v => (Vector3)v);
                uvs = Array.ConvertAll(ReadAttribute(mesh, VertexAttribute.TexCoord0, 2), v => (Vector2)v);
            }
            if (points.Length == 0 || uvs.Length != points.Length) return "without texture coordinates";

            // Make sure this really is the mesh and not empty memory.
            var found = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 p in points) found.Encapsulate(p);
            float size = mesh.bounds.size.magnitude;
            if (!(size > 0f) || !((found.size - mesh.bounds.size).magnitude < size * 0.3f)) return "but the points did not match the model";

            result = (points, uvs);
            return how;
        }

        private static Vector4[] ReadAttribute(Mesh mesh, VertexAttribute attribute, int parts)
        {
            if (!mesh.HasVertexAttribute(attribute)) return Array.Empty<Vector4>();
            VertexAttributeFormat format = mesh.GetVertexAttributeFormat(attribute);
            int unit = format == VertexAttributeFormat.Float32 ? 4 : format == VertexAttributeFormat.Float16 ? 2 : throw new NotSupportedException(attribute + " is " + format);
            int stream = mesh.GetVertexAttributeStream(attribute), stride = mesh.GetVertexBufferStride(stream), offset = mesh.GetVertexAttributeOffset(attribute);
            var bytes = new byte[mesh.vertexCount * stride];
            using (GraphicsBuffer buffer = mesh.GetVertexBuffer(stream)) buffer.GetData(bytes);

            var result = new Vector4[mesh.vertexCount];
            for (int i = 0; i < result.Length; i++)
                for (int k = 0; k < parts; k++)
                {
                    int at = i * stride + offset + k * unit;
                    result[i][k] = unit == 4 ? BitConverter.ToSingle(bytes, at) : Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, at));
                }
            return result;
        }

        private static int[] ReadTriangles(Mesh mesh, int index)
        {
            SubMeshDescriptor part = mesh.GetSubMesh(index);
            if (part.topology != MeshTopology.Triangles) return Array.Empty<int>();
            if (mesh.isReadable) return mesh.GetTriangles(index, true);
            using GraphicsBuffer buffer = mesh.GetIndexBuffer();
            var result = new int[part.indexCount];
            if (mesh.indexFormat == IndexFormat.UInt16)
            {
                var all = new byte[buffer.count * buffer.stride];
                buffer.GetData(all);
                for (int i = 0; i < result.Length; i++) result[i] = BitConverter.ToUInt16(all, (part.indexStart + i) * 2) + part.baseVertex;
            }
            else
            {
                buffer.GetData(result, 0, part.indexStart, part.indexCount);
                for (int i = 0; i < result.Length; i++) result[i] += part.baseVertex;
            }
            return result;
        }
    }
}
