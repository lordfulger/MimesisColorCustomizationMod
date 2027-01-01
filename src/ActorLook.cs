using System.Collections.Generic;
using System.Linq;
using Mimic.Actors;
using Mimic.Animation;
using Mimic.Character;
using UnityEngine;
using UnityEngine.Rendering;

namespace MimesisColors
{
    /// <summary>Dresses one character. Uses property blocks only, so the game's own materials are never modified.</summary>
    internal sealed class ActorLook
    {
        private struct Slot
        {
            internal Material? Material;
            internal Color Color;
            internal Texture? Texture;
            internal bool Dressed;
        }

        private struct Props // property ids, 0 if the shader has none
        {
            internal int Color, Texture;
        }

        private static readonly string[] ColorNames = { "_BaseColor", "_Color", "_MainColor" };
        private static readonly string[] TextureNames =
            { "_BaseMap", "_BaseColorMap", "_BaseTexture", "_BaseTex", "_MainTex", "_MainTexture", "_AlbedoMap", "_Albedo", "_DiffuseMap", "_Diffuse" };
        private static readonly Dictionary<Shader, Props> ShaderProps = new Dictionary<Shader, Props>();
        private static readonly List<Material> Materials = new List<Material>();
        private static MaterialPropertyBlock? _block;

        /// <summary>Null for the preview in the panel.</summary>
        internal readonly ProtoActor? Actor;
        internal readonly bool IsMimic;
        internal readonly MimicIdentity Identity = new MimicIdentity();

        private Transform? _root;
        private Renderer[] _renderers = System.Array.Empty<Renderer>();
        private Slot[][] _slots = System.Array.Empty<Slot[]>();
        private PuppetPersonViewModeSwitcher? _firstPerson;
        private BodyGeometry? _geometry;
        private readonly HatOnHead _hat = new HatOnHead();

        internal ActorLook(ProtoActor? actor)
        {
            Actor = actor;
            IsMimic = actor != null && actor.ActorType == ReluProtocol.Enum.ActorType.Monster && actor.IsMimic();
        }

        internal void Remove() => _hat.Remove();

        internal void Apply(Look look)
        {
            PuppetScript? puppet = Actor?.puppet;
            // The puppet lists its own body parts when it wakes up, before any held items are attached.
            if (puppet != null) Apply(puppet.transform, puppet._renderers ?? System.Array.Empty<Renderer>(), look);
        }

        internal void Apply(Transform root, Renderer[] body, Look look)
        {
            if (root != _root)
            {
                _root = root;
                _renderers = body.Where(r => r is SkinnedMeshRenderer).ToArray();
                _slots = new Slot[_renderers.Length][];
                _geometry = null;
                _firstPerson = root.GetComponentInChildren<PuppetPersonViewModeSwitcher>(true);
            }

            if (_geometry == null && look != Look.Original) _geometry = new BodyGeometry(root, _renderers);

            for (int r = 0; r < _renderers.Length; r++)
            {
                Renderer renderer = _renderers[r];
                if (renderer == null) continue;
                renderer.GetSharedMaterials(Materials);
                if (_slots[r] == null || _slots[r].Length != Materials.Count)
                {
                    if (_slots[r] != null)
                        for (int i = 0; i < Materials.Count; i++) renderer.SetPropertyBlock(null, i);
                    _slots[r] = new Slot[Materials.Count];
                }
                for (int i = 0; i < Materials.Count; i++) ApplySlot(renderer, i, ShownMaterial(renderer, Materials[i]), look, ref _slots[r][i]);
            }
            if (_geometry != null) _hat.Apply(Actor, root, _renderers, _geometry, look);
        }

        /// <summary>
        /// Your own head only casts a shadow, with a material that has nothing to paint on. SplitScreen gives it the body's
        /// material while it draws player 2's half, so it is dressed for that one. Your own view ignores it.
        /// </summary>
        private Material ShownMaterial(Renderer renderer, Material material)
        {
            if (_firstPerson == null || _firstPerson.headRenderer != renderer || _firstPerson.headlessRenderer == null) return material;
            int texture = material != null ? PropsOf(material).Texture : 0;
            return texture != 0 && material!.GetTexture(texture) != null ? material : _firstPerson.headlessRenderer.sharedMaterial;
        }

        private void ApplySlot(Renderer renderer, int index, Material material, Look look, ref Slot slot)
        {
            bool painted = look.Body.HasValue || Pattern.Find(look.Pattern) != null || look.Parts.Length > 0 || look.Patterns.Length > 0;
            Props props = material != null && painted ? PropsOf(material) : default;
            Texture? original = props.Texture != 0 ? material!.GetTexture(props.Texture) : null;
            Texture? texture = original is Texture2D ? PatternTextures.Get(original, _geometry!, renderer, index, look, out _) : null;
            if (props.Color == 0 || (texture == null && !look.Body.HasValue))
            {
                if (slot.Dressed) renderer.SetPropertyBlock(null, index);
                slot = default;
                return;
            }

            // Everything is multiplied by the game's current color, so contamination still visibly darkens the character.
            Color color = material!.GetColor(props.Color);
            if (texture == null) color *= ToColor(look.Body!.Value); // nothing to paint on, or that failed
            if (slot.Dressed && slot.Material == material && slot.Color == color && slot.Texture == texture) return;

            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(props.Color, color);
            if (texture != null) _block.SetTexture(props.Texture, texture);
            renderer.SetPropertyBlock(_block, index);
            slot = new Slot { Material = material, Color = color, Texture = texture, Dressed = true };
        }

        internal static Color ToColor(int rgb)
        {
            // Pure black would make a player almost invisible in the dark, so keep a little light.
            const float floor = 0.08f;
            return new Color(
                Mathf.Max(floor, ((rgb >> 16) & 255) / 255f),
                Mathf.Max(floor, ((rgb >> 8) & 255) / 255f),
                Mathf.Max(floor, (rgb & 255) / 255f), 1f);
        }

        private static Props PropsOf(Material material)
        {
            Shader shader = material.shader;
            if (ShaderProps.TryGetValue(shader, out Props found)) return found;

            var colors = new List<string>();
            var textures = new List<string>();
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                ShaderPropertyType type = shader.GetPropertyType(i);
                if (type == ShaderPropertyType.Color) colors.Add(shader.GetPropertyName(i));
                else if (type == ShaderPropertyType.Texture) textures.Add(shader.GetPropertyName(i));
            }
            string? color = ColorNames.FirstOrDefault(colors.Contains);
            string? texture = TextureNames.FirstOrDefault(n => textures.Contains(n) && material.GetTexture(n) != null)
                ?? TextureNames.FirstOrDefault(textures.Contains);
            static int Id(string? name) => name != null ? Shader.PropertyToID(name) : 0;
            found = new Props { Color = Id(color), Texture = Id(texture) };
            ShaderProps[shader] = found;
            ModMain.Log.Msg($"Shader '{shader.name}' (material '{material.name}'): color={color ?? "none"}, texture={texture ?? "none"}" +
                            $" | colors: {string.Join(" ", colors)} | textures: {string.Join(" ", textures)}");
            return found;
        }
    }
}
