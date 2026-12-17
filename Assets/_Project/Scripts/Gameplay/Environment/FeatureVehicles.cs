using UnityEngine;
using Object=UnityEngine.Object;

namespace HijackHighway.Gameplay.Environment
{
    // Decorative trucks have no vehicle scripts. The ramp uses a swept lane check.
    internal sealed class FeatureVehicles
    {
        private readonly Transform van,carrier;
        internal FeatureVehicles()
        {
            van=Build("DollarVault",0);
            // The carrier origin is the low edge, where the swept launch check starts.
            carrier=Build("MobileConveyor",4.365f);
            Hide();
        }

        private static Transform Build(string key,float centre)
        {
            string path="EventTrucks/"+key;
            var root=new GameObject(key).transform;
            var model=Object.Instantiate(Resources.Load<GameObject>(path),root,false);
            model.transform.localPosition=Vector3.forward*centre;
            var paint=Resources.Load<Material>(path+"Surface");
            foreach(var part in model.GetComponentsInChildren<MeshRenderer>())
                part.sharedMaterial=paint;
            return root;
        }

        internal void Show(bool ramp)
        {
            van.gameObject.SetActive(!ramp);
            carrier.gameObject.SetActive(ramp);
        }

        internal void Roll(float x,float z,int side,float t)
        {
            float a=Mathf.SmoothStep(0,1,t);
            float bounce=.34f*Mathf.Sin(t*Mathf.PI);
            van.SetPositionAndRotation(new Vector3(x+side*2.2f*a,1.32f*a+bounce,z),
                Quaternion.Euler(0,side*10*a,-side*90*a));
        }
        internal void MoveRamp(float x,float z) => carrier.position=new Vector3(x,0,z);
        internal void Hide() { if (van) van.gameObject.SetActive(false); if (carrier) carrier.gameObject.SetActive(false); }
        internal void Dispose()
        {
            if (van) Object.Destroy(van.gameObject);
            if (carrier) Object.Destroy(carrier.gameObject);
        }
    }

}
