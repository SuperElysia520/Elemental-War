using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    // 切角按钮、状态圆点和纸飞机图标的顶点保存在预制体中，滚动换行时复用。
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoomInviteGraphic : MaskableGraphic
    {
        [SerializeField] private Vector2[] _points;
        [SerializeField] private int[] _triangles;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            foreach (var point in _points)
                mesh.AddVert(Rect.NormalizedToPoint(rect, point), color, Vector2.zero);
            for (int i = 0; i < _triangles.Length; i += 3)
                mesh.AddTriangle(_triangles[i], _triangles[i + 1], _triangles[i + 2]);
        }
    }
}
