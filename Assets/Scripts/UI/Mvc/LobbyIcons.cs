using System;
using System.Collections.Generic;
using FPS.Resource;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    [DisallowMultipleComponent]
    public sealed class LobbyIcons : MonoBehaviour
    {
        [Serializable]
        private struct Binding
        {
            public Image target;
            public RawImage raw;
            public string path;
        }

        [SerializeField] private Binding[] _bindings;
#if !UNITY_SERVER
        private PanelAssets _assets;

#if FPS_TEST_PLAYER && !UNITY_SERVER
        internal bool Ready
        {
            get
            {
                foreach (var binding in _bindings)
                    if (binding.target != null ? binding.target.sprite == null : binding.raw.texture == null)
                        return false;
                return true;
            }
        }
#endif

        private void Awake()
        {
            foreach (var binding in _bindings)
            {
                if ((binding.target != null || binding.raw != null) && !string.IsNullOrEmpty(binding.path)) continue;
                Debug.LogError($"{name} 的 _bindings 缺少图片或路径", this);
                enabled = false;
                return;
            }
        }

        private async void OnEnable()
        {
            var assets = _assets = new PanelAssets();
            try
            {
                var sprites = new Dictionary<string, Sprite>();
                Texture2D atlas = null;
                foreach (var binding in _bindings)
                {
                    if (binding.path == PanelCatalog.Armory)
                    {
                        if (atlas == null) atlas = await assets.LoadAsync<Texture2D>(binding.path);
                        if (assets.Closed) return;
                        binding.raw.texture = atlas;
                        continue;
                    }
                    if (!sprites.TryGetValue(binding.path, out var sprite))
                    {
                        sprite = await assets.LoadAsync<Sprite>(binding.path);
                        if (assets.Closed) return;
                        sprites.Add(binding.path, sprite);
                    }
                    if (binding.target != null) binding.target.sprite = sprite;
                    else binding.raw.texture = sprite.texture;
                }
            }
            catch (ObjectDisposedException) when (assets.Closed) { return; }
            catch (Exception error) { Debug.LogException(error, this); }
        }

        private void OnDisable()
        {
            if (_assets == null) return;
            foreach (var binding in _bindings)
            {
                if (binding.target != null) binding.target.sprite = null;
                if (binding.raw != null) binding.raw.texture = null;
            }
            _assets.Dispose();
            _assets = null;
        }
#endif
    }
}
