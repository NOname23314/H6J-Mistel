using UnityEngine;
using System.IO;
using System.Linq;
public static class CheckPackage {
 public static void Run(){
  var path=Path.GetFullPath(Application.dataPath+"/../../");
  var asm=System.Reflection.Assembly.Load(File.ReadAllBytes(path+"release/0.35.2/H6JMistel.dll"));
  byte[] Read(string name,string file){
   using(var r=new BinaryReader(asm.GetManifestResourceStream("Mistel3A."+name))){
    var data=r.ReadBytes((int)r.BaseStream.Length);
    if(!data.SequenceEqual(File.ReadAllBytes(path+file)))throw new System.Exception(name+" mismatch");
    return data;
   }
  }
  var frames=Read("Frames","assets/visual_frames.bytes");
  var b=AssetBundle.LoadFromMemory(Read("Model","bundle/mistel3a"));
  var model=b.LoadAsset<GameObject>("Mistel");
  var free=b.LoadAsset<GameObject>("H6JFree");
  if(!model||!free||!b.LoadAsset<GameObject>("Separated")||free.GetComponentsInChildren<Collider>(true).Length!=44||
     model.GetComponentsInChildren<BoxCollider>(true).Length!=39||model.GetComponentsInChildren<SphereCollider>(true).Length!=5||
     !model.GetComponentInChildren<Animation>(true).GetClip("GearDeploy"))throw new System.Exception("bundle check failed");
  b.Unload(true);
  Debug.Log("PACKAGE PASS "+asm.FullName+" frames="+frames.Length);
 }
}

