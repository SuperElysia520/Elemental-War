using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using YooAsset;
using Object = UnityEngine.Object;

namespace FPS.Resource
{
    /// <summary>每个模块持有自己的作用域。销毁场景实例后再释放该作用域的资源。</summary>
    public sealed class GameResources : IDisposable
    {
        public const string PACKAGE_NAME = "GamePackage";
        public const string MAP_PATH = "Assets/Resource/UI/UnifiedLobby/MapPreview.png";
        private readonly ResourcePackage _package;
        private ClientIndex _index;
        private readonly HashSet<AssetHandle> _handles = new HashSet<AssetHandle>();

        private GameResources(ResourcePackage package) => _package = package;

        /// <summary>仅挂载已通过签名和完整性校验的目录，不在游戏过程中下载。</summary>
        public static async Task<GameResources> OpenAsync(string root, string version)
        {
            if (!YooAssets.IsInitialized) YooAssets.Initialize();
            ResourcePackage package = YooAssets.CreatePackage(PACKAGE_NAME);
            var options = new OfflinePlayModeOptions
            {
                BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(root)
            };
            var init = package.InitializePackageAsync(options);
            await init;
            if (init.Status != EOperationStatus.Succeeded) throw new InvalidOperationException(init.Error);
            var manifest = package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version, 30));
            await manifest;
            if (manifest.Status != EOperationStatus.Succeeded) throw new InvalidOperationException(manifest.Error);
            var rootScope = new GameResources(package);
            var catalog = await rootScope.LoadAsync<TextAsset>(ClientIndex.Path);
            rootScope._index = ClientIndex.Parse(catalog.text);
            return rootScope;
        }

        /// <summary>仅在场景挂载阶段读取启动时已验证的离线包。不得在战斗帧调用。</summary>
        public GameObject LoadVerifiedPrefab(string path)
        {
            var handle = _package.LoadAssetSync<GameObject>(_index.Resolve(path));
            _handles.Add(handle);
            if (handle.Status == EOperationStatus.Succeeded && handle.AssetObject is GameObject prefab) return prefab;
            string message = handle.Error;
            Release(handle);
            throw new InvalidOperationException(path + " 加载失败 " + message);
        }

        public GameResources CreateScope() => new GameResources(_package) { _index = _index };

        /// <summary>句柄归发起加载的作用域。可提前释放，也可在 Dispose 时批量释放。</summary>
        public async Task<AssetHandle> LoadAssetAsync<T>(string path) where T : Object
        {
            var handle = _package.LoadAssetAsync<T>(_index == null ? path : _index.Resolve(path));
            _handles.Add(handle);
            await handle;
            if (!_handles.Contains(handle)) throw new ObjectDisposedException(nameof(GameResources));
            if (handle.Status == EOperationStatus.Succeeded && handle.AssetObject is T) return handle;
            string error = handle.Error;
            Release(handle);
            throw new InvalidOperationException(path + " 加载失败 " + error);
        }

        public async Task<T> LoadAsync<T>(string path) where T : Object
        {
            var handle = await LoadAssetAsync<T>(path);
            return handle.GetAssetObject<T>();
        }

        public Task<AssetHandle> LoadPrefabAsync(string path) => LoadAssetAsync<GameObject>(path);

        public async Task<GameObject> InstantiateAsync(string path, Transform parent)
        {
            var handle = await LoadPrefabAsync(path);
            return Object.Instantiate(handle.GetAssetObject<GameObject>(), parent);
        }

        public async Task PreloadAsync<T>(IEnumerable<string> paths) where T : Object
        {
            foreach (string path in paths) await LoadAssetAsync<T>(path);
        }

        public void Release(AssetHandle handle)
        {
            if (_handles.Remove(handle)) handle.Release();
        }

        public void Dispose()
        {
            foreach (var handle in _handles) handle.Release();
            _handles.Clear();
            _package.UnloadUnusedAssetsAsync();
        }

        public async Task<Texture2D> LoadPreviewAsync()
        {
            var handle = await LoadAssetAsync<Texture2D>(MAP_PATH);
            return handle.GetAssetObject<Texture2D>();
        }
    }
}
