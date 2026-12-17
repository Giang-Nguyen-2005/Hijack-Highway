using System.IO;
using UnityEngine;

// Disposable copy only: put in Assets/_Project/Scripts/Editor and run with a graphics device:
// Unity -batchmode -quit -executeMethod VerifyFar42.Run
// Renders each traffic model with its original renderers and with the baked distant body.
public static class VerifyFar42 {
 public static void Run(){
  const int W=256,H=192;
  var light=new GameObject("sun").AddComponent<Light>();
  light.type=LightType.Directional; light.transform.rotation=Quaternion.Euler(50,-30,0);
  var cam=new GameObject("cam").AddComponent<Camera>();
  cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=Color.black; cam.fieldOfView=30;
  var rt=new RenderTexture(W,H,24){antiAliasing=1}; cam.targetTexture=rt;
  var sheet=new Texture2D(W*2,H*7,TextureFormat.RGB24,false);
  var read=new Texture2D(W,H,TextureFormat.RGB24,false);
  var paint=Resources.Load<Material>("TrafficFar/Paint");
  int row=0; float worst=0;
  foreach(var prefab in Resources.LoadAll<GameObject>("Vehicles/Traffic")){
   if(!prefab.name.StartsWith("Traffic_"))continue;
   var car=Object.Instantiate(prefab); car.transform.position=Vector3.zero;
   var model=car.transform.Find("VisualModel");
   var far=new GameObject("far"); far.transform.SetParent(model,false);
   far.AddComponent<MeshFilter>().sharedMesh=Resources.Load<Mesh>("TrafficFar/"+prefab.name);
   var farRenderer=far.AddComponent<MeshRenderer>(); farRenderer.sharedMaterial=paint;
   var b=new Bounds(car.transform.position,Vector3.zero);
   foreach(var r in model.GetComponentsInChildren<Renderer>()) if(r!=farRenderer) b.Encapsulate(r.bounds);
   cam.transform.position=b.center+new Vector3(-.8f,.6f,-1.2f).normalized*b.extents.magnitude*4.2f;
   cam.transform.LookAt(b.center);
   long diff=0; int px=0; int[] pixelsA=null;
   for(int pass=0;pass<2;pass++){
    foreach(var r in model.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = pass==0 ? r==farRenderer : r!=farRenderer;
    cam.Render(); RenderTexture.active=rt; read.ReadPixels(new Rect(0,0,W,H),0,0); read.Apply();
    var c=read.GetPixels32();
    sheet.SetPixels32(pass*W,row*H,W,H,c);
    if(pass==0){ pixelsA=new int[c.Length*3]; for(int i=0;i<c.Length;i++){pixelsA[i*3]=c[i].r;pixelsA[i*3+1]=c[i].g;pixelsA[i*3+2]=c[i].b;} }
    else for(int i=0;i<c.Length;i++){
     int d=Mathf.Abs(c[i].r-pixelsA[i*3])+Mathf.Abs(c[i].g-pixelsA[i*3+1])+Mathf.Abs(c[i].b-pixelsA[i*3+2]);
     if(c[i].r+c[i].g+c[i].b>0 || pixelsA[i*3]+pixelsA[i*3+1]+pixelsA[i*3+2]>0){ diff+=d; px++; }
    }
   }
   float mean=px>0?diff/(3f*px):0; worst=Mathf.Max(worst,mean);
   Debug.Log($"[Far42] {prefab.name} coveredPixels={px} meanAbsDiff={mean:F3}/255");
   Object.DestroyImmediate(car); row++;
  }
  File.WriteAllBytes("../far42.png",sheet.EncodeToPNG());
  Debug.Log($"[Far42] worst={worst:F3}/255");
 }
}
