using UnityEngine;
using UnityEditor;
using System.Linq;
using System.IO;
public class MistelImport: AssetPostprocessor {
 void OnPreprocessModel(){
  var m=(ModelImporter)assetImporter;
  m.animationType=ModelImporterAnimationType.Legacy;
  m.animationCompression=ModelImporterAnimationCompression.Off;
  m.isReadable=true;
  m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
  m.importCameras=m.importLights=false;
 }
}
public static class Pack {
 static string PathOf(string n)=>"Assets/Models/"+n+".fbx";
 static GameObject Model(string n)=>Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(n)));
 static AnimationClip Clip(string n)=>AssetDatabase.LoadAllAssetsAtPath(PathOf(n)).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__"));
 static void Require(bool v,string msg){if(!v)throw new System.Exception(msg);}
 static Transform Find(GameObject g,string n)=>g.GetComponentsInChildren<Transform>(true).Single(t=>t.name==n);
 static void Unpack(GameObject g){if(PrefabUtility.IsPartOfPrefabInstance(g))PrefabUtility.UnpackPrefabInstance(g,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);}
 public static void Run(){
  var root=new GameObject("Mistel");
  var h=new GameObject("H6J");
  h.transform.SetParent(root.transform,false);
  h.transform.localPosition=new Vector3(0,-5.30f,-3);
  var model=Model("GearDeploy"); Unpack(model);
  var axes=new GameObject("Axes").transform; axes.SetParent(h.transform,false); model.name="Airframe";model.transform.SetParent(axes,false);
  axes.localRotation=Quaternion.Euler(0,180,0);
  var anim=model.GetComponent<Animation>()??model.AddComponent<Animation>();
  anim.playAutomatically=false;
  var deploy=Clip("GearDeploy");
  var retract=Clip("GearRetract");
  anim.AddClip(deploy,"GearDeploy");anim.AddClip(retract,"GearRetract");
  deploy.SampleAnimation(model,deploy.length);
  var assembly=Model("MountedReference");Unpack(assembly);
  var kr=Find(assembly,"KR67_REF");
  var carrier=new GameObject("Bracket");
  carrier.transform.SetParent(root.transform,false);
  carrier.transform.localRotation=Quaternion.Euler(0,180,0);
  kr.SetParent(carrier.transform,false);
  Object.DestroyImmediate(assembly);
  foreach(var t in kr.Cast<Transform>().Where(t=>t.name.StartsWith("REF_")).ToArray())Object.DestroyImmediate(t.gameObject);
  kr.localPosition=Vector3.zero; kr.localScale=Vector3.one*100;
  kr.localRotation=Quaternion.Euler(-90,0,0);
  // Bake all bracket meshes to metres in the carrier coordinate system.
  // Keep a stable, unscaled anchor. Animated airframe remains separate.
  var anchor=Find(root,"PylonBase");
  var anchorPosition=anchor.position;
  anchor.name="ImportedBase";
  var frameRoot=new GameObject("PylonBase").transform;
  frameRoot.SetParent(carrier.transform,false);frameRoot.position=anchorPosition;
  foreach(var r in kr.GetComponentsInChildren<MeshRenderer>(true)){
   var mesh=r.GetComponent<MeshFilter>().sharedMesh;
   var baked=new Mesh {name=r.name};
   baked.CombineMeshes(new[]{new CombineInstance{mesh=mesh,transform=frameRoot.worldToLocalMatrix*r.transform.localToWorldMatrix}});
   baked.RecalculateBounds();
   var path="Assets/Bracket_"+r.name+".asset";
   AssetDatabase.CreateAsset(baked,path);
   var piece=new GameObject(r.name);
   piece.transform.SetParent(frameRoot,false);
   piece.AddComponent<MeshFilter>().sharedMesh=baked;
   var visible=piece.AddComponent<MeshRenderer>();
   visible.sharedMaterial=r.sharedMaterial;
   visible.allowOcclusionWhenDynamic=false;
   if(r.name.StartsWith("Mistel_Strut"))Debug.Log("CHECK strut "+visible.bounds+" material "+visible.sharedMaterial.color);
  }
  Object.DestroyImmediate(kr.gameObject);
  var proxy=Model("H6J_Colliders");
  Clip("H6J_Colliders").SampleAnimation(proxy,2);
  proxy.transform.SetParent(axes,false);
  
  foreach(var mf in proxy.GetComponentsInChildren<MeshFilter>()){
   var t=mf.transform;
   if(!t.name.StartsWith("COL_"))continue;
   var g=new GameObject(t.name);
   var b=mf.sharedMesh.bounds;
   g.transform.position=t.TransformPoint(b.center);
   g.transform.rotation=t.rotation;
   var size=Vector3.Scale(b.size,t.lossyScale);
   bool wheel=int.TryParse(t.name.Substring(4),out _);
   if(wheel){
    var hinge=Find(model,t.parent.name);
    g.transform.SetParent(hinge,true);
    g.AddComponent<SphereCollider>().radius=size.y/2;
   }else{
    g.transform.SetParent(h.transform,true);
    int count=t.name=="COL_Body"?6:t.name.StartsWith("COL_Panel_")?2:1;
    int axis=count==2?0:size.y>size.z?1:2;
    var step=Vector3.zero;step[axis]=size[axis]/count;
    size[axis]=step[axis];
    for(int i=0;i<count;i++){
     var segment=count==1?g:new GameObject(t.name+"_"+i);
     if(count>1)segment.transform.SetParent(g.transform,false);
     var box=segment.AddComponent<BoxCollider>();
     box.size=size;box.center=step*(i-(count-1)*.5f);
    }
   }
  }
  foreach(var box in h.GetComponentsInChildren<BoxCollider>())
   if(Mistel3A.AirframeRig.MainWing(box))Mistel3A.AirframeRig.FitWing(box,h.transform);
  Object.DestroyImmediate(proxy);
  foreach(var mf in model.GetComponentsInChildren<MeshFilter>()){
   string n=mf.name;
   if(!(n.Contains("aileron")||n.Contains("elevator")||n.Contains("rudder")||n.Contains("_flap_89")||n.Contains("_flap_90")))continue;
   var b=mf.sharedMesh.bounds;
   int axis=b.size.x>b.size.y?0:1;
   if(b.size.z>b.size[axis])axis=2;
   for(int i=0;i<2;i++){
    var part=new GameObject("COL_Surface_"+n+"_"+i);
    part.transform.SetParent(mf.transform,false);
    var box=part.AddComponent<BoxCollider>();
    var size=b.size;size[axis]*=.5f;
    var center=b.center;center[axis]+=(i-.5f)*size[axis];
    box.center=center;box.size=size;
   }
  }
  Require(Find(root,"PylonBase").position.y<-.79f && Mathf.Abs(Find(root,"PylonBase").position.y+.8f)<.005f,"base "+Find(root,"PylonBase").position);
  PrefabUtility.SaveAsPrefabAsset(root,"Assets/Mistel.prefab");
  // Keep the validated animated transforms and substitute the standalone FBX meshes.
  var solo=Object.Instantiate(h);
  solo.name="H6JFree";solo.transform.position=Vector3.zero;
  var source=Model("H6J");
  int meshes=0;
  foreach(var mf in solo.GetComponentsInChildren<MeshFilter>()){
   var original=Find(source,mf.name).GetComponent<MeshFilter>();
   Require(original.sharedMesh.vertexCount==mf.sharedMesh.vertexCount,"mesh "+mf.name);
   mf.sharedMesh=original.sharedMesh;meshes++;
  }
  Object.DestroyImmediate(source);
  PrefabUtility.SaveAsPrefabAsset(solo,"Assets/H6JFree.prefab");
  Object.DestroyImmediate(solo);
  var baseOnly=new GameObject("Separated");
  var frame=Model("PylonSeparated"); Unpack(frame);
  frame.transform.SetParent(baseOnly.transform,false); frame.transform.localPosition=new Vector3(0,-.8f,0);
  baseOnly.transform.rotation=Quaternion.identity;
  frame.transform.localRotation=Quaternion.Euler(0,180,0)*frame.transform.localRotation;
  Debug.Log("CHECK separated base "+frame.transform.localPosition+" parts="+frame.GetComponentsInChildren<Renderer>().Length+" meshes="+meshes);
  Require(frame.GetComponentsInChildren<Renderer>().Length==6,"separated bracket");
  PrefabUtility.SaveAsPrefabAsset(baseOnly,"Assets/Separated.prefab");
  Object.DestroyImmediate(baseOnly);
  Directory.CreateDirectory("../bundle");
  var spec=new AssetBundleBuild{assetBundleName="mistel3a",assetNames=new[]{"Assets/Mistel.prefab","Assets/H6JFree.prefab","Assets/Separated.prefab"}};
  Require(BuildPipeline.BuildAssetBundles("../bundle",new[]{spec},BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.StandaloneWindows64)!=null,"bundle build");
  var bundle=AssetBundle.LoadFromFile(Path.GetFullPath("../bundle/mistel3a"));
  var copy=Object.Instantiate(bundle.LoadAsset<GameObject>("Mistel"));
  var fittings=copy.GetComponentsInChildren<Renderer>();
  foreach(var prefix in new[]{"Mistel_Strut","Mistel_Foot","Mistel_Shoe","ExplosiveBolts"}){
   int count=fittings.Count(r=>r.name.StartsWith(prefix));
   Debug.Log("CHECK "+prefix+" "+count);
   Require(count==(prefix=="Mistel_Strut"||prefix=="Mistel_Foot"?6:2),prefix);
  }
  foreach(var r in fittings.Where(x=>x.name.StartsWith("Mistel_Strut")))
    Require(r.enabled && r.bounds.size.y>2 && r.bounds.min.y> -5.2 && r.bounds.max.y<-.8 && Mathf.Abs(r.bounds.center.x)<1.5f,"strut scale or location "+r.bounds);
  var a=copy.GetComponentInChildren<Animation>();
  var wheels=copy.GetComponentsInChildren<SphereCollider>();
  var boxes=copy.GetComponentsInChildren<BoxCollider>();
  Require(wheels.Length==5&&boxes.Length==39,"collider counts");
  foreach(var n in new[]{"GearDeploy","GearRetract"}){
   var clip=a.GetClip(n);
   Require(clip&&Mathf.Abs(clip.length-2)<.01f,n);
   clip.SampleAnimation(a.gameObject,n=="GearDeploy"?2:0);
   Physics.SyncTransforms();
   float y=wheels.Min(w=>w.bounds.min.y);
   Debug.Log("CHECK "+n+" ground="+y+" boxes="+boxes.Length+" nose="+Find(copy,"vehicle#probe_23").GetComponent<Renderer>().bounds.center);
   Require(Mathf.Abs(y+8.623833f)<.006f&&Find(copy,"vehicle#probe_23").GetComponent<Renderer>().bounds.center.z>14,"axes/ground");
  }
  Debug.Log("CHECK textures="+copy.GetComponentsInChildren<Renderer>().SelectMany(r=>r.sharedMaterials).Select(m=>m.mainTexture).Where(t=>t).Distinct().Count());
  var routed=new Mistel3A.MountedGear(a,wheels);
  foreach(bool down in new[]{false,true,false,true}){
   routed.Request(down);
   for(int i=0;i<105;i++)routed.Tick(.02f);
   Physics.SyncTransforms();
   Require(wheels.All(w=>w.enabled==down),"mounted gear");
   Require((copy.transform.InverseTransformPoint(wheels.Single(w=>w.name=="COL_82").transform.position).y<-7)==down,"wheel animation");
  }
  foreach(float sign in new[]{-1f,1f}){
   var force=Mistel3A.MountedGear.GroundForce(Vector3.forward,Vector3.up,Vector3.forward*6,sign*25,0,true);
   Require(force.x*sign>0 && Vector3.Cross(Vector3.forward*8,force).y*sign>0,"steering");
  }
  Require(Mistel3A.Suspension.Support(.1f,-1)>Mistel3A.Suspension.Support(.1f,0) && Mistel3A.Suspension.Support(.1f,1)==0,"spring damping");
  float Resistance(float brake)=>-Mistel3A.MountedGear.GroundForce(Vector3.forward,Vector3.up,Vector3.forward*10,0,brake,false).z;
  Require(Resistance(0)>0 && Resistance(1)>Resistance(0)*5,"brakes");
  Debug.Log("CHECK suspension, rolling and brake force OK");
  Debug.Log("CHECK mounted retract/deploy twice, wheel colliders and left/right yaw OK");
  Object.DestroyImmediate(root);
  copy.transform.position=new Vector3(0,8.623833f,0);
  foreach(var box in boxes)box.enabled=false;
  var floor=new GameObject("floor").AddComponent<BoxCollider>();
  floor.size=new Vector3(400,1,400);floor.transform.position=Vector3.down*.5f;
  var wall=new GameObject("door").AddComponent<BoxCollider>();
  wall.size=new Vector3(1,20,60);wall.transform.position=new Vector3(8,6,0);
  Physics.SyncTransforms();
  var upper=new GameObject("KR test");
  upper.transform.position=copy.transform.position;
  copy.transform.SetParent(upper.transform,true);
  var wing=upper.AddComponent<BoxCollider>();wing.size=new Vector3(17,1,2);
  var dormant=upper.AddComponent<SphereCollider>();dormant.enabled=false;
  var guard=new Mistel3A.CarrierGuard();
  guard.Suppress(upper.transform,copy.transform,new Collider[0]);
  var contacts=new Collider[128];
  Require(!wing.enabled && guard.Count==1 && guard.Blocked(upper.transform,contacts) && wheels.All(w=>w.enabled),"upper wing guard");
  wing.enabled=true;
  guard.Suppress(upper.transform,copy.transform,new Collider[0]);
  Require(!wing.enabled,"guard repeat");
  var separate=new GameObject("Detached upper physics").AddComponent<Rigidbody>();
  separate.isKinematic=true;
  separate.transform.position=upper.transform.position;
  var separateShape=separate.gameObject.AddComponent<BoxCollider>();
  var originalTensor=separate.inertiaTensor;
  guard.Preserve(separate);
  guard.Include(separate.transform,separate,null,copy.transform,new Collider[0]);
  Require(!separate.automaticInertiaTensor && (separate.inertiaTensor-originalTensor).magnitude<.001f,"part inertia frozen");
  Require(!separate.detectCollisions && !separateShape.enabled,"outside hierarchy");
  upper.transform.position+=Vector3.forward*90;
  separate.transform.position=upper.transform.position;
  Physics.SyncTransforms();
  Require(!guard.Blocked(upper.transform,contacts),"wing clear");
  guard.Restore(new Collider[0]);
  Require(separate.automaticInertiaTensor,"part inertia released");
  Require(separate.detectCollisions && separateShape.enabled,"restore secondary");
  Object.DestroyImmediate(separate.gameObject);
  Require(wing.enabled && !dormant.enabled,"restore previous colliders only");
  upper.transform.position-=Vector3.forward*90;
  copy.transform.SetParent(null,true);
  Object.DestroyImmediate(upper);
  Physics.SyncTransforms();
  Debug.Log("CHECK carrier guard, 5 wheels, re-enable suppression and restore OK");
  var gate=new Mistel3A.ExitGate();
  var buffer=new Collider[128];
  bool Blocked()=>Mistel3A.ExitGate.Blocked(boxes,copy.transform,buffer);
  Require(Blocked(),"door must overlap disabled wing");
  for(int i=0;i<4;i++)Require(!gate.Ready(90,80,Blocked()),"blocked");
  Require(wheels.Count(w=>Mathf.Abs(w.bounds.min.y)<.006f && w.enabled)==3,"ground contact");
  copy.transform.position+=Vector3.forward*80;
  Physics.SyncTransforms();
  Require(!Blocked(),"clear path");
  float rear=Mistel3A.ExitGate.RearDistance(boxes,Vector3.forward*80,copy.transform.position);
  Require(rear<70 && rear>45,"tail clearance "+rear);
  Debug.Log("CHECK rear distance at root 80m = "+rear);
  for(int i=0;i<4;i++)Require(!gate.Ready(79,80,false),"short taxi");
  Require(!gate.Ready(80,80,false)&&!gate.Ready(80,80,false)&&gate.Ready(80,80,false),"threshold");
  Require(!gate.Ready(80,80,true)&&!gate.Ready(80,100,false),"reset and reconfigure");
  Debug.Log("CHECK exit gate: disabled wing overlap, wheel contacts, distance, clearance, reset OK");
  var free=Object.Instantiate(bundle.LoadAsset<GameObject>("H6JFree"));
  var gear=free.GetComponentInChildren<Animation>();
  foreach(var clipName in new[]{"GearDeploy","GearRetract"}){
   var action=gear.GetClip(clipName);
   foreach(float time in new[]{0f,1f,2f}){
    action.SampleAnimation(gear.gameObject,time);
    Physics.SyncTransforms();
    float low=free.GetComponentsInChildren<SphereCollider>().Min(w=>w.bounds.min.y);
    Debug.Log("CHECK free "+clipName+" "+time+" "+low);
    if(time!=1)Require((low<-3)==((time==2)==(clipName=="GearDeploy")),"gear endpoint");
   }
  }
  Require(free.GetComponentsInChildren<Collider>().Length==44,"free contacts");
  var separated=Object.Instantiate(bundle.LoadAsset<GameObject>("Separated"));
  Require(separated.GetComponentsInChildren<Renderer>().All(r=>Mathf.Abs(r.bounds.center.y+.9f)<.2f),"base height");
  var rig=copy.transform.Find("H6J").gameObject.AddComponent<Mistel3A.AirframeRig>();
  rig.Bind();
  Require(rig.Count==7,"surface count "+rig.Count);
  var surfaces=rig.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.Contains("aileron")||r.name.Contains("elevator")||r.name.Contains("rudder")||r.name.Contains("_flap_89")||r.name.Contains("_flap_90")).ToArray();
  var rotations=surfaces.Select(r=>r.transform.rotation).ToArray();
  rig.Drive(1,1,1,1);rig.Pose(1);
  for(int i=0;i<rotations.Length;i++)Require(Quaternion.Angle(surfaces[i].transform.rotation,rotations[i])>10,"hinge "+i);
  for(int i=0;i<rotations.Length;i++)if(surfaces[i].name.Contains("elevator")){
   var delta=surfaces[i].transform.rotation*Quaternion.Inverse(rotations[i]);
   Require((delta*rig.transform.forward).y>0,"elevator reversed");
  }
  Require(boxes.Count(b=>b.name.StartsWith("COL_Surface_"))==14,"surface boxes");
  foreach(var box in boxes)box.enabled=true;
  Physics.SyncTransforms();
  var rudder=boxes.First(b=>b.name.StartsWith("COL_Surface_") && b.name.Contains("rudder"));
  rig.Protected=true;
  rig.Hit(rudder.bounds.center,1,rudder);
  Require(rudder.enabled && rig.Health==1,"spawn damage guard");
  rig.Protected=false;
  rig.Hit(rudder.bounds.center,1,rudder);
  rig.Pose(1);
  Require(rudder.enabled && rudder.transform.parent.GetComponent<Renderer>().enabled &&
     Quaternion.Angle(rudder.transform.parent.rotation,rotations[System.Array.IndexOf(surfaces,rudder.transform.parent.GetComponent<MeshRenderer>())])>25 &&
     surfaces.Where(r=>r.name.Contains("elevator")).All(r=>r.enabled),"isolated rudder loss");
  var wingParts=boxes.Where(b=>Mistel3A.AirframeRig.MainWing(b)).ToArray();
  Require(wingParts.Length==12,"main wing count");
  void ProbeWing(Vector3 point){
    var ray=new Ray(rig.transform.TransformPoint(point)+Vector3.up*10,Vector3.down);
    Require(wingParts.Any(b=>b.enabled && !b.isTrigger && b.Raycast(ray,out _,20)),"missing wing "+point);
  }
  Physics.SyncTransforms();
  foreach(int side in new[]{-1,1}){
   foreach(var station in new[]{new Vector3(side*3,0,2.29f),new Vector3(side*8,0,-1.044f),new Vector3(side*15,0,-5.62f),new Vector3(side*17,0,-6.95f)})ProbeWing(station);
  }
  rig.Protected=true;
  rig.Hit(rig.transform.TransformPoint(new Vector3(-13,0,-5)),1f,wingParts.First(b=>b.name.StartsWith("COL_Panel_-")));
  rig.Protected=false;
  Physics.SyncTransforms();
  Require(rig.Debris.Count==1 && rig.Debris[0].GetComponentsInChildren<BoxCollider>().Length>=4,"detached wing");
  ProbeWing(new Vector3(-3,0,2.29f));
  Debug.Log("CHECK both wing roots, midspans, tips and physical wing separation");
  Require(rig.Health>0 && rig.Health<1 && surfaces.Any(r=>!r.enabled) && wingParts.Count(b=>b.enabled)==8,"damage");
  var replica=Object.Instantiate(free);
  var inherited=replica.AddComponent<Mistel3A.AirframeRig>();
  inherited.Bind();inherited.CopyFrom(rig);
  Require(inherited.Health==rig.Health && inherited.GetComponentsInChildren<BoxCollider>().Any(b=>b.name==rudder.name&&b.enabled)
    && inherited.GetComponentsInChildren<BoxCollider>().Count(b=>Mistel3A.AirframeRig.MainWing(b)&&b.enabled)==8,"inherited damage");
  Object.DestroyImmediate(replica);replica=Object.Instantiate(free);inherited=replica.AddComponent<Mistel3A.AirframeRig>();inherited.Bind();
  var skin=inherited.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.StartsWith("vehicle#") && (!m.name.Contains("gear") || m.name.Contains("__f_gear_"))).ToArray();
  int triangles=skin.Sum(m=>m.sharedMesh.triangles.Length);
  foreach(var impact in new[]{new Vector3(0,0,14),new Vector3(0,1,-15),new Vector3(12,0,-4)}){
   var before=skin.Select(m=>m.sharedMesh.vertices).ToArray();
   inherited.Hit(replica.transform.TransformPoint(impact),1);
   int detached=inherited.Debris.Sum(part=>part.GetComponentsInChildren<MeshFilter>().Sum(m=>m.sharedMesh.triangles.Length));
   Require(detached>0 && skin.Sum(m=>m.sharedMesh.triangles.Length)+detached==triangles,"separated triangle conservation");
   Require(inherited.Debris.All(part=>part.GetComponent<Rigidbody>() && part.GetComponentInChildren<BoxCollider>() && part.GetComponentInChildren<MeshRenderer>()),"physical pieces");
   Require(skin.Select((m,i)=>!m.sharedMesh.vertices.SequenceEqual(before[i])).Any(x=>x),"crumpled "+impact);
  }
  Require(inherited.Debris.Count==4,"all sections");
  Require(!inherited.GetComponentsInChildren<SphereCollider>().Any(w=>w.name=="COL_82") &&
    inherited.Debris.Single(d=>d.name.EndsWith("nose")).GetComponentsInChildren<MeshRenderer>().Any(r=>r.name.StartsWith("vehicle#82_")),"nose wheel follows nose");
  Require(skin.All(m=>!m.GetComponent<Renderer>().HasPropertyBlock()),"original paint");
  foreach(var part in inherited.Debris.Concat(rig.Debris)){
   foreach(var mf in part.GetComponentsInChildren<MeshFilter>())Object.DestroyImmediate(mf.sharedMesh);
   Object.DestroyImmediate(part);
  }
  Debug.Log("CHECK separate wreckage triangles "+triangles+" and secondary inertia OK");
  Object.DestroyImmediate(replica);
  Debug.Log("CHECK spawn protection, isolated rudder and damage inheritance OK");
  Debug.Log("CHECK 7 control surfaces, localized damage and external rigidbody OK");
  Object.DestroyImmediate(copy);Object.DestroyImmediate(separated);Object.DestroyImmediate(wall.gameObject);
  floor.size=new Vector3(200,1,60000);
  free.transform.position=new Vector3(0,300,-10000);
  var pilot=free.AddComponent<Mistel3A.FreeFlight>();
  var start=new Vector3(0,0,190);
  var spin=new Vector3(.01f,0,.02f);
  var rubber=new PhysicMaterial {staticFriction=.025f,dynamicFriction=.015f,frictionCombine=PhysicMaterialCombine.Minimum};
  var parent=new GameObject("CarrierTest").AddComponent<BoxCollider>();
  parent.transform.position=free.transform.position+Vector3.up*5.3f;
  pilot.Init(start,spin,34100,new Collider[]{parent},rubber);
  var body=free.GetComponent<Rigidbody>();
  Require(body.velocity==start && body.angularVelocity==spin,"inheritance");
  var first=free.GetComponentInChildren<BoxCollider>();
  Require(Physics.GetIgnoreCollision(first,parent),"initial isolation");
  body.interpolation=RigidbodyInterpolation.None;
  Physics.simulationMode=SimulationMode.Script;
  Physics.SyncTransforms();
  void Step(int steps){
    for(int i=0;i<steps;i++){pilot.Tick(.02f);Physics.Simulate(.02f);}
    Debug.Log("CHECK flight "+body.position+" v="+body.velocity+" euler="+body.rotation.eulerAngles);
  }
  body.isKinematic=true;
  foreach(int side in new[]{-1,1}){
   var wingTest=Object.Instantiate(bundle.LoadAsset<GameObject>("H6JFree"));
   wingTest.transform.SetPositionAndRotation(new Vector3(0,20,-19000),Quaternion.Euler(0,0,side*90));
   var wingBody=wingTest.AddComponent<Rigidbody>();wingBody.mass=34100;
   var doorTest=new GameObject("test hangar").AddComponent<BoxCollider>();
   doorTest.transform.position=new Vector3(0,2,-19000);doorTest.size=new Vector3(80,.2f,80);
   foreach(var c in wingTest.GetComponentsInChildren<Collider>()){
    c.enabled=Mistel3A.AirframeRig.MainWing(c);
    if(c.enabled)Physics.IgnoreCollision(c,doorTest,true);
   }
   wingBody.constraints=RigidbodyConstraints.FreezeRotation|RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezePositionZ;
   Physics.SyncTransforms();
   for(int j=0;j<120;j++)Physics.Simulate(.02f);
   Debug.Log("CHECK banked wing contact "+side+" height="+wingBody.position.y);
   Require(Mathf.Abs(wingBody.position.y-17.05f)<.15f && Mathf.Abs(wingBody.velocity.y)<.2f,"wing ground support");
   Object.DestroyImmediate(wingTest);Object.DestroyImmediate(doorTest.gameObject);
  }
  body.isKinematic=false;body.velocity=start;body.angularVelocity=spin;
  Step(2500);
  Require(!Physics.GetIgnoreCollision(first,parent),"clear after release");
  Require(Mathf.Abs(body.velocity.y)<1 && Mathf.Abs(body.velocity.magnitude-250)<5 && body.position.y>250,"cruise");
  Require(free.GetComponentsInChildren<SphereCollider>().All(w=>!w.enabled),"retract");
  Require(pilot.FlightStatus().Contains("CRUISE"),"cruise display");
  pilot.SetLanding(true);
  Require(pilot.FlightStatus().Contains("LANDING"),"landing display");
  Step(5000);
  Require(body.position.y>2 && body.position.y<4 && body.velocity.magnitude<3,"rollout");
  foreach(float entrySpeed in new[]{30f,50f})foreach(bool protectedTaxi in new[]{true,false}){
   var test=Object.Instantiate(bundle.LoadAsset<GameObject>("H6JFree"));
   var clipRig=test.GetComponentInChildren<Animation>();
   clipRig.GetClip("GearDeploy").SampleAnimation(clipRig.gameObject,2);
   test.transform.position=new Vector3(0,3.5f,-24000);
   var rb=test.AddComponent<Rigidbody>();rb.mass=58340;
   rb.centerOfMass=new Vector3(0,5.30f,3);
   var stops=test.GetComponentsInChildren<SphereCollider>();
   foreach(var c in stops){c.sharedMaterial=rubber;c.isTrigger=protectedTaxi;}
   foreach(var c in test.GetComponentsInChildren<BoxCollider>())c.enabled=!protectedTaxi||Mistel3A.AirframeRig.MainWing(c);
   rb.inertiaTensorRotation=Quaternion.identity;rb.inertiaTensor=rb.mass*new Vector3(40,75,35);
   var noseStop=stops.Single(w=>w.name=="COL_82");
   var tireMesh=test.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name.StartsWith("vehicle#82_"));
   var suspension=new Mistel3A.Suspension();suspension.Bind(test.transform);
   Physics.SyncTransforms();rb.velocity=Vector3.forward*entrySpeed;
   float low=100,visibleLow=100;
   for(int k=0;k<650;k++){
    foreach(var w in stops)suspension.Apply(rb,w,test.transform,rb.mass,0,k<50 || (entrySpeed>40 && k<150 && k%40>=20)?0:1,out _);
    suspension.Animate(test.transform.up,true,.02f);
    Physics.Simulate(.02f);
    if(k>=50){
     low=Mathf.Min(low,noseStop.bounds.min.y);
     visibleLow=Mathf.Min(visibleLow,tireMesh.bounds.min.y);
    }
   }
   Debug.Log($"CHECK emergency brake entry={entrySpeed} trigger={protectedTaxi} stop={low:F4} visible={visibleLow:F4} speed={rb.velocity.magnitude:F3}");
   Require(low>=0 && visibleLow>-.02f && rb.velocity.magnitude<.2f,"nose wheel brake penetration");
   Object.DestroyImmediate(test);
  }
  var skid=Object.Instantiate(bundle.LoadAsset<GameObject>("H6JFree"));
  var skidAnim=skid.GetComponentInChildren<Animation>();
  skidAnim.GetClip("GearDeploy").SampleAnimation(skidAnim.gameObject,2);
  skid.transform.position=new Vector3(0,3.65f,-20000);
  var truck=skid.AddComponent<Rigidbody>();truck.mass=52000;truck.velocity=Vector3.forward*15+Vector3.down;
  var tires=skid.GetComponentsInChildren<SphereCollider>();
  Physics.SyncTransforms();
  // Mounted KR datum lies 3 m ahead of the lower aircraft origin.
  truck.centerOfMass=Vector3.forward*3;
  var taxiInertia=new Mistel3A.TaxiInertia();taxiInertia.Capture(truck);taxiInertia.Hold();
  foreach(var shape in skid.GetComponentsInChildren<BoxCollider>())shape.enabled=false;
  var threshold=new GameObject("hangar threshold").AddComponent<BoxCollider>();
  threshold.transform.position=new Vector3(0,.45f,-19994);threshold.size=new Vector3(24,.9f,.25f);
  foreach(var wheel in tires){
   wheel.sharedMaterial=rubber;wheel.isTrigger=true;
   Physics.IgnoreCollision(wheel,threshold,true);
  }
  var bogies=tires.Select(w=>w.transform.parent).Distinct().Where(t=>t.name.StartsWith("Bogie_")).ToArray();
  var initialPitch=bogies.Select(t=>t.localRotation).ToArray();
  Require(bogies.Length==2,"two bogies");
  float AxleSlope(Transform bogie){
   var pair=bogie.GetComponentsInChildren<SphereCollider>();
   return Mathf.Abs((pair[0].transform.position-pair[1].transform.position).normalized.y);
  }
  Require(bogies.All(t=>AxleSlope(t)>.12f),"unloaded bogie pitch");
  var springs=new Mistel3A.Suspension();
  springs.Bind(skid.transform);
  var visibleGear=skid.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.Contains("gear_wheel")||m.transform.parent.name.StartsWith("Piston_")).ToArray();
  var rest=visibleGear.Select(m=>m.transform.localPosition).ToArray();
  springs.Animate(skid.transform.up,true,.1f);
  Require(visibleGear.Length==7 && visibleGear.Select((m,i)=>m.transform.parent.TransformVector(m.transform.localPosition-rest[i]).y).All(y=>Mathf.Abs(y+.18f)<.002f),"suspension droop "+visibleGear.Length);
  springs.Animate(skid.transform.up,false,.1f);
  Require(visibleGear.Select((m,i)=>m.transform.localPosition==rest[i]).All(x=>x),"suspension reset");
  float maxStroke=-1;
  Physics.SyncTransforms();
  for(int i=0;i<250;i++){
   foreach(var wheel in tires)springs.Apply(truck,wheel,skid.transform,truck.mass,0,i<50?0:1,out _);
   springs.Animate(skid.transform.up,true,.02f);
   maxStroke=Mathf.Max(maxStroke,visibleGear.Select((m,k)=>m.transform.parent.TransformVector(m.transform.localPosition-rest[k]).y).Max());
   Physics.Simulate(.02f);
   if(i==49){
    Debug.Log("CHECK threshold "+truck.position+" speed="+truck.velocity);
    Require(truck.position.z>-19988 && truck.position.y>2.9f,"ray supported doorway");
    foreach(var shape in skid.GetComponentsInChildren<BoxCollider>())shape.enabled=true;
    foreach(var wheel in tires)wheel.isTrigger=false;
    Object.DestroyImmediate(threshold.gameObject);taxiInertia.Restore();
   }
   if(i==49)Require(truck.velocity.z>12 && truck.velocity.z<15,"rolling resistance");
  }
  Debug.Log("CHECK visibleGear compression "+maxStroke);
  Require(maxStroke>.01f && maxStroke<=.161f,"visibleGear compression");
  Debug.Log("CHECK manual brake "+truck.velocity+" position="+truck.position);
  Require(truck.velocity.magnitude<.5f && truck.position.y>3 && truck.position.y<3.6f,"manual brake stop");
  Debug.Log("CHECK loaded bogie slopes "+AxleSlope(bogies[0])+" "+AxleSlope(bogies[1]));
  Require(bogies.All(t=>AxleSlope(t)<.015f),"loaded bogies level");
  foreach(var w in tires)Debug.Log("CHECK tire "+w.name+" "+(w.bounds.center-truck.position)+" bottom="+w.bounds.min.y);
  foreach(float direction in new[]{-1f,1f}){
   truck.velocity=skid.transform.forward*8;truck.angularVelocity=Vector3.zero;
   for(int i=0;i<25;i++){
    foreach(var tire in tires)springs.Apply(truck,tire,skid.transform,truck.mass,20*direction,0,out _);
    springs.Animate(skid.transform.up,true,.02f);
    Physics.Simulate(.02f);
   }
   Debug.Log("CHECK contact-only steering "+direction+" yaw="+truck.angularVelocity.y);
   Require(truck.angularVelocity.y*direction>.01f,"wheel steering yaw");
  }
  for(int i=0;i<20;i++)springs.Animate(skid.transform.up,true,.02f);
  Require(bogies.Select((t,i)=>Quaternion.Angle(initialPitch[i],t.localRotation)<.1f).All(x=>x),"bogies return airborne");
  Debug.Log("CHECK peak pin gap "+springs.PinError);
  Require(springs.PinError<.001f,"link pin error");
  Object.DestroyImmediate(skid);
  var cab=new GameObject("cockpit").AddComponent<Rigidbody>();
  var radome=new GameObject("nose").AddComponent<Rigidbody>();
  cab.transform.position=new Vector3(0,500,0);radome.transform.position=cab.transform.position+Vector3.forward*3;
  cab.mass=800;radome.mass=400;cab.useGravity=radome.useGravity=false;
  cab.gameObject.AddComponent<BoxCollider>();radome.gameObject.AddComponent<BoxCollider>();
  cab.solverIterations=radome.solverIterations=24;
  Physics.SyncTransforms();
  Debug.Log("CHECK nose initial "+cab.position+" "+radome.position);
  Mistel3A.CarrierGuard.Brace(radome,cab);
  float worstGap=0;
  for(int i=0;i<200;i++){
    cab.AddTorque(Vector3.up*(i%80<40?1:-1),ForceMode.Acceleration);
    Physics.Simulate(.02f);
    worstGap=Mathf.Max(worstGap,(radome.position-cab.position-cab.rotation*Vector3.forward*3).magnitude);
  }
  Debug.Log("CHECK simulated nose yaw drift "+worstGap);
  Require(worstGap<.01f,"nose brace");
  Object.DestroyImmediate(radome.gameObject);Object.DestroyImmediate(cab.gameObject);
  var crash=new GameObject("mounted crash").AddComponent<Rigidbody>();
  crash.mass=58340;crash.velocity=new Vector3(15,22,0);
  Mistel3A.AirframeRig.Settle(crash,Vector3.up);
  Require(crash.velocity.y==0 && crash.velocity.x==15 && crash.useGravity,"mounted rebound");
  Object.DestroyImmediate(crash.gameObject);
  var sim=new Mistel3A.FlightModel{Jets=new Mistel3A.FlightModel.TwinJet(34100)};
  var testBody=new GameObject("Loaded thrust test").AddComponent<Rigidbody>();
  testBody.mass=58340;testBody.useGravity=false;testBody.position=Vector3.up*500;
  for(int i=0;i<200;i++){
   sim.MountedStep(testBody,.02f,1,0,0,0,0,1);Physics.Simulate(.02f);
  }
  Require(testBody.velocity.z>7 && sim.Jets.Fuel<8000,"loaded acceleration");
  testBody.velocity=Vector3.forward*105;
  sim.MountedStep(testBody,.02f,1,1,1,1,1,1);Physics.Simulate(.02f);
  var rates=testBody.angularVelocity;
  Require(rates.x<0 && rates.y>0 && rates.z<0 && testBody.velocity.y>0,"three axes and flap lift");
  Debug.Log("CHECK mounted thrust, flap and three axes OK");
  foreach(float speed in new[]{0f,70f,105f,230f}){
   var pilotModel=new Mistel3A.FlightModel{Jets=new Mistel3A.FlightModel.TwinJet(34100)};
   testBody.mass=34860;testBody.rotation=Quaternion.identity;testBody.angularVelocity=Vector3.zero;
   for(int tick=0;tick<200;tick++){
    testBody.velocity=testBody.rotation*Vector3.forward*speed;
    pilotModel.MountedStep(testBody,.02f,0,tick<50?1:0,0,0,1,1,50550);
    Physics.Simulate(.02f);
    if(tick==49){
     float rate=-testBody.angularVelocity.z*Mathf.Rad2Deg;
     Debug.Log($"CHECK pilot speed={speed} roll={rate:F2}");
     Require(speed==0?Mathf.Abs(rate)<.01f:rate>9 && rate<45,"manual roll rate");
    }
   }
   Require(testBody.angularVelocity.magnitude<.04f,"neutral damping");
   testBody.rotation=Quaternion.identity;testBody.velocity=Vector3.forward*speed;
   pilotModel.MountedStep(testBody,.02f,0,0,1,0,1,1,50550);Physics.Simulate(.02f);
   float extra=testBody.velocity.y/.02f*34860/50550;
   Debug.Log($"CHECK pilot lift speed={speed} extra={extra:F2} neutral={testBody.angularVelocity.magnitude:F3}");
   Require(speed==0||speed>170?Mathf.Abs(extra)<.01f:extra>1.5f,"flap envelope");
  }
  Object.DestroyImmediate(testBody.gameObject);
  var testEngine=new Mistel3A.FlightModel.TwinJet(34100);
  float initialFuel=testEngine.Fuel;
  for(int i=0;i<200;i++)testEngine.Run(1,.02f,1);
  Require(testEngine.LeftRPM>.99f && testEngine.RightRPM>.99f && testEngine.Fuel<initialFuel,"two engines");
  testEngine.LeftFuel=0;
  float single=testEngine.Run(1,.02f,1);
  Require(Mathf.Abs(single-Mistel3A.FlightModel.Thrust*.5f)<1,"one dry tank");
  testEngine.RightFuel=0;
  Require(testEngine.Run(1,.02f,1)==0,"fuel starvation");
  Debug.Log("CHECK dual throttle, fuel burn, single and dual flameout OK");
  pilot.SetLanding(false);
  Step(2200);
  Require(body.position.y>18 && body.velocity.z>100,"takeoff");
  Require(Mistel3A.FreeFlight.ContactDamage(2,true)==0 && Mistel3A.FreeFlight.ContactDamage(9,true)>0 &&
          Mistel3A.FreeFlight.ContactDamage(2,false)>0,"contact damage");
  Debug.Log("CHECK free velocity, isolation, cruise, rollout, takeoff and damage thresholds OK");
  body.velocity=new Vector3(0,18,5);
  var core=free.GetComponentsInChildren<BoxCollider>().First(b=>b.name.StartsWith("COL_Body"));
  pilot.Impact(body.position,Vector3.up,32,core);
  Require(body.mass<34100 && body.mass>26100 && body.velocity.y<=0 && pilot.Rig.Health==0 && body.useGravity,"wreck rebound");
  Step(5);
  Require(body.velocity.y<0 && free.GetComponentsInChildren<BoxCollider>().Any(b=>b.enabled),"wreck gravity");
  Require(pilot.FlightStatus().Contains("WRECK"),"wreck display");
  Debug.Log("CHECK wreck gravity, mass, rebound, elevator direction and 44 contacts OK");
  Physics.simulationMode=SimulationMode.FixedUpdate;
  bundle.Unload(false);
 }
}














