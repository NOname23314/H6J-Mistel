using UnityEngine;
using UnityEditor;
using System.Linq;
using Mistel3A;
public static class RunwayCheck {
 public static void Run(){
  Physics.simulationMode=SimulationMode.Script;
  var floor=new GameObject("runway").AddComponent<BoxCollider>();
  floor.size=new Vector3(500,1,80000);floor.transform.position=Vector3.down*.5f;
  foreach(bool landing in new[]{false,true}){
   var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/H6JFree.prefab"));
   go.transform.position=new Vector3(0,landing?300:3.324f,-15000);
   var pilot=go.AddComponent<FreeFlight>();
   var rubber=new PhysicMaterial{staticFriction=.14f,dynamicFriction=.045f,frictionCombine=PhysicMaterialCombine.Minimum};
   pilot.Init(Vector3.forward*(landing?190:0),Vector3.zero,34100,new Collider[0],rubber,landing?0:1,new FlightModel.TwinJet(34100,landing?.55f:0));
   var body=go.GetComponent<Rigidbody>();body.interpolation=RigidbodyInterpolation.None;
   var tires=go.GetComponentsInChildren<SphereCollider>();
   Physics.SyncTransforms();
   void Step(){pilot.Tick(.02f);Physics.Simulate(.02f);}
   if(landing){for(int i=0;i<2500;i++)Step();pilot.SetLanding(true);}
   float start=body.position.z,td=0,touchTime=0;
   bool airborne=false,passed=false;
   for(int i=1;i<=9000;i++){
    Step();
    float t=i*.02f,alt=(body.position.y-3.324f)*3.28084f,speed=Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude*1.943844f;
    void Mark(string label)=>Debug.Log($"RUNWAY {label} t={t:F2} ktn={speed:F2} alt={alt:F1} ft={(body.position.z-start)*3.28084f:F1} fpm={body.velocity.y*196.85f:F1}");
    if(!landing){
     if(!airborne && i>50 && tires.All(w=>!w.enabled||w.bounds.min.y>.34f)){airborne=true;Mark("off");}
     if(airborne && alt>=50){Mark("up50");break;}
    }else{
     if(!passed && alt<=50){passed=true;start=body.position.z;Mark("down50");}
     if(td==0 && pilot.FlightStatus().Contains("ROLLOUT")){td=body.position.z;touchTime=t;Mark("touch");}
     if(td!=0 && speed<1){Mark("stop");Debug.Log($"RUNWAY rollout={(body.position.z-td)*3.28084f:F1} duration={t-touchTime:F2}");break;}
    }
   }
   Object.DestroyImmediate(go);
  }
 }
}
