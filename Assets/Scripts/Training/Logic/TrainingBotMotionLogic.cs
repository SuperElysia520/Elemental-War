using UnityEngine;

namespace FPS.Training
{
    /// <summary>靶场假人静态站位与两点往返巡逻纯数学运动解算器（Logic 层纯 C#，零 MonoBehaviour 依赖，可独立单测）。</summary>
    public sealed class TrainingBotMotionLogic
    {
        private const byte POSE_GROUNDED = 4;
        private const byte POSE_SPRINT_GROUNDED = 6;
        private const float SPRINT_THRESHOLD_MPS = 6.8f;
        private const float WALK_REFERENCE_MPS = 5.0f;

        private TrainingPatrolSpec _spec;
        private float _normalizedProgress;
        private float _pauseRemaining;
        private int _directionSign = 1;

        /// <summary>绑定或重置假人的巡逻起点、终点与朝向参数，由假人视图初始化或按重置键时调用。</summary>
        public void Configure(in TrainingPatrolSpec spec)
        {
            _spec = spec;
            ResetToOrigin();
        }

        /// <summary>将假人立即归位至起始坐标并重置正向巡逻相位，由靶场一键重置操作调用。</summary>
        public void ResetToOrigin()
        {
            _normalizedProgress = 0f;
            _pauseRemaining = 0f;
            _directionSign = 1;
        }

        /// <summary>推进单帧往返移动解算并输出世界坐标、面朝方向及骨骼动画局部移动向量，热路径零 GC。</summary>
        public TrainingBotMotionSample Step(float speedMetersPerSecond, float deltaTime)
        {
            if (!_spec.IsMoving || speedMetersPerSecond <= 0.01f || deltaTime <= 0f)
            {
                Vector3 idlePos = Vector3.Lerp(_spec.Origin, _spec.Destination, _normalizedProgress);
                return new TrainingBotMotionSample(idlePos, _spec.FacingRotation, Vector2.zero, POSE_GROUNDED);
            }

            if (_pauseRemaining > 0f)
            {
                _pauseRemaining = Mathf.Max(0f, _pauseRemaining - deltaTime);
                Vector3 pausedPos = Vector3.Lerp(_spec.Origin, _spec.Destination, _normalizedProgress);
                return new TrainingBotMotionSample(pausedPos, _spec.FacingRotation, Vector2.zero, POSE_GROUNDED);
            }

            Vector3 segment = _spec.Destination - _spec.Origin;
            float distance = segment.magnitude;
            if (distance <= 0.05f)
                return new TrainingBotMotionSample(_spec.Origin, _spec.FacingRotation, Vector2.zero, POSE_GROUNDED);

            AdvanceProgress(speedMetersPerSecond / distance * deltaTime);
            Vector3 currentPos = Vector3.Lerp(_spec.Origin, _spec.Destination, _normalizedProgress);
            Vector3 worldVelocityDir = (segment / distance) * _directionSign;
            Vector2 localMove = ProjectToLocalMove(worldVelocityDir, _spec.FacingRotation, speedMetersPerSecond);
            byte poseFlags = speedMetersPerSecond >= SPRINT_THRESHOLD_MPS ? POSE_SPRINT_GROUNDED : POSE_GROUNDED;
            return new TrainingBotMotionSample(currentPos, _spec.FacingRotation, localMove, poseFlags);
        }

        private void AdvanceProgress(float progressStep)
        {
            float next = _normalizedProgress + progressStep * _directionSign;
            if (next >= 1f)
            {
                _normalizedProgress = 1f;
                _directionSign = -1;
                _pauseRemaining = _spec.EndpointPauseSeconds;
                return;
            }
            if (next <= 0f)
            {
                _normalizedProgress = 0f;
                _directionSign = 1;
                _pauseRemaining = _spec.EndpointPauseSeconds;
                return;
            }
            _normalizedProgress = next;
        }

        private static Vector2 ProjectToLocalMove(Vector3 worldMoveDir, Quaternion facing, float speed)
        {
            Quaternion inverseFacing = Quaternion.Inverse(facing);
            Vector3 localDir = inverseFacing * worldMoveDir;
            float animScale = Mathf.Clamp(speed / WALK_REFERENCE_MPS, 0.35f, 1f);
            return Vector2.ClampMagnitude(new Vector2(localDir.x, localDir.z) * animScale, 1f);
        }
    }
}
