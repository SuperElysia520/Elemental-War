using UnityEngine;
using FPS.Resource;

/// <summary>Stable preset indices must have identical ordering in every client build.</summary>
[CreateAssetMenu(menuName = "FPS/玩家预设头像", fileName = "PlayerAvatars")]
public sealed class PlayerAvatarCatalog : ScriptableObject
{
    [Tooltip("最多 32 个预设头像；数组索引作为账号保存的头像 ID。")]
    public Sprite[] avatars = new Sprite[0];
    [System.NonSerialized] internal Sprite Male;
    [System.NonSerialized] internal Sprite Female;

    public Sprite Get(byte id)
    {
        if (avatars == null || id >= avatars.Length) return null;
#if UNITY_EDITOR
        if (avatars[id] == null && id < PanelCatalog.AvatarCount)
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(PanelCatalog.Avatar(id));
#endif
        return avatars[id];
    }

    internal Sprite Gender(bool male)
    {
#if UNITY_EDITOR
        if (Male == null || Female == null)
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(male ? PanelCatalog.Male : PanelCatalog.Female);
#endif
        return male ? Male : Female;
    }
}
