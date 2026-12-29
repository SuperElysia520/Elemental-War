using UnityEngine;

namespace FPS.Training
{
    /// <summary>训练靶场人形假人运行期表现驱动器（View 层）：衔接往返运动解算、步态动画同步与原地快速复活。</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingBotActorView : MonoBehaviour
    {
        private readonly TrainingBotMotionLogic _motion = new TrainingBotMotionLogic();

        private PvpPlayerCombat _combat;
        private PvpFullBodyController _fullBody;
        private CharacterController _characterController;
        private TrainingPatrolSpec _patrolSpec;
        private float _activeSpeedMps;
        private float _reviveCountdown;
        private bool _wasDeadLastFrame;
        private bool _isInitialized;

        private void Awake()
        {
            TryGetComponent(out _combat);
            TryGetComponent(out _fullBody);
            TryGetComponent(out _characterController);
            if (_combat == null || _fullBody == null)
                Debug.LogError($"[{nameof(TrainingBotActorView)}] 假人 '{name}' 缺少 PvpPlayerCombat 或 PvpFullBodyController。", this);
        }

        /// <summary>注入巡逻几何规格与初始移动速度，由靶场组合根在假人生成后调用。</summary>
        public void Initialize(in TrainingPatrolSpec patrolSpec, float initialSpeedMps)
        {
            _patrolSpec = patrolSpec;
            _activeSpeedMps = Mathf.Max(0f, initialSpeedMps);
            _motion.Configure(in patrolSpec);
            _reviveCountdown = 0f;
            _wasDeadLastFrame = false;
            _isInitialized = true;
            ApplyWorldPose(patrolSpec.Origin, patrolSpec.FacingRotation);
        }

        /// <summary>切换假人当前往返移动速度（0 为暂停），由靶场组合根在玩家切换速度档位时调用。</summary>
        public void SetPatrolSpeed(float speedMetersPerSecond)
        {
            _activeSpeedMps = Mathf.Max(0f, speedMetersPerSecond);
        }

        /// <summary>立即将假人重置回巡逻起点并恢复满血站立状态，由靶场一键重置操作调用。</summary>
        public void ResetBotImmediate()
        {
            if (!_isInitialized) return;
            _motion.ResetToOrigin();
            _reviveCountdown = 0f;
            _wasDeadLastFrame = false;
            if (_combat != null && _combat.IsSpawned)
                _combat.ReviveTrainingDummyServer(_patrolSpec.Origin, _patrolSpec.FacingRotation);
            ApplyWorldPose(_patrolSpec.Origin, _patrolSpec.FacingRotation);
            if (_fullBody != null)
                _fullBody.ConfigureAutonomousBot(true, 4, Vector2.zero);
        }

        private void Update()
        {
            if (!_isInitialized || _combat == null || !_combat.IsSpawned) return;
            if (_combat.IsDead.Value)
            {
                TickDeadRevive(Time.deltaTime);
                return;
            }

            _wasDeadLastFrame = false;
            TrainingBotMotionSample sample = _motion.Step(_activeSpeedMps, Time.deltaTime);
            ApplyWorldPose(sample.WorldPosition, sample.WorldRotation);
            if (_fullBody != null)
                _fullBody.ConfigureAutonomousBot(true, sample.PoseFlags, sample.LocalAnimatorMove);
        }

        private void TickDeadRevive(float deltaTime)
        {
            if (!_wasDeadLastFrame)
            {
                _wasDeadLastFrame = true;
                _reviveCountdown = TrainingRangeConfig.BOT_RESPAWN_DELAY_SECONDS;
                if (_fullBody != null) _fullBody.ConfigureAutonomousBot(true, 4, Vector2.zero);
            }

            _reviveCountdown -= deltaTime;
            if (_reviveCountdown > 0f) return;

            TrainingBotMotionSample current = _motion.Step(0f, 0f);
            _wasDeadLastFrame = false;
            _combat.ReviveTrainingDummyServer(current.WorldPosition, current.WorldRotation);
            ApplyWorldPose(current.WorldPosition, current.WorldRotation);
        }

        private void ApplyWorldPose(Vector3 worldPos, Quaternion worldRot)
        {
            bool controllerWasOn = _characterController != null && _characterController.enabled;
            if (controllerWasOn) _characterController.enabled = false;
            transform.SetPositionAndRotation(worldPos, worldRot);
            if (controllerWasOn) _characterController.enabled = true;
        }
    }
}
