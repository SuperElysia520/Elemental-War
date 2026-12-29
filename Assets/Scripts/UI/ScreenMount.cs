using System;
using System.IO;
using FPS.Resource;
using FPS.UI;
using UnityEngine;

/// <summary>构建副本保存场景中的父节点、层级及定位。面板内部以已签名预制体为准。</summary>
[Serializable]
public sealed class ScreenMount
{
    [SerializeField] private string _path;
    [SerializeField] private Transform _anchor;
    [SerializeField] private bool _visible;
    [SerializeField] private string _name;
    [SerializeField] private string _hover;
    public string Path => _path;
    public string Name => _name;

#if UNITY_EDITOR
    public ScreenMount(GameObject source, string path, Transform anchor)
    {
        _name = source.name;
        _visible = source.activeSelf;
        _path = path;
        _anchor = anchor;
        if (_name == "UnifiedHome")
        {
            foreach (var hover in source.GetComponentsInChildren<ButtonBig>(true))
                if (hover.name == "Chat") _hover = UnityEditor.AnimationUtility.CalculateTransformPath(hover.transform, source.transform);
        }
    }
#endif

    public GameObject Create(GameResources scope)
    {
        var template = scope.LoadVerifiedPrefab(_path);
        var instance = UnityEngine.Object.Instantiate(template, _anchor, false);
        instance.SetActive(false);
        instance.name = _name;
        var node = instance.transform;
        node.SetParent(_anchor.parent, false);
        node.SetSiblingIndex(_anchor.GetSiblingIndex());
        if (_anchor is RectTransform before && node is RectTransform rect)
        {
            rect.anchorMin = before.anchorMin;
            rect.anchorMax = before.anchorMax;
            rect.pivot = before.pivot;
            rect.sizeDelta = before.sizeDelta;
            rect.anchoredPosition3D = before.anchoredPosition3D;
        }
        else node.localPosition = _anchor.localPosition;
        node.localRotation = _anchor.localRotation;
        node.localScale = _anchor.localScale;
        if (!string.IsNullOrEmpty(_hover))
        {
            var chat = node.Find(_hover);
            if (chat == null) throw new InvalidDataException("大厅 Chat 绑定已变化");
            if (!chat.TryGetComponent<ButtonBig>(out _)) chat.gameObject.AddComponent<ButtonBig>();
        }
        if (_name == "UnifiedTrainingStation")
        {
            var pose = instance.GetComponentInChildren<UnifiedLobbyWeaponPose>(true);
            if (pose == null || pose.weapon == null) throw new InvalidDataException("训练入口缺少武器姿态");
            foreach (var part in pose.weapon.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = pose.gameObject.layer;
        }
        instance.SetActive(_visible);
        return instance;
    }
}
