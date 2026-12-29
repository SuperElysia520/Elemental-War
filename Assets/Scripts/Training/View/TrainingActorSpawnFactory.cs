using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS.Training
{
    /// <summary>本地靶场玩家生成后绑定的核心战斗与表现组件集合（控制输出参数不超过 4 个）。</summary>
    internal struct TrainingLocalPlayerRefs
    {
        public PvpPlayerCombat Combat;
        public PvpFullBodyController Body;
        public PvpLoadoutCombat Loadout;
        public PvpCharacterProfile Profile;
    }

    /// <summary>靶场本地玩家与敌方假人网络预制体实例化与参数装配工厂（拆分自会话助手以保持单一职责）。</summary>
    internal static class TrainingActorSpawnFactory
    {
        public static bool SpawnLocalPlayer(
            Transform playerSpawnPoint, PlayerProfileData profileData, out TrainingLocalPlayerRefs spawned)
        {
            spawned = default;
            GameObject playerPrefab = Resources.Load<GameObject>(TrainingRangeConfig.PLAYER_PREFAB_RESOURCE_PATH);
            NetworkManager net = NetworkManager.Singleton;
            if (playerPrefab == null || net == null || !net.IsServer)
            {
                Debug.LogError("[TrainingRange] 缺少玩家预制体或本地 Host 未就绪。");
                return false;
            }

            Vector3 spawnPos = playerSpawnPoint != null ? playerSpawnPoint.position : new Vector3(0f, 0.05f, -4f);
            Quaternion spawnRot = playerSpawnPoint != null ? playerSpawnPoint.rotation : Quaternion.identity;
            SnapToGround(ref spawnPos);

            GameObject instance = Object.Instantiate(playerPrefab, spawnPos, spawnRot);
            instance.TryGetComponent(out spawned.Combat);
            instance.TryGetComponent(out spawned.Body);
            instance.TryGetComponent(out spawned.Loadout);
            instance.TryGetComponent(out spawned.Profile);

            spawned.Loadout?.ConfigureTrainingRules(false, true);
            spawned.Combat?.ConfigureBeforeSpawn(LobbyTeam.Red, 1, profileData.DisplayName);
            spawned.Profile?.ConfigureBeforeSpawn(profileData);

            instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(net.LocalClientId);
            spawned.Combat?.PlaceAtSpawnServer(spawnPos, spawnRot);
            return spawned.Combat != null && spawned.Loadout != null;
        }

        public static void SpawnTrainingBots(
            IReadOnlyList<TrainingBotSpawnPoint> points, float initialSpeedMps, List<TrainingBotActorView> outputActors)
        {
            outputActors.Clear();
            GameObject botPrefab = Resources.Load<GameObject>(TrainingRangeConfig.PLAYER_PREFAB_RESOURCE_PATH);
            NetworkManager net = NetworkManager.Singleton;
            if (botPrefab == null || net == null || !net.IsServer || points == null) return;

            for (int i = 0; i < points.Count; i++)
            {
                TrainingBotSpawnPoint marker = points[i];
                if (marker == null || !marker.gameObject.activeInHierarchy) continue;
                TrainingBotActorView actor = SpawnSingleBot(botPrefab, marker, i, initialSpeedMps);
                if (actor != null) outputActors.Add(actor);
            }
        }

        private static TrainingBotActorView SpawnSingleBot(
            GameObject botPrefab, TrainingBotSpawnPoint marker, int index, float initialSpeedMps)
        {
            TrainingPatrolSpec spec = marker.BuildPatrolSpec();
            Vector3 startPos = spec.Origin;
            SnapToGround(ref startPos);
            Vector3 groundedDest = new Vector3(spec.Destination.x, startPos.y, spec.Destination.z);
            float encodedPause = spec.IsMoving ? spec.EndpointPauseSeconds : -1f;
            TrainingPatrolSpec groundedSpec = new TrainingPatrolSpec(startPos, groundedDest, spec.FacingRotation, encodedPause);

            GameObject botObj = Object.Instantiate(botPrefab, groundedSpec.Origin, groundedSpec.FacingRotation);
            botObj.name = $"TrainingBot_{index + 1}_{marker.BotDisplayName}";
            if (botObj.TryGetComponent(out PvpFullBodyController body)) body.ConfigureAutonomousBot(true);
            if (botObj.TryGetComponent(out PvpLoadoutCombat loadout)) loadout.ConfigureTrainingRules(true, false);
            if (botObj.TryGetComponent(out PvpCharacterProfile profile)) profile.ConfigureBeforeSpawn(BuildBotProfile(index));
            if (botObj.TryGetComponent(out PvpPlayerCombat combat))
            {
                combat.ConfigureTrainingDummy(TrainingRangeConfig.BOT_RESPAWN_DELAY_SECONDS);
                combat.ConfigureBeforeSpawn(LobbyTeam.Blue, (index % LobbyState.PvpTeamCapacity) + 1, marker.BotDisplayName);
            }

            botObj.GetComponent<NetworkObject>().Spawn();
            TrainingBotActorView actorView = botObj.AddComponent<TrainingBotActorView>();
            actorView.Initialize(in groundedSpec, initialSpeedMps);
            return actorView;
        }

        private static PlayerProfileData BuildBotProfile(int index)
        {
            CharacterAppearanceData outfit = CharacterAppearanceData.Default;
            outfit.outfitId = (byte)(index % 2);
            return new PlayerProfileData { appearance = outfit, loadout = PvpLoadoutData.Default };
        }

        private static void SnapToGround(ref Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 2.2f, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y + 0.02f;
        }
    }
}
