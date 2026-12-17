using System.Reflection;
using UnityEngine;
using HijackHighway.Gameplay.Vehicles;

// Disposable copy only: put in Assets/_Project/Scripts/Editor and run
// Unity -batchmode -quit -executeMethod Check42.Run after baking distant bodies.
public static class Check42 {
 public static void Run(){
  var target = new GameObject("target").transform;
  int count=0;
  foreach(var prefab in Resources.LoadAll<GameObject>("Vehicles/Traffic")){
   if(!prefab.name.StartsWith("Traffic_"))continue;
   var car=Object.Instantiate(prefab).GetComponent<BaseVehicle>();
   void Call(string m,params object[] args)=>typeof(BaseVehicle).GetMethod(m,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(car,args);
   Call("Awake");
   void StartCar(){
    car.OnSpawn();
    Call("BindTrafficWheels",prefab,target);
    car.ConfigureAsTraffic(10f,false);
   }
   StartCar();
   var root=car.transform.Find("VisualModel");
   var tyres=root.Find("Distant tyres").GetComponent<MeshRenderer>();
   var whole=root.Find("Distant body").GetComponent<MeshRenderer>();
   MeshRenderer body=null;
   foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
    if(r!=tyres && r!=whole && !r.name.ToLowerInvariant().Contains("wheel")) body=r;
   // state: 0 near, 1 distant tyres only, 2 single distant draw
   void Check(int state){
    if(whole.enabled!=(state==2) || body.forceRenderingOff!=(state==2) || tyres.enabled!=(state==1))
     throw new System.Exception(prefab.name+" state "+state);
    foreach(Transform child in root)
     if(child.name.ToLowerInvariant().Contains("wheel") && child.GetComponent<MeshRenderer>().forceRenderingOff!=(state!=0))
      throw new System.Exception(prefab.name+" wheels "+state);
   }
   void At(float z,int state){car.transform.position=Vector3.forward*z;Call("RotateWheels",1f);Check(state);}
   At(30,2);At(22,2);At(19,0);At(22,0);At(32,2);
   // Any property block on the body (wreck or gold paint) restores the original body.
   var block=new MaterialPropertyBlock(); block.SetColor("_BaseColor",Color.yellow);
   body.SetPropertyBlock(block);At(33,1);At(19,0);At(32,1);
   body.SetPropertyBlock(null);At(33,2);
   // A swapped body material is never replaced by the baked palette.
   var paint=body.sharedMaterials; var swapped=(Material[])paint.Clone(); swapped[0]=swapped[swapped.Length-1];
   At(19,0);body.sharedMaterials=swapped;At(32,1);body.sharedMaterials=paint;At(19,0);
   At(32,2);car.OnHijacked();Check(0);At(40,0);
   car.OnDespawn();StartCar();At(32,2);Call("StopInLane",1f);Check(0);
   car.OnDespawn();StartCar();At(35,2);car.OnDespawn();Check(0);
   Object.DestroyImmediate(car.gameObject);count++;
  }
  if(count!=7)throw new System.Exception("Count "+count);
  Debug.Log("[Check42] PASS "+count);
 }
}
