using System;
using UnityEngine;

/// <summary>
/// 玩家状态基类
/// </summary>
public class PlayerStateBase : StateBase
{
    protected PlayerController playerController;
    protected PlayerModel playerModel; // 当前状态的角色模型
    private Action _updateAction;
    protected bool CanUpdate => playerModel != null && playerModel.isActiveAndEnabled && playerModel.cc != null;

    /// <summary>初始化状态宿主与缓存更新委托，由状态机首次创建状态实例时调用。</summary>
    public override void Init(IStateMachineOwner owner)
    {
        playerController = PlayerController.instance;
        playerModel = (PlayerModel)owner;
        _updateAction = Update;
    }

    /// <summary>进入状态并向 MonoManager 注册每帧更新，由状态机切换状态时调用。</summary>
    public override void Enter()
    {
        if (MonoManager.instance != null && _updateAction != null)
            MonoManager.instance.AddUpdateAction(_updateAction);
    }

    /// <summary>退出状态并从 MonoManager 注销每帧更新，由状态机切换或停止时调用。</summary>
    public override void Exit()
    {
        UnregisterUpdate();
    }

    /// <summary>销毁状态实例时兜底注销每帧更新，由状态机 Stop 清理阶段调用。</summary>
    public override void Destory()
    {
        UnregisterUpdate();
    }

    private void UnregisterUpdate()
    {
        if (MonoManager.instance != null && _updateAction != null)
            MonoManager.instance.RemoveUpdateAction(_updateAction);
    }

    public override void Update()
    {
        // 状态机经由 MonoManager 委托驱动，退出游戏时 playerModel/cc 可能已被销毁
        if (!CanUpdate)
            return;

        #region 重力计算
        if (!playerModel.cc.isGrounded)
        {
            playerModel.verticalSpeed += playerModel.gravity * Time.deltaTime; // 施加重力
            if (playerModel.IsHover())
                playerModel.SwitchState(PlayerState.Hover);   
        }
        else
            playerModel.verticalSpeed = playerModel.gravity * Time.deltaTime; // 重置重力速度
        #endregion

        #region 瞄准状态监听
        // 瞄准状态在待机或者运动状态都可以进行瞄准所以写在状态基类
        // 只有右键开镜才进入 Aiming；左键腰射由 PlayerController 独立处理。
        // 悬空时保持 Hover 状态；第一人称枪模仍由 PlayerController 独立保持 ADS。
        // 否则 Aiming 与 Hover 会逐帧互相切换并重复触发开镜表现。
        if (IsBeControl() && playerController.isAiming && playerModel.cc.isGrounded)
        {
            playerModel.SwitchState(PlayerState.Aiming);
        }
        #endregion
    }
    
    public bool IsBeControl()
    {
        return playerController != null && playerModel == playerController.currentPlayerModel;
    }

    /// <summary>
    /// 切换到跳跃状态
    /// </summary>
    public void SwitchToHover()
    {
        // 计算跳跃力度
        playerModel.verticalSpeed = Mathf.Sqrt(-2  * playerModel.gravity * playerModel.jumpHeight);
        // 切换到悬空状态
        playerModel.SwitchState(PlayerState.Hover);
    }
}
