using Unity.Netcode;
using UnityEngine;

/// <summary>Server-authenticated appearance and loadout snapshot, retained through respawns.</summary>
public sealed class PvpCharacterProfile : NetworkBehaviour
{
    public readonly NetworkVariable<CharacterAppearanceData> Appearance = new NetworkVariable<CharacterAppearanceData>(CharacterAppearanceData.Default);
    public readonly NetworkVariable<PvpLoadoutData> Loadout = new NetworkVariable<PvpLoadoutData>(PvpLoadoutData.Default);
    private RifleGirlAppearance view;

    public void ConfigureBeforeSpawn(PlayerProfileData profile)
    {
        if (IsSpawned || profile == null) return;
        Appearance.Reset(profile.appearance.Sanitized());
        Loadout.Reset(profile.loadout.Sanitized());
    }
    public override void OnNetworkSpawn()
    {
        view = GetComponentInChildren<RifleGirlAppearance>();
        Appearance.OnValueChanged += OnAppearanceChanged;
        ApplyAppearance();
    }
    public override void OnNetworkDespawn() { Appearance.OnValueChanged -= OnAppearanceChanged; }
    private void OnAppearanceChanged(CharacterAppearanceData previous, CharacterAppearanceData next) { ApplyAppearance(); }
    /// <summary>在单机靶场服务端直接覆写运行期临时武器配装快照（不修改云端账号档案），由靶场整备台调用。</summary>
    public void ApplyServerLoadoutOverride(PvpLoadoutData overrideLoadout)
    {
        if (IsServer) Loadout.Value = overrideLoadout.Sanitized();
    }

    public void ApplyAppearance()
    {
        if (view == null) view = GetComponentInChildren<RifleGirlAppearance>();
        if (view == null) return;
        view.Apply(Appearance.Value);
        var combat = GetComponent<PvpPlayerCombat>();
        bool dead = combat != null && combat.IsSpawned && combat.IsDead.Value;
        bool isBot = TryGetComponent(out PvpFullBodyController body) && body.IsAutonomousBot;
        view.SetLocalFirstPerson(IsOwner && !isBot && !dead);
    }
}
