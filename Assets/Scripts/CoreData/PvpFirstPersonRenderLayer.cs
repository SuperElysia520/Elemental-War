using UnityEngine;

/// <summary>本地第一人称手臂与武器叠层渲染专属图层常量及掩码解析器（Data/配置层）。</summary>
public static class PvpFirstPersonRenderLayer
{
    public const string LAYER_NAME = "FirstPersonView";
    public const int FALLBACK_LAYER_INDEX = 10;
    public const int UI_PREVIEW_LAYER_INDEX = 30;

    /// <summary>解析本地第一人称专属图层索引，供第一人称相机、手臂外观与武器挂架统一分配图层（无副作用）。</summary>
    public static int ResolveLayer()
    {
        int namedLayer = LayerMask.NameToLayer(LAYER_NAME);
        return namedLayer >= 0 ? namedLayer : FALLBACK_LAYER_INDEX;
    }

    /// <summary>生成本地第一人称专属图层的相机剔除位掩码，供主相机剔除与 Overlay 相机独立渲染使用（无副作用）。</summary>
    public static int ResolveLayerMask() => 1 << ResolveLayer();
}
