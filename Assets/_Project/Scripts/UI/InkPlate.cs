using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// A flat plate with slanted sides, the shape behind the chips, cards and headers of the lobby.
    internal sealed class InkPlate : MaskableGraphic
    {
        private Vector4 cut;            // how far each corner moves: x of the top left, bottom left, top right, bottom right
        private float drop;             // how much lower the bottom right corner sits than the bottom left

        internal static InkPlate Add(Transform parent, string id, float x, float y, float w, float h, Color paint, Vector4 cut = default, float drop = 0f)
        {
            var plate = new GameObject(id, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<InkPlate>();
            plate.rectTransform.SetParent(parent, false);
            plate.rectTransform.anchoredPosition = new Vector2(x, y);
            plate.rectTransform.sizeDelta = new Vector2(w, h);
            plate.color = paint;
            plate.raycastTarget = false;
            plate.cut = cut;
            plate.drop = drop;
            return plate;
        }

        /// The slanted chip: its top edge sits further right than its bottom edge.
        internal static InkPlate Chip(Transform parent, string id, float x, float y, float w, float h, Color paint, float lean = 11f) =>
            Add(parent, id, x, y, w, h, paint, new Vector4(lean, 0f, 0f, -lean));

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            mesh.AddVert(new Vector3(r.xMin + cut.y, r.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin + cut.x, r.yMax), color, Vector2.up);
            mesh.AddVert(new Vector3(r.xMax + cut.z, r.yMax), color, Vector2.one);
            mesh.AddVert(new Vector3(r.xMax + cut.w, r.yMin - drop), color, Vector2.right);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }
    }
}
