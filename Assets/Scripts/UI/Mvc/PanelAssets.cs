using System;
using System.Threading.Tasks;
using FPS.Resource;
using Object = UnityEngine.Object;

namespace FPS.UI
{
    /// <summary>每次打开页面创建独立作用域。关闭时停止绑定，等待进行中的加载结束后归还句柄。</summary>
    internal sealed class PanelAssets : IDisposable
    {
        private readonly GameResources _scope = ClientContentEvents.CreateScope();
        private bool _loading;
        public bool Closed { get; private set; }

        // 一个页面按顺序绑定资源，避免销毁后仍回写上一次打开的图片。
        public async Task<T> LoadAsync<T>(string path) where T : Object
        {
            if (Closed) throw new ObjectDisposedException(nameof(PanelAssets));
#if UNITY_EDITOR
            if (_scope == null)
                return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path)
                    ?? throw new InvalidOperationException("无法加载 " + path);
#endif
            _loading = true;
            try
            {
                T value = await _scope.LoadAsync<T>(path);
                if (Closed) throw new ObjectDisposedException(nameof(PanelAssets));
                return value;
            }
            finally
            {
                _loading = false;
                if (Closed) _scope.Dispose();
            }
        }

        public void Dispose()
        {
            Closed = true;
            if (!_loading) _scope?.Dispose();
        }
    }
}
