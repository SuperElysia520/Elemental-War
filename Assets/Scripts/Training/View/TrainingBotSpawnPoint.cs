using UnityEngine;

namespace FPS.Training
{
    /// <summary>训练靶场敌人预设出生点与往返巡逻路线标记组件（View 层场景配置节点，支持编辑器拖拽调整）。</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingBotSpawnPoint : MonoBehaviour
    {
        [SerializeField] private bool _isMovingBot;
        [SerializeField] private Vector3 _patrolLocalOffset = new Vector3(6f, 0f, 0f);
        [SerializeField, Min(0f)] private float _endpointPauseSeconds = 0.25f;
        [SerializeField] private string _botDisplayName = "训练假人";

        public bool IsMovingBot => _isMovingBot;
        public string BotDisplayName => string.IsNullOrWhiteSpace(_botDisplayName) ? "训练假人" : _botDisplayName;

        /// <summary>将当前节点的世界变换与局部巡逻偏移转换为不可变的运动规格快照，供靶场生成器调用。</summary>
        public TrainingPatrolSpec BuildPatrolSpec()
        {
            Vector3 origin = transform.position;
            Vector3 destination = _isMovingBot ? transform.TransformPoint(_patrolLocalOffset) : origin;
            float encodedPause = _isMovingBot ? Mathf.Max(0f, _endpointPauseSeconds) : -1f;
            return new TrainingPatrolSpec(origin, destination, transform.rotation, encodedPause);
        }

#if UNITY_EDITOR
        /// <summary>由靶场场景构建器一次性写入静态或往返巡逻点位参数，仅在编辑器构建阶段调用。</summary>
        public void ConfigureForEditor(bool isMoving, Vector3 patrolOffset, float pauseSeconds, string displayName)
        {
            _isMovingBot = isMoving;
            _patrolLocalOffset = patrolOffset;
            _endpointPauseSeconds = Mathf.Max(0f, pauseSeconds);
            _botDisplayName = displayName;
        }

        private void OnDrawGizmos()
        {
            Vector3 origin = transform.position;
            Gizmos.color = _isMovingBot ? new Color(1f, 0.72f, 0.22f, 0.9f) : new Color(0.24f, 0.91f, 1f, 0.9f);
            Gizmos.DrawWireSphere(origin + Vector3.up * 0.9f, 0.35f);
            Gizmos.DrawRay(origin + Vector3.up * 1.35f, transform.forward * 0.9f);
            if (!_isMovingBot) return;

            Vector3 end = transform.TransformPoint(_patrolLocalOffset);
            Gizmos.DrawLine(origin + Vector3.up * 0.1f, end + Vector3.up * 0.1f);
            Gizmos.DrawWireSphere(end + Vector3.up * 0.9f, 0.28f);
        }
#endif
    }
}
