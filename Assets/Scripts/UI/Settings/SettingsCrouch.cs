using UnityEngine;

namespace FPS.Settings
{
    /// <summary>在保持脚底贴地的前提下平滑缩放角色胶囊体高度，并在头顶受阻时阻止起立。</summary>
    public sealed class SettingsCrouch
    {
        private const int OVERLAP_BUFFER_SIZE = 32;
        private const float EYE_DROP_RATIO = 0.36f;
        private const float DEFAULT_HEIGHT_RATIO = 0.6f;
        private const float STEP_OFFSET_RATIO = 0.45f;
        private const float SNAP_EPSILON = 0.0005f;

        private readonly CharacterController _controller;
        private readonly float _standingHeight, _crouchHeight, _stepOffset, _smoothTime;
        private readonly Vector3 _standingCenter;
        private readonly Collider[] _overlaps = new Collider[OVERLAP_BUFFER_SIZE];
        private float _heightVelocity;

        public bool IsCrouching { get; private set; }
        public float StandingHeight => _standingHeight;
        public float CrouchHeight => _crouchHeight;

        public float CrouchFraction
        {
            get
            {
                if (_controller == null) return IsCrouching ? 1f : 0f;
                float delta = _standingHeight - _crouchHeight;
                if (delta <= 0.0001f) return IsCrouching ? 1f : 0f;
                return Mathf.Clamp01((_standingHeight - _controller.height) / delta);
            }
        }

        public float EyeDrop => _standingHeight * EYE_DROP_RATIO * CrouchFraction;

        /// <summary>记录角色站立基准胶囊体尺寸并计算目标下蹲高度，由角色控制器初始化时调用，无外部副作用。</summary>
        public SettingsCrouch(CharacterController controller, float targetCrouchHeight = -1f, float smoothTime = 0.13f)
        {
            _controller = controller;
            _smoothTime = Mathf.Max(0.001f, smoothTime);
            if (_controller == null) return;
            _standingHeight = _controller.height;
            _standingCenter = _controller.center;
            _stepOffset = _controller.stepOffset;
            float minHeight = _controller.radius * 2f + 0.01f;
            _crouchHeight = targetCrouchHeight > 0f
                ? Mathf.Clamp(targetCrouchHeight, minHeight, _standingHeight)
                : Mathf.Max(minHeight, _standingHeight * DEFAULT_HEIGHT_RATIO);
        }

        /// <summary>立即切换下蹲或站立胶囊体高度（无平滑过渡），由重生或远端状态瞬时同步调用，直接修改胶囊体尺寸。</summary>
        public void Apply(bool isDesired, bool shouldCheckCeiling = true)
        {
            if (_controller == null) return;
            if (!isDesired && IsCrouching && shouldCheckCeiling && !CanStand()) return;
            IsCrouching = isDesired;
            _heightVelocity = 0f;
            SetHeight(isDesired ? _crouchHeight : _standingHeight);
        }

        /// <summary>按帧平滑推进下蹲与站立胶囊体高度过渡，由角色控制器每帧调用，零堆分配并更新胶囊体高度。</summary>
        public void Tick(bool isDesired, float deltaTime, bool shouldCheckCeiling = true)
        {
            if (_controller == null) return;
            if (isDesired) IsCrouching = true;
            else if (IsCrouching && (!shouldCheckCeiling || CanStand())) IsCrouching = false;

            float target = IsCrouching ? _crouchHeight : _standingHeight;
            float next = deltaTime > 0f
                ? Mathf.SmoothDamp(_controller.height, target, ref _heightVelocity, _smoothTime, Mathf.Infinity, deltaTime)
                : target;
            if (Mathf.Abs(next - target) < SNAP_EPSILON)
            {
                next = target;
                _heightVelocity = 0f;
            }
            SetHeight(next);
        }

        private void SetHeight(float height)
        {
            _controller.stepOffset = Mathf.Min(_stepOffset, height * STEP_OFFSET_RATIO);
            _controller.height = height;
            _controller.center = _standingCenter - Vector3.up * (_standingHeight - height) * 0.5f;
        }

        private bool CanStand()
        {
            Transform root = _controller.transform;
            float horizontalScale = Mathf.Max(Mathf.Abs(root.lossyScale.x), Mathf.Abs(root.lossyScale.z));
            float radius = Mathf.Max(0.01f, _controller.radius * horizontalScale - 0.015f);
            float half = Mathf.Max(0f, _standingHeight * Mathf.Abs(root.lossyScale.y) * 0.5f - radius);
            Vector3 center = root.TransformPoint(_standingCenter);
            int count = Physics.OverlapCapsuleNonAlloc(
                center - root.up * half,
                center + root.up * half,
                radius,
                _overlaps,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = _overlaps[i];
                if (hit != null && hit != _controller && !hit.transform.IsChildOf(root))
                    return false;
            }
            return count < _overlaps.Length;
        }
    }
}
