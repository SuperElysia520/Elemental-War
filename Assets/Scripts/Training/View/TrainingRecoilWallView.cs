using UnityEngine;
using UnityEngine.Rendering;

namespace FPS.Training
{
    /// <summary>训练靶场压枪弹道网格墙视图（View 层，实现 IBallisticTarget）：环形对象池渲染高亮弹着点，热路径零 GC。</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingRecoilWallView : MonoBehaviour, IBallisticTarget
    {
        private const float MARKER_SURFACE_OFFSET = 0.008f;
        private const float LATEST_MARKER_SCALE = 0.072f;
        private const float HISTORY_MARKER_SCALE = 0.052f;

        [SerializeField, Range(8, 128)] private int _poolCapacity = TrainingRangeConfig.MAX_RECOIL_WALL_MARKERS;

        private Transform[] _markerTransforms;
        private MeshRenderer[] _markerRenderers;
        private Material _latestMaterial;
        private Material _historyMaterial;
        private int _nextWriteIndex;
        private int _lastHighlightedIndex = -1;

        private void Awake()
        {
            if (!TryGetComponent(out Collider _))
                Debug.LogError($"[{nameof(TrainingRecoilWallView)}] 压枪弹道墙 '{name}' 缺少 Collider 组件，无法接收弹道命中。", this);
            InitializeMaterialsAndPool();
        }

        private void OnDestroy()
        {
            if (_latestMaterial != null) Destroy(_latestMaterial);
            if (_historyMaterial != null) Destroy(_historyMaterial);
        }

        /// <summary>在网格墙被弹道命中处放置高亮落点圆点（不计入敌人命中率以保证压枪测绘纯粹性），由弹道分发器调用。</summary>
        public bool OnBallisticHit(in BallisticSurfaceHit hit)
        {
            if (_markerTransforms == null || _markerTransforms.Length == 0) return false;

            if (_lastHighlightedIndex >= 0 && _markerRenderers[_lastHighlightedIndex] != null)
            {
                _markerRenderers[_lastHighlightedIndex].sharedMaterial = _historyMaterial;
                _markerTransforms[_lastHighlightedIndex].localScale = Vector3.one * HISTORY_MARKER_SCALE;
            }

            int idx = _nextWriteIndex;
            _nextWriteIndex = (_nextWriteIndex + 1) % _markerTransforms.Length;
            _lastHighlightedIndex = idx;

            Transform marker = _markerTransforms[idx];
            Vector3 normal = hit.HitNormal.sqrMagnitude > 0.001f ? hit.HitNormal.normalized : -transform.forward;
            marker.SetPositionAndRotation(hit.HitPoint + normal * MARKER_SURFACE_OFFSET, Quaternion.LookRotation(-normal));
            marker.localScale = Vector3.one * LATEST_MARKER_SCALE;
            _markerRenderers[idx].sharedMaterial = _latestMaterial;
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
            return false;
        }

        /// <summary>一键隐藏并重置该压枪网格墙上的全部历史弹着点标记，由玩家按下重置快捷键时调用。</summary>
        public void ClearMarkers()
        {
            if (_markerTransforms == null) return;
            for (int i = 0; i < _markerTransforms.Length; i++)
            {
                if (_markerTransforms[i] != null && _markerTransforms[i].gameObject.activeSelf)
                    _markerTransforms[i].gameObject.SetActive(false);
            }
            _nextWriteIndex = 0;
            _lastHighlightedIndex = -1;
        }

        private void InitializeMaterialsAndPool()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            _latestMaterial = new Material(unlit) { color = PvpDarkGlassTheme.AccentGold };
            _historyMaterial = new Material(unlit) { color = PvpDarkGlassTheme.AccentCyan };

            int count = Mathf.Clamp(_poolCapacity, 8, 128);
            _markerTransforms = new Transform[count];
            _markerRenderers = new MeshRenderer[count];
            Transform container = new GameObject("ImpactMarkersPool").transform;
            container.SetParent(transform, false);

            for (int i = 0; i < count; i++)
                CreatePooledMarker(container, i);
        }

        private void CreatePooledMarker(Transform parent, int index)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ShotDot_" + index;
            if (quad.TryGetComponent(out Collider quadCollider))
                Destroy(quadCollider);
            quad.transform.SetParent(parent, true);
            quad.transform.localScale = Vector3.one * HISTORY_MARKER_SCALE;

            quad.TryGetComponent(out MeshRenderer renderer);
            renderer.sharedMaterial = _historyMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            quad.SetActive(false);

            _markerTransforms[index] = quad.transform;
            _markerRenderers[index] = renderer;
        }
    }
}
