using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// Paints one car of the traffic in another colour until it leaves the road.
    public sealed class ConvoyPaint : MonoBehaviour
    {
        private static readonly Color SkillTruck = new Color(.52f, .30f, .82f);     // no other car wears violet
        private MeshRenderer body;
        private int slot = -1;
        private MaterialPropertyBlock paint;

        /// The three supercars of a convoy.
        internal void Apply(int index) => Tint("VisualModel/Sports", "Rgs_body_red",
            index == 0 ? new Color(1f, .51f, .04f) : index == 1 ? new Color(.04f, .92f, 1f) : new Color(.94f, .12f, .6f));

        internal static void MarkSkillTruck(Component car)
        {
            if (!car.TryGetComponent<ConvoyPaint>(out var coat)) coat = car.gameObject.AddComponent<ConvoyPaint>();
            coat.Tint("VisualModel/Pickup", "Rgs_body_dark_green", SkillTruck);
        }

        private void Tint(string path, string material, Color tint)
        {
            if (body == null)
            {
                var model = transform.Find(path);
                if (model == null || !model.TryGetComponent(out body)) return;
                var materials = body.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].name.StartsWith(material)) { slot = i; break; }
            }
            if (slot < 0) return;
            paint ??= new MaterialPropertyBlock();
            paint.SetColor("_BaseColor", tint);
            paint.SetColor("_Color", tint);
            body.SetPropertyBlock(paint, slot);
        }

        private void OnDisable()
        {
            if (body != null && slot >= 0) body.SetPropertyBlock(null, slot);
        }
    }
}
