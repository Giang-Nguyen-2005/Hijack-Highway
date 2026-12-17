using System.Reflection;
using UnityEditor;
using UnityEngine;
using HijackHighway.Gameplay.Vehicles;
public static class Check38 {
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
   var distant=root.Find("Distant tyres").GetComponent<MeshRenderer>();
   void Check(bool expected){
    if(distant.enabled!=expected)throw new System.Exception(prefab.name+" LOD");
    foreach(Transform child in root)
     if(child.name.ToLowerInvariant().Contains("wheel") && child.GetComponent<MeshRenderer>().forceRenderingOff!=expected)
      throw new System.Exception(prefab.name+" original");
   }
   void At(float z,bool expected){car.transform.position=Vector3.forward*z;Call("RotateWheels",1f);Check(expected);}
   At(30,true);At(22,true);At(19,false);At(22,false);At(32,true);
   car.OnHijacked();Check(false);At(40,false);
   car.OnDespawn();StartCar();At(32,true);Call("StopInLane",1f);Check(false);
   car.OnDespawn();StartCar();At(35,true);car.OnDespawn();Check(false);
   Object.DestroyImmediate(car.gameObject);count++;
  }
  if(count!=7)throw new System.Exception("Count "+count);
  Debug.Log("[Check38] PASS "+count);
 }
}
