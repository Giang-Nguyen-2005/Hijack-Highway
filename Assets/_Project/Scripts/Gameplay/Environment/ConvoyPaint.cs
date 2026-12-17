using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    public sealed class ConvoyPaint : MonoBehaviour
    {
        private MeshRenderer body;
        private int slot=-1;
        private MaterialPropertyBlock paint;

        internal void Apply(int index)
        {
            if(body==null)
            {
                var model=transform.Find("VisualModel/Sports");
                if(model==null || !model.TryGetComponent(out body)) return;
                var materials=body.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                    if(materials[i]!=null && materials[i].name.StartsWith("Rgs_body_red")) { slot=i; break; }
            }
            if(slot<0) return;
            if(paint==null) paint=new MaterialPropertyBlock();
            Color tint=index==0 ? new Color(1,.51f,.04f) :
                index==1 ? new Color(.04f,.92f,1) : new Color(.94f,.12f,.6f);
            paint.SetColor("_BaseColor",tint);
            paint.SetColor("_Color",tint);
            body.SetPropertyBlock(paint,slot);
        }

        private void OnDisable()
        {
            if(body!=null && slot>=0) body.SetPropertyBlock(null,slot);
        }
    }
}
