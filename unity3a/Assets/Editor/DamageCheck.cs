using UnityEditor;
using UnityEngine;
using Mistel3A;
using System.Linq;
public static class DamageCheck {
 static void Check(bool ok,string msg){if(!ok)throw new System.Exception("ASSERT "+msg);Debug.Log("CHECK "+msg);}
 public static void Run(){
 var bundle=AssetBundle.LoadFromFile(System.IO.Path.GetFullPath(Application.dataPath+"/../../bundle/mistel3a"));
 var prefab=bundle.LoadAsset<GameObject>("H6JFree");
 var carrier=Object.Instantiate(bundle.LoadAsset<GameObject>("Mistel"));
 Check(AirframeRig.PaintSupports(carrier)==8,"six sage struts and two shoes");
 var braces=AirframeRig.SupportBoxes(carrier.transform.Find("Bracket"));
 Check(braces.Length==6 && braces.All(c=>c.size.y>.7f),"six fitted supports "+braces.Length);
 var lower=carrier.transform.Find("H6J").gameObject.AddComponent<AirframeRig>();lower.Bind();
 var fallen=lower.PassiveWreck(34100,Vector3.forward*5,Vector3.zero,false);
 Check(!fallen.transform.IsChildOf(carrier.transform) && fallen.GetComponentsInChildren<BoxCollider>().Count(c=>c.enabled && c.name.StartsWith("COL_Duct"))==6 && lower.Health==0,"passive lower wreck");
 Object.DestroyImmediate(fallen.gameObject);
 Object.DestroyImmediate(carrier);

 var tough=Object.Instantiate(prefab);var testRig=tough.AddComponent<AirframeRig>();testRig.Bind();
 for(int i=0;i<10;i++)testRig.Blast(tough.transform.TransformPoint(new Vector3(0,-1,.05f*i)),1,null);
 Check(testRig.Health>.5f && testRig.Debris.Count==0 && testRig.ZoneLoss("body")>.5f,"one central blast stays attached");
 testRig.Hit(tough.transform.TransformPoint(new Vector3(0,-1,1)),1);
 Check(testRig.Health==0 && testRig.Debris.Count==0,"disabled without global fragmentation");
 testRig.Wreck();
 Check(testRig.Debris.Count>=54,"later severe crash");
 foreach(var d in testRig.Debris)Object.DestroyImmediate(d);
 Object.DestroyImmediate(tough);
 AirframeRig.PreviewFragments=true;
 var g=Object.Instantiate(prefab);var rig=g.AddComponent<AirframeRig>();rig.Bind();
 var w=rig.GetComponentsInChildren<BoxCollider>().Where(AirframeRig.MainWing).OrderByDescending(b=>b.bounds.center.x).First();
 var r=g.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("vehicle#161"));
 var l=g.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("vehicle#137"));
 var original=r.sharedMesh;var left=l.sharedMesh;
 var tip=g.transform.TransformPoint(new Vector3(14,-.55f,-4.5f));
 rig.GroundVisual(tip,Vector3.up,.5f,w);
 Check(r.sharedMesh==original,"light contact");
 rig.GroundVisual(tip,Vector3.up,7,w);
 float TipHeight(Mesh mesh)=>mesh.vertices.Select(v=>g.transform.InverseTransformPoint(r.transform.TransformPoint(v))).Where(v=>v.x>16).Average(v=>v.y);
 var raised=TipHeight(r.sharedMesh)-TipHeight(original);
 Debug.Log("CHECK "+w.name+" t="+Time.time+" changed="+(original!=r.sharedMesh)+" count="+r.sharedMesh.vertexCount+" pos="+g.transform.InverseTransformPoint(tip));
 Check(original!=r.sharedMesh && raised>.55f,"bend "+raised);
 Check(left==l.sharedMesh,"other wing unchanged");
 bool Has(GameObject x,string n)=>x.GetComponentsInChildren<MeshFilter>().Any(f=>f.name.StartsWith(n) && f.sharedMesh.vertexCount>0);
 Check(Has(g,"DMG_Torn") && Has(g,"DMG_Frame"),"opening and frames");
 var bits=Object.FindObjectsOfType<MistelShard>();
 Check(bits.Length==6 && bits.All(x=>x.GetComponent<Rigidbody>().mass>0 && x.GetComponent<Collider>()),"six visual fragments");
 foreach(var shard in bits)shard.StepVisual(.12f);
 using(var writer=new System.IO.BinaryWriter(System.IO.File.Create(Application.dataPath+"/../../assets/damage_preview.bin"))){
   foreach(var mf in g.GetComponentsInChildren<MeshFilter>().Concat(bits.Select(x=>x.GetComponent<MeshFilter>()))){
     if(!mf.name.StartsWith("vehicle#")&&!mf.name.StartsWith("DMG_")&&!mf.name.StartsWith("Mistel paint"))continue;
     var mesh=mf.sharedMesh;
     writer.Write(mf.name.StartsWith("DMG_Frame")?1:mf.name.StartsWith("DMG_Torn")?2:mf.name.StartsWith("Mistel paint")?3:0);
     writer.Write(mesh.vertexCount);writer.Write(mesh.triangles.Length);
     foreach(var v in mesh.vertices){var q=g.transform.InverseTransformPoint(mf.transform.TransformPoint(v));writer.Write(q.x);writer.Write(q.z);writer.Write(q.y);}
     foreach(var i in mesh.triangles)writer.Write(i);
   }
 }
 var tireTest=Object.Instantiate(prefab);var tr=tireTest.AddComponent<AirframeRig>();tr.Bind();
 var tire=tireTest.GetComponentInChildren<SphereCollider>();
 tr.GroundVisual(tire.bounds.center,Vector3.up,8,tire);
 Check(tireTest.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("vehicle#137")).sharedMesh!=left && !Has(tireTest,"DMG_Torn"),"hard landing bend");
 Object.DestroyImmediate(tireTest);
 var copy=Object.Instantiate(prefab);
 var cr=copy.AddComponent<AirframeRig>();cr.Bind();cr.CopyFrom(rig);
 Check(Has(copy,"DMG_Torn") && Has(copy,"DMG_Frame"),"transfer");
 cr.Hit(copy.transform.TransformPoint(new Vector3(-12,-.3f,-3)),.64f);
 Check(Has(copy,"DMG_Torn_left"),"left hit");
 var fus=copy.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="vehicle#0___0");
 var oldHull=fus.sharedMesh.vertices;
 cr.Hit(copy.transform.TransformPoint(new Vector3(1,0,5)),.51f);
 var newHull=fus.sharedMesh.vertices;
 var model=copy.transform.worldToLocalMatrix*fus.transform.localToWorldMatrix;
 Check(Enumerable.Range(0,oldHull.Length).Any(i=>Mathf.Abs(model.MultiplyPoint3x4(oldHull[i]).z-5)>1.5f && model.MultiplyVector(newHull[i]-oldHull[i]).x<-.04f),"body bend beyond dent");
 Check(Has(copy,"DMG_Torn_body"),"body hit");
 rig.Hit(tip,1,w);
 Check(!Has(g,"DMG_Torn_right") && rig.Debris.Count>0,"break cleanup");
 var bent=rig.Debris.First(x=>x.name.EndsWith("right")).GetComponentsInChildren<MeshFilter>().First(x=>x.name=="Ribs");
 Check(bent.sharedMesh.vertices.Where(v=>v.x>16).Average(v=>v.y)>0,"detached ribs follow bent wing");
 Check(prefab.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("vehicle#161")).sharedMesh==original,"prefab unchanged");
 var wreck=Object.Instantiate(prefab);wreck.transform.position=Vector3.up*50;var wr=wreck.AddComponent<AirframeRig>();wr.Bind();
 var parent=wreck.AddComponent<Rigidbody>();parent.mass=34100;
 var front=wreck.GetComponentsInChildren<SphereCollider>().First(c=>c.name=="COL_82");
 wr.WheelImpact(front,front.bounds.center,Vector3.up,12);
 Check(!front.gameObject.activeSelf&&wr.Debris.Count==2,"nose gear loss");
 var gears=new MountedGear(wreck.GetComponentInChildren<Animation>(),wreck.GetComponentsInChildren<SphereCollider>(true));
 gears.Request(false);gears.Tick(5);gears.Request(true);gears.Tick(5);
 Check(!front.gameObject.activeInHierarchy,"broken gear stays down and disabled");
 var skins=wreck.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("vehicle#")).ToDictionary(f=>f,f=>f.sharedMesh.vertices);
 wr.Wreck();
 int dents=0;
 foreach(var entry in skins){
 var skin=entry.Key;
 if(!skin.GetComponent<MeshRenderer>().enabled)continue;
 var before=entry.Value;
 var after=skin.sharedMesh.vertices;
 var m=wreck.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
 dents+=skin.sharedMesh.triangles.Distinct().Count(i=>{
 var a=m.MultiplyPoint3x4(before[i]);var b=m.MultiplyPoint3x4(after[i]);
 return new Vector2(a.x,a.y).magnitude-new Vector2(b.x,b.y).magnitude>.06f;});
 }
 Check(dents>5,"inward skin vertices "+dents);
 foreach(var key in new[]{"stabL","stabR","vertical","cap","fin","outerL","outerR","tipL","tipR"})
 Check(wr.Debris.Count(d=>d.name.EndsWith(" "+key))==1,"split "+key);
 Check(wr.Debris.Count>=54,"fine breakup "+wr.Debris.Count);
 foreach(var d in wr.Debris)Debug.Log("CHECK piece "+d.name+" "+d.GetComponent<Rigidbody>().mass);
 Check(wr.Debris.All(d=>d.GetComponent<Rigidbody>().mass>0 && d.GetComponentInChildren<Collider>()),"weighted pieces");
 Check(Mathf.Abs(parent.mass+wr.Debris.Sum(d=>d.GetComponent<Rigidbody>().mass)-34100)<.1f,"mass conservation");
 Check(wr.Debris.Count(d=>d.name.Contains("gear"))==6,"all three gear assemblies");
 Check(wr.Debris.Count(d=>d.name.Contains("vehicle#"))>=28,"split surfaces");
 Check(wr.Debris.Any(d=>d.name.EndsWith("frontSection")) && wr.Debris.Any(d=>d.name.EndsWith("rearSection")),"extra body sections");
 var all=wr.Debris.Concat(new[]{wreck}).SelectMany(d=>d.GetComponentsInChildren<MeshFilter>()).ToArray();
 var inner=all.Where(f=>f.name=="InnerSkin").ToArray();
 Check(inner.Length>20 && inner.All(f=>f.sharedMesh.triangles.Length==f.transform.parent.GetComponent<MeshFilter>().sharedMesh.triangles.Length && f.sharedMesh.uv.Length==f.sharedMesh.vertexCount),"textured inner skins "+inner.Length);
 var structure=all.Where(f=>f.name=="Ribs").SelectMany(f=>f.sharedMesh.vertices).ToArray();
 foreach(float side in new[]{-1f,1f}){
  Check(structure.Count(q=>Mathf.Abs(q.x*side-4.88f)<.48f && q.y>.36f && q.z> -2.4f && q.z<1)>500,"fairing crown");
  Check(structure.Count(q=>Mathf.Abs(q.x*side-2.14f)<.8f && q.z< -3 && q.z> -4.5f && q.y<-.6f)>200,"rear cage");
 }
 Check(structure.Any(q=>q.z< -17.1f && Mathf.Abs(q.x)<.24f && q.y<.6f),"tail cone extension");
 Check(structure.Any(q=>q.z> -9.7f && q.z< -8.7f && Mathf.Abs(q.x)<.08f && q.y>1.27f),"dorsal frame");
 Check(!structure.Any(q=>Mathf.Abs(q.x)<.55f && q.z>8.15f && q.z<11.55f && q.y<-.49f),"nose bay clearance");
 Check(!structure.Any(q=>Mathf.Abs(Mathf.Abs(q.x)-4.88f)<.54f && q.z> -2.45f && q.z<1.25f && q.y<.30f),"main bay clearance");
 Check(!structure.Any(q=>q.z< -2.2f && q.z> -5 && new Vector2(Mathf.Abs(q.x)-2.14f,q.y+.634f).magnitude<.44f),"exhaust clearance");
 foreach(int sign in new[]{-1,1}){
  var duct=structure.Where(q=>q.z>1 && q.z<7.4f && Mathf.Abs(sign*q.x-1.77f)<.82f && Mathf.Abs(q.y+.3f)<1.02f).ToArray();
  Check(duct.Length>5000 && duct.Any(q=>q.z>7) && duct.Any(q=>q.y<-.9f),"duct cage "+sign+" "+duct.Length);
  Check(duct.All(q=>new Vector2(sign*q.x-1.77f,q.y+.30f).magnitude>.36f),"intake core clear");
  Check(structure.Any(q=>q.z>2 && q.z<4 && sign*q.x>2.3f && sign*q.x<2.51f && q.y>.1f),"wing box link "+sign);
 }
 Check(Has(wreck,"Ribs") && Has(wreck,"Liner_rearSection"),"wreck core");
 foreach(var part in wr.Debris.Where(d=>new[]{"left","right","nose","tail","frontSection","rearSection"}.Any(k=>d.name.EndsWith(" "+k))))Check(Has(part,"Ribs")&&Has(part,"Liner_"),"interior "+part.name);
 using(var stream=new System.IO.BinaryWriter(System.IO.File.Create(Application.dataPath+"/../../assets/wreck_preview.bin"))){
 foreach(var mf in wreck.GetComponentsInChildren<MeshFilter>()){
 var renderer=mf.GetComponent<MeshRenderer>();if(!renderer||!renderer.enabled)continue;
 var mesh=mf.sharedMesh;if(mesh.triangles.Length==0)continue;
 stream.Write(mf.name=="Ribs"?1:mf.name.StartsWith("Liner")?2:0);
 stream.Write(mesh.vertexCount);stream.Write(mesh.triangles.Length);
 foreach(var v in mesh.vertices){var q=wreck.transform.InverseTransformPoint(mf.transform.TransformPoint(v));stream.Write(q.x);stream.Write(q.z);stream.Write(q.y);}
 foreach(var i in mesh.triangles)stream.Write(i);
 }}
 Physics.simulationMode=SimulationMode.Script;Physics.SyncTransforms();
 for(int i=0;i<10;i++)Physics.Simulate(.02f);
 Check(wr.Debris.All(d=>d.GetComponent<Rigidbody>().velocity.magnitude<3),"no separation impulse");
 var floor=new GameObject("test floor").AddComponent<BoxCollider>();
 floor.size=new Vector3(300,1,300);floor.transform.position=Vector3.up*43.5f;
 Physics.SyncTransforms();
 float peak=0;
 for(int i=0;i<300;i++){
   Physics.Simulate(.02f);
   foreach(var d in wr.Debris)peak=Mathf.Max(peak,d.GetComponent<Rigidbody>().velocity.y);
 }
 Check(peak<5,"drop peak upward velocity "+peak);
 Check(wr.Debris.All(d=>d.GetComponent<Rigidbody>().worldCenterOfMass.y>43 && d.GetComponent<Rigidbody>().velocity.magnitude<2),"all fragments settled");
 rig.Wreck();
 Check(!rig.Debris.Any(d=>d.name.EndsWith("tipR")||d.name.EndsWith("outerR")) && rig.Debris.Any(d=>d.name.EndsWith("tipL")),"no duplicate wing");
 Object.DestroyImmediate(floor.gameObject);
 foreach(var part in wr.Debris)Object.DestroyImmediate(part);
 Object.DestroyImmediate(wreck);
 Object.DestroyImmediate(copy);
 foreach(var d in rig.Debris)Object.DestroyImmediate(d);
 Object.DestroyImmediate(g);
 foreach(var part in Object.FindObjectsOfType<MistelShard>()){
   Object.DestroyImmediate(part.GetComponent<MeshRenderer>().sharedMaterial);
   Object.DestroyImmediate(part.GetComponent<MeshFilter>().sharedMesh);
   Object.DestroyImmediate(part.gameObject);
 }
 AirframeRig.PreviewFragments=false;
 foreach(var key in new[]{"stabL","stabR","vertical"}){
 var test=Object.Instantiate(prefab);var tailRig=test.AddComponent<AirframeRig>();tailRig.Bind();
 var target=test.GetComponentsInChildren<BoxCollider>().First(c=>c.name==(key=="vertical"?"COL_Fin":key=="stabL"?"COL_Panel_-1_3_0":"COL_Panel_1_3_0"));
 tailRig.Hit(target.bounds.center,1,target);
 var part=tailRig.Debris.Single(d=>d.name.EndsWith(" "+key));
 Check(!target.enabled && tailRig.Health>0 && tailRig.Debris.All(d=>d==part||d.name.Contains("vehicle#")) && part.GetComponent<Rigidbody>().mass>0,"isolated "+key);
 var size=part.GetComponent<BoxCollider>().size;
 Check((key=="vertical"?size.y:size.x)>2.5f,"tail extent "+key+" "+size);
 tailRig.Wreck();
 Check(tailRig.Debris.Count(d=>d.name.EndsWith(" "+key))==1,"single release "+key);
 foreach(var d in tailRig.Debris)Object.DestroyImmediate(d);
 Object.DestroyImmediate(test);
 }
 bundle.Unload(true); Debug.Log("CHECK PASS");
 }}



