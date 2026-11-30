using System;
using UnityEngine;

/// <summary>
/// 驱动非 MonoBehaviour 状态机与任务的统一帧更新调度器。
/// </summary>
public class MonoManager : SingleMonoBase<MonoManager>
{
    private Action _updateAction;

    /// <summary>注册每帧更新回调（自动防重复订阅），由状态基类在进入状态时调用。</summary>
    public void AddUpdateAction(Action task)
    {
        if (task == null)
            return;
        _updateAction -= task;
        _updateAction += task;
    }

    /// <summary>注销每帧更新回调，由状态基类在退出或销毁状态时调用。</summary>
    public void RemoveUpdateAction(Action task)
    {
        if (task == null)
            return;
        _updateAction -= task;
    }

    protected override void OnDestroy()
    {
        _updateAction = null;
        base.OnDestroy();
    }

    private void Update()
    {
        _updateAction?.Invoke();
    }
}
