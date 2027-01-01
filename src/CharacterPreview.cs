using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MimesisColors
{
    /// <summary>
    /// Films a copy of the crew model for the panel. Your own body in the game is a first-person one, so this uses the
    /// model that others see. Only its shape, bones and animation are copied, none of the game's scripts. The studio is
    /// the game's own (CustomRenderTargetManager): far above the level, on a layer of its own.
    /// </summary>
    internal sealed class CharacterPreview
    {
        /// <summary>The full crew model, the one others see.</summary>
        private static GameObject? CrewPrefab
        {
            get
            {
                if (Hub.s == null || Hub.s.tableman == null || Hub.s.tableman.monsterPuppet == null) return null;
                string? name = Hub.s.dataman?.ExcelDataManager?.GetPlayerInfo(1)?.TppPuppetName;
                return name != null ? Hub.s.tableman.monsterPuppet.FindRow(name)?.prefab : null;
            }
        }

        private const int PixelWidth = 660, PixelHeight = 1564; // the panel's box, twice as fine
        private const float Distance = 4.5f, Interval = 0.05f;

        private RTSetHandle? _studio;
        private GameObject? _model;
        private Transform? _head;
        private Renderer[] _body = Array.Empty<Renderer>();
        private ActorLook? _look;
        private Look _worn;
        private float _nextTry, _nextDress;
        private bool _broken;

        internal Texture? Texture => _studio != null && _studio.IsValid && _model != null ? _studio.Texture : null;

        internal void Update(Look look, float turn, float zoom)
        {
            if (_broken) return;
            try
            {
                if (Texture == null)
                {
                    if (Time.unscaledTime < _nextTry) return;
                    _nextTry = Time.unscaledTime + 1f;
                    Close();
                    if (!Open()) return;
                }

                _model!.transform.localRotation = Quaternion.Euler(0f, 180f + turn, 0f);
                Aim(zoom);
                if (look == _worn && Time.unscaledTime < _nextDress) return;
                _worn = look;
                _nextDress = Time.unscaledTime + Interval;
                _look!.Apply(_model.transform, _body, look);
                foreach (Transform t in _studio!.Content.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _studio._layer;
                // The game gives this layer its own light group; ours are ordinary lights, so use the ordinary group.
                foreach (Renderer r in _studio.Content.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = 1u;
            }
            catch (Exception e)
            {
                _broken = true; // the rest of the panel works without it
                ModMain.Log.Error($"The character preview is off: {e}");
                Close();
            }
        }

        internal void Close()
        {
            _look?.Remove();
            _look = null;
            if (_studio != null)
            {
                if (Hub.s != null && Hub.s.crtman != null) Hub.s.crtman.ReleaseSet(_studio);
                if (_studio.IsRootAlive) _studio.Dispose();
            }
            _studio = null;
            _model = null;
            _head = null;
        }

        private bool Open()
        {
            GameObject? prefab = CrewPrefab;
            if (prefab == null || Hub.s.crtman == null) return false;

            _studio = Hub.s.crtman.CreateSet(new RTSetDesc
            {
                Width = PixelWidth, Height = PixelHeight, DepthBits = 24, Format = RenderTextureFormat.ARGB32,
                ClearColor = new Color(0.10f, 0.085f, 0.105f), FieldOfView = 30f, Continuous = true, DebugName = "MimesisColors",
            });
            if (_studio == null) throw new InvalidOperationException("the game could not make a picture for it");

            _model = Copy(prefab, _studio.Content);
            _body = _model.GetComponentsInChildren<Renderer>().Where(r => r is SkinnedMeshRenderer).ToArray();
            if (_body.Length == 0) throw new InvalidOperationException($"model '{prefab.name}' has no body");
            _look = new ActorLook(null);
            _head = new BodyGeometry(_model.transform, _body).Head;

            AddLight(new Vector3(-1.4f, 2.6f, -2.2f), new Color(1f, 0.90f, 0.76f), 11f);
            AddLight(new Vector3(1.9f, 1.3f, -1.8f), new Color(0.72f, 0.78f, 1f), 4f);
            AddLight(new Vector3(0.6f, 2.4f, 2.2f), new Color(1f, 0.62f, 0.32f), 7f);
            ModMain.Log.Msg($"Character preview: model '{prefab.name}', {_body.Length} body parts.");
            return true;
        }

        private void Aim(float zoom)
        {
            float head = _head != null ? Mathf.Clamp(_head.position.y - _model!.transform.position.y, 0.5f, 4f) : 1.5f;
            float top = head * 1.45f, all = top * 1.08f;       // room for tall hats
            float middle = Mathf.Lerp(top * 0.5f, head * 1.08f, zoom), height = Mathf.Lerp(all, head * 0.62f, zoom);
            Camera camera = _studio!.Camera;
            camera.transform.localPosition = new Vector3(0f, middle, -Distance);
            camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(height * 0.5f / Distance);
        }

        private void AddLight(Vector3 at, Color color, float intensity)
        {
            var go = new GameObject("Light") { layer = _studio!._layer };
            go.transform.SetParent(_studio.Content, false);
            go.transform.localPosition = at;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9f;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << _studio._layer;
        }

        private static GameObject Copy(GameObject prefab, Transform parent)
        {
            var bones = new Dictionary<Transform, Transform>();
            GameObject CopyBone(Transform from, Transform to)
            {
                var go = new GameObject(from.name);
                go.SetActive(from == prefab.transform ? false : from.gameObject.activeSelf); // wakes up when complete
                go.transform.SetParent(to, false);
                go.transform.localPosition = from.localPosition;
                go.transform.localRotation = from.localRotation;
                go.transform.localScale = from.localScale;
                bones[from] = go.transform;
                foreach (Transform child in from) CopyBone(child, go.transform);
                return go;
            }
            GameObject root = CopyBone(prefab.transform, parent);
            root.transform.localPosition = Vector3.zero;

            foreach (Renderer from in prefab.GetComponentsInChildren<Renderer>(true))
            {
                GameObject go = bones[from.transform].gameObject;
                Renderer to;
                if (from is SkinnedMeshRenderer skin)
                {
                    var copy = go.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh = skin.sharedMesh;
                    copy.bones = skin.bones.Select(b => b != null && bones.TryGetValue(b, out Transform bone) ? bone : null!).ToArray();
                    copy.rootBone = skin.rootBone != null && bones.TryGetValue(skin.rootBone, out Transform rootBone) ? rootBone : null;
                    copy.localBounds = skin.localBounds;
                    copy.updateWhenOffscreen = true;
                    to = copy;
                }
                else if (from is MeshRenderer && from.TryGetComponent(out MeshFilter filter))
                {
                    go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    to = go.AddComponent<MeshRenderer>();
                }
                else continue; // particles and the like
                to.sharedMaterials = from.sharedMaterials;
                to.enabled = from.enabled;
            }

            Animator animator = prefab.GetComponent<Animator>();
            if (animator != null)
            {
                Animator copy = root.AddComponent<Animator>();
                copy.avatar = animator.avatar;
                copy.runtimeAnimatorController = animator.runtimeAnimatorController;
                copy.applyRootMotion = false;
                copy.fireEvents = false; // the scripts that would answer them are not here
                copy.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                copy.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
            root.SetActive(true);
            return root;
        }
    }
}
