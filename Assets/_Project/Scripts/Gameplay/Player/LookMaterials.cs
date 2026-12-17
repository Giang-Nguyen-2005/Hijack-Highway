using UnityEngine;
namespace HijackHighway.Gameplay.Player
{
    internal sealed class LookMaterials : MonoBehaviour
    {
        internal readonly System.Collections.Generic.List<Material> created = new();
        private void OnDestroy() { foreach(var m in created) if(m) Destroy(m); }
    }
}
