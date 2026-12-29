using UnityEngine;

namespace FPS.Training
{
    /// <summary>训练靶场全局规则、速度档位、快捷键与池化容量常量配置表（Data 层纯数据配置类）。</summary>
    public static class TrainingRangeConfig
    {
        public const string LEAVE_PARTY_OR_ROOM_PROMPT = "请先离开当前队伍/房间";
        public const string PLAYER_PREFAB_RESOURCE_PATH = "Players/PVP/RifleGirl_PVP_Net";
        public const float BOT_RESPAWN_DELAY_SECONDS = 1.2f;
        public const float DPS_WINDOW_SECONDS = 3.0f;
        public const float MIN_DPS_SPAN_SECONDS = 0.25f;
        public const float FLIP_TARGET_POPUP_SECONDS = 1.6f;
        public const float ARMORY_INTERACT_RADIUS = 3.4f;
        public const int SHOT_HISTORY_CAPACITY = 128;
        public const int MAX_RECOIL_WALL_MARKERS = 64;
        public const int DEFAULT_SPEED_PRESET_INDEX = 2;
        public const ushort LOCAL_LOOPBACK_BASE_PORT = 28760;

        public static readonly float[] PatrolSpeedPresets = { 0f, 3f, 5f, 8f };
        public static readonly string[] PatrolSpeedLabels = { "已暂停", "慢速 3m/s", "常速 5m/s", "冲刺 8m/s" };
    }

    /// <summary>往返巡逻或静态靶场假人的运动几何规格（Data 层只读值类型）。</summary>
    public readonly struct TrainingPatrolSpec
    {
        public Vector3 Origin { get; }
        public Vector3 Destination { get; }
        public Quaternion FacingRotation { get; }
        public float EndpointPauseSeconds { get; }
        public bool IsMoving { get; }

        public TrainingPatrolSpec(Vector3 origin, Vector3 destination, Quaternion facingRotation, float pauseSecondsOrNegativeIfStatic)
        {
            Origin = origin;
            Destination = destination;
            FacingRotation = facingRotation;
            IsMoving = pauseSecondsOrNegativeIfStatic >= 0f && (destination - origin).sqrMagnitude > 0.01f;
            EndpointPauseSeconds = Mathf.Max(0f, pauseSecondsOrNegativeIfStatic);
        }
    }

    /// <summary>单帧解算出的靶场假人位置、姿态编码与局部动画移动向量（Data 层只读值类型）。</summary>
    public readonly struct TrainingBotMotionSample
    {
        public Vector3 WorldPosition { get; }
        public Quaternion WorldRotation { get; }
        public Vector2 LocalAnimatorMove { get; }
        public byte PoseFlags { get; }

        public TrainingBotMotionSample(Vector3 worldPosition, Quaternion worldRotation, Vector2 localAnimatorMove, byte poseFlags)
        {
            WorldPosition = worldPosition;
            WorldRotation = worldRotation;
            LocalAnimatorMove = localAnimatorMove;
            PoseFlags = poseFlags;
        }
    }

    /// <summary>左上角深色毛玻璃练枪数据小卡片渲染快照（Data 层只读值类型，零装箱）。</summary>
    public readonly struct TrainingStatsSnapshot
    {
        public int TotalShots { get; }
        public int TotalHits { get; }
        public int HeadshotHits { get; }
        public float AccuracyPercent { get; }
        public float HeadshotPercent { get; }
        public float LastDamage { get; }
        public bool IsLastHeadshot { get; }
        public float CurrentDps { get; }
        public int SpeedPresetIndex { get; }
        public bool IsNearArmory { get; }

        public TrainingStatsSnapshot(
            Vector3Int shotHitHeadCounts, Vector2 ratesPercent, Vector2 damageAndDps, int packedFlags)
        {
            TotalShots = shotHitHeadCounts.x;
            TotalHits = shotHitHeadCounts.y;
            HeadshotHits = shotHitHeadCounts.z;
            AccuracyPercent = ratesPercent.x;
            HeadshotPercent = ratesPercent.y;
            LastDamage = damageAndDps.x;
            CurrentDps = damageAndDps.y;
            SpeedPresetIndex = packedFlags & 0xFF;
            IsLastHeadshot = (packedFlags & 0x100) != 0;
            IsNearArmory = (packedFlags & 0x200) != 0;
        }

        /// <summary>打包速度档位索引、最近爆头标志与整备台靠近标志，控制构造参数数量不超过 4 项。</summary>
        public static int PackFlags(int speedIndex, bool isLastHeadshot, bool isNearArmory)
        {
            return (speedIndex & 0xFF) | (isLastHeadshot ? 0x100 : 0) | (isNearArmory ? 0x200 : 0);
        }
    }
}
