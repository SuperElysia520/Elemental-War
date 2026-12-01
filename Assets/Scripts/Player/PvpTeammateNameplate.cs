using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>仅在本机为远端同队玩家创建的世界空间头顶编号与昵称名牌。</summary>
[DisallowMultipleComponent]
public sealed class PvpTeammateNameplate : MonoBehaviour
{
    private const int MAX_TEAM_NUMBER = 5;
    private static Font _nameplateFont;

    [Tooltip("标签相对角色根节点的高度")]
    [SerializeField, FormerlySerializedAs("height")] private float _height = 2.15f;

    private RectTransform _nameplateRoot;
    private Camera _localCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticFont() => _nameplateFont = null;

    /// <summary>按队内编号与玩家昵称一次性创建头顶世界空间画布节点，由 PvpPlayerCombat 调用。</summary>
    public void Initialize(int teamNumber, string displayName)
    {
        if (_nameplateRoot != null) return;
        GameObject root = new GameObject("__PvpTeammateNameplate", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.layer = gameObject.layer;
        root.transform.SetParent(transform, false);

        root.TryGetComponent(out _nameplateRoot);
        _nameplateRoot.anchorMin = _nameplateRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _nameplateRoot.pivot = new Vector2(0.5f, 0.5f);
        _nameplateRoot.localPosition = Vector3.up * _height;
        _nameplateRoot.sizeDelta = new Vector2(320f, 64f);
        _nameplateRoot.localScale = Vector3.one * 0.006f;

        root.TryGetComponent(out Canvas canvas);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30;
        CreateLabel(root.transform, root.layer, teamNumber, displayName);
    }

    private static void CreateLabel(Transform parent, int layer, int teamNumber, string displayName)
    {
        GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        labelObj.layer = layer;
        labelObj.transform.SetParent(parent, false);
        labelObj.TryGetComponent(out RectTransform rect);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        labelObj.TryGetComponent(out Text label);
        if (_nameplateFont == null)
        {
            _nameplateFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 34);
            if (_nameplateFont == null) _nameplateFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        label.font = _nameplateFont;
        label.text = "[" + Mathf.Clamp(teamNumber, 1, MAX_TEAM_NUMBER) + "] " + displayName;
        label.fontSize = 34;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.35f, 0.9f, 1f, 1f);
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;

        Outline outline = labelObj.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    private void LateUpdate()
    {
        if (_nameplateRoot == null) return;
        if (_localCamera == null) _localCamera = Camera.main;
        if (_localCamera == null) return;

        _nameplateRoot.position = transform.position + Vector3.up * _height;
        Vector3 lookDir = _nameplateRoot.position - _localCamera.transform.position;
        if (lookDir.sqrMagnitude > 0.0001f)
            _nameplateRoot.rotation = Quaternion.LookRotation(lookDir, _localCamera.transform.up);
    }
}
