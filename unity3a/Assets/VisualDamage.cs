using UnityEngine;
using System.IO;
using System.Collections.Generic;
using System.Linq;
namespace Mistel3A {
 public sealed partial class AirframeRig {
    public static int PaintSupports(GameObject model){
        int count=0;
        var paint=new Color32(80,96,93,255);
        foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true)){
            if(!r.name.StartsWith("Mistel_Strut")&&!r.name.StartsWith("Mistel_Shoe"))continue;
            var block=new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor",paint);
            block.SetColor("_Color",paint);
            r.SetPropertyBlock(block);
            count++;
        }
        return count;
    }
    // Model-space visual damage. Nothing here owns colliders or applies impulses.
    readonly List<(Vector3 point,float amount,string zone,Vector3 normal)> hits =
        new List<(Vector3,float,string,Vector3)>();
    readonly List<Material> finishes=new List<Material>();
    readonly Dictionary<string,float> folds=new Dictionary<string,float>();
    float nextLeft,nextRight,nextTire;
    int bursts;
    public void GroundVisual(Vector3 world,Vector3 normal,float speed,Collider own){
        if(!own || !own.transform.IsChildOf(transform) || Health<=0 || normal.y<.3f || speed<1.25f)return;
        var p=transform.InverseTransformPoint(world);
        var up=transform.InverseTransformDirection(normal).normalized;
        if(own is SphereCollider){
            if(speed<6f || Time.time<nextTire)return;
            nextTire=Time.time+.32f;
            foreach(int side in new[]{-1,1})
                Visual(new Vector3(side*8.5f,0,-1.1f),Mathf.Min(.31f,(speed-5)*.044f),side<0?"left":"right",up,false);
            return;
        }
        if(!MainWing(own) || Mathf.Abs(p.x)<2.5f || p.z< -10)return;
        if(Time.time<(p.x<0?nextLeft:nextRight))return;
        if(p.x<0)nextLeft=Time.time+.25f;else nextRight=Time.time+.25f;
        Visual(p,Mathf.Clamp((speed-1)/10f,.07f,1),Zone(p),up,false);
    }
    void Scar(Vector3 p,float amount,string zone){
        bool wing=zone=="left"||zone=="right";
        if(wing && Time.time<(zone=="left"?nextLeft:nextRight))return;
        Visual(p,amount,zone,wing?Vector3.up:Vector3.zero,false);
    }
    void Visual(Vector3 p,float amount,string zone,Vector3 normal,bool replay){
        if(hits.Count>=32 || amount<=0 || missing.Contains(zone))return;
        hits.Add((p,amount,zone,normal));
        bool wing=zone=="left"||zone=="right";
        if(wing && !folds.ContainsKey(zone))folds[zone]=0;
        float start=Mathf.Clamp(Mathf.Abs(p.x)-3.7f,3,12);
        float bend=wing?Mathf.Min(2.35f-folds[zone],amount*1.93f):0;
        if(wing)folds[zone]+=bend;
        float side=Mathf.Sign(p.x);
        bool hull=zone=="body" && Mathf.Abs(p.x)<1.65f;
        Vector3 inward=new Vector3(-p.x,-p.y,0);
        inward=inward.sqrMagnitude<.01f?Vector3.up:inward.normalized;
        Vector3 Flex(Vector3 x){
            if(hull){
                float u=(x.z-p.z)/4.65f;
                float fade=Mathf.SmoothStep(1,0,(Mathf.Abs(x.x)-.84f)/.76f);
                float arch=Mathf.Max(0,1-u*u);
                x+=inward*(amount*.69f*arch*arch*fade);
            }
            if(!wing || x.z< -10 || x.z>7 || side*x.x<=start)return x;
            float w=Mathf.SmoothStep(0,1,(x.x*side-start)/(17.2f-start));
            x+=normal*(bend*w);
            x.x-=side*bend*w*.14f;
            return x;
        }
        if(hull || (wing && bend>0))frameBends.Add(Flex);
        float radius=.21f+amount*.71f;
        bool tear=amount>=.34f;
        bool opened=false;
        foreach(var mf in GetComponentsInChildren<MeshFilter>()){
            if(!mf.sharedMesh || !mf.sharedMesh.isReadable)continue;
            bool frame=mf.name.StartsWith("DMG_") || mf.name=="Ribs" || mf.name.StartsWith("Liner_");
            if(!frame && !mf.name.StartsWith("vehicle#"))continue;
            if(mf.name.Contains("gear") || mf.name.Contains("wheel"))continue;
            var renderer=mf.GetComponent<MeshRenderer>();
            if(!renderer || !renderer.enabled)continue;
            var mat=transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
            var inv=mat.inverse;
            var bounds=mf.sharedMesh.bounds;
            var ext=mat.MultiplyVector(Vector3.right*bounds.extents.x);
            var ey=mat.MultiplyVector(Vector3.up*bounds.extents.y);
            var ez=mat.MultiplyVector(Vector3.forward*bounds.extents.z);
            var span=new Bounds(mat.MultiplyPoint3x4(bounds.center),new Vector3(
              Mathf.Abs(ext.x)+Mathf.Abs(ey.x)+Mathf.Abs(ez.x),
              Mathf.Abs(ext.y)+Mathf.Abs(ey.y)+Mathf.Abs(ez.y),
              Mathf.Abs(ext.z)+Mathf.Abs(ey.z)+Mathf.Abs(ez.z))*2);
            bool near=span.SqrDistance(p)<(radius+.48f)*(radius+.48f);
            if(!near && !(hull && span.min.x<1.6f && span.max.x> -1.6f && span.min.z<p.z+4.65f && span.max.z>p.z-4.65f) && (!wing || bend<=0 || span.max.z< -10 || (side>0?span.max.x:-span.min.x)<=start))continue;
            if(wing && !near && (mf.name=="vehicle#0___0" || mf.name.Contains("bombbay")))continue;
            var mesh=Editable(mf);
            Vector3 Warp(Vector3 x){
                if(!frame && near){
                    float w=Mathf.Clamp01(1-Vector3.Distance(x,p)/(radius+(hull?1.12f:.5f)));
                    Vector3 d=wing?normal:new Vector3(-x.x,-x.y,0).normalized;
                    float crease=hull?.08f*Mathf.Sin(10*x.z+4*x.y)*w:0;
                    x+=(hull?inward:d)*(w*w*(3-2*w)*amount*(hull?.56f:.39f)+amount*crease);
                }
                return Flex(x);
            }
            var verts=mesh.vertices;
            for(int i=0;i<verts.Length;i++){
                verts[i]=inv.MultiplyPoint3x4(Warp(mat.MultiplyPoint3x4(verts[i])));
            }
            mesh.vertices=verts;
            // Cut after deformation so new points remain on the neighbouring edge.
            if(near && tear && !frame && mesh.vertexCount<61000 &&
               Cut(mesh,mat,Flex(p),radius,wing,out var lip)){
                opened=true;
                if(lip.Count>0)AddMetal("DMG_Torn",lip,zone);
            }
            mesh.RecalculateBounds();mesh.RecalculateNormals();
        }
        if(opened || interiors.Count>0 || hasLining)LineSkin(gameObject,false);
        if(opened){
            if(interiors.Count==0)Expose(p,radius,zone,Flex);
            if(!replay && bursts++<4)Scatter(Flex(p),amount);
        }
    }
    struct Vertex {
        public Vector3 x; public Vector2 uv;
        public Vertex(Vector3 p,Vector2 u){x=p;uv=u;}
        public static Vertex Mix(Vertex a,Vertex b,float f)=>new Vertex(Vector3.Lerp(a.x,b.x,f),Vector2.Lerp(a.uv,b.uv,f));
    }
    // Split crossing triangles against a convex aperture. Keep the outside
    // pieces in the original submesh and interpolate the texture coordinates.
    static bool Cut(Mesh mesh,Matrix4x4 mat,Vector3 p,float r,bool wing,out List<Vector3> lip){
        lip=new List<Vector3>();
        var inv=mat.inverse;
        var v=new List<Vector3>(mesh.vertices);var uv=new List<Vector2>(mesh.uv);
        while(uv.Count<v.Count)uv.Add(Vector2.zero);
        var points=v.Select(x=>mat.MultiplyPoint3x4(x)).ToArray();
        Vector3 axis=wing?Vector3.up:new Vector3(p.x,p.y,0).normalized;
        if(axis.sqrMagnitude<.1f)axis=Vector3.up;
        var across=Vector3.Cross(axis,Vector3.forward);
        var planes=new List<Plane>();
        for(int j=0;j<9;j++){
            float a=j*2*Mathf.PI/9;
            var n=across*Mathf.Cos(a)+Vector3.forward*Mathf.Sin(a);
            planes.Add(new Plane(n,p+n*r*(.84f+.1f*Mathf.Sin(j*7.9f))));
        }
        float depth=wing?.94f:r+.34f;
        planes.Add(new Plane(axis,p+axis*depth));planes.Add(new Plane(-axis,p-axis*depth));
        var subs=new List<int>[mesh.subMeshCount];bool changed=false;
        for(int sub=0;sub<subs.Length;sub++){
            var indices=mesh.GetTriangles(sub);var dest=subs[sub]=new List<int>(indices.Length);
            for(int i=0;i<indices.Length;i+=3){
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                if((points[a].x>p.x+r+depth && points[b].x>p.x+r+depth && points[c].x>p.x+r+depth) ||
                   (points[a].x<p.x-r-depth && points[b].x<p.x-r-depth && points[c].x<p.x-r-depth)){
                    dest.Add(a);dest.Add(b);dest.Add(c);continue;
                }
                var bounds=new Bounds(points[a],Vector3.zero);bounds.Encapsulate(points[b]);bounds.Encapsulate(points[c]);
                if(bounds.SqrDistance(p)>r*r+depth*depth){
                    dest.Add(a);dest.Add(b);dest.Add(c);continue;
                }
                var poly=new List<Vertex>{new Vertex(points[a],uv[a]),new Vertex(points[b],uv[b]),new Vertex(points[c],uv[c])};
                var kept=new List<List<Vertex>>();
                foreach(var plane in planes){
                    var inside=new List<Vertex>();var outside=new List<Vertex>();
                    var last=poly[poly.Count-1];float dl=plane.GetDistanceToPoint(last.x);
                    foreach(var curr in poly){
                        float dc=plane.GetDistanceToPoint(curr.x);
                        if((dc>0)!=(dl>0)){
                            var cut=Vertex.Mix(last,curr,dl/(dl-dc));inside.Add(cut);outside.Add(cut);
                        }
                        (dc>0?outside:inside).Add(curr);
                        last=curr;dl=dc;
                    }
                    if(outside.Count>=3)kept.Add(outside);
                    poly=inside;if(poly.Count<3)break;
                }
                if(poly.Count<3){dest.Add(a);dest.Add(b);dest.Add(c);continue;}
                changed=true;
                foreach(var part in kept){
                    int first=v.Count;
                    foreach(var q in part){v.Add(inv.MultiplyPoint3x4(q.x));uv.Add(q.uv);}
                    for(int j=2;j<part.Count;j++){dest.Add(first);dest.Add(first+j-1);dest.Add(first+j);}
                }
                for(int j=0;j<poly.Count;j++){
                    var x=poly[j].x;var y=poly[(j+1)%poly.Count].x;
                    if(!planes.Exists(pl=>Mathf.Abs(pl.GetDistanceToPoint(x))<.0002f && Mathf.Abs(pl.GetDistanceToPoint(y))<.0002f))continue;
                    var t=(x+y)*.5f;
                    var tooth=Vector3.Lerp(t,p,.16f)+axis*(.035f+.062f*Mathf.Sin(t.z*31+t.x*59));
                    lip.Add(x);lip.Add(y);lip.Add(tooth);lip.Add(y);lip.Add(x);lip.Add(tooth);
                }
            }
        }
        if(!changed || v.Count>=65535){lip.Clear();return false;}
        mesh.SetVertices(v);mesh.SetUVs(0,uv);
        for(int i=0;i<subs.Length;i++)mesh.SetTriangles(subs[i],i,false);
        return true;
    }
    bool hasLining;
    // An opaque reverse shell follows the surviving triangles, including cut boundaries.
    void LineSkin(GameObject root,bool detached){
        if(!detached)hasLining=true;
        Material paint=null;
        foreach(var mf in root.GetComponentsInChildren<MeshFilter>()){
            if(!mf.name.StartsWith("vehicle#") || mf.name.Contains("gear"))continue;
            var old=mf.transform.Find("InnerSkin");
            var mr=mf.GetComponent<MeshRenderer>();
            if(!mr || !mr.enabled || !mf.sharedMesh || !mf.sharedMesh.isReadable){
                if(old)old.gameObject.SetActive(false);
                continue;
            }
            var src=mf.sharedMesh;
            var tri=src.triangles;
            if(tri.Length==0){if(old)old.gameObject.SetActive(false);continue;}
            Mesh lining;
            if(old){
                old.gameObject.SetActive(true);
                lining=old.GetComponent<MeshFilter>().sharedMesh;lining.Clear();
            }else{
                var go=new GameObject("InnerSkin");go.layer=mf.gameObject.layer;
                go.transform.SetParent(mf.transform,false);
                lining=new Mesh{name="InnerSkin",indexFormat=src.indexFormat};
                go.AddComponent<MeshFilter>().sharedMesh=lining;
                if(!paint){
                    paint=new Material(Metal(false));
                    var tint=new Color(.21f,.26f,.235f,1);
                    if(paint.HasProperty("_Color"))paint.color=tint;
                    if(paint.HasProperty("_BaseColor"))paint.SetColor("_BaseColor",tint);
                    foreach(var prop in new[]{"_BaseMap","_MainTex"})
                        if(paint.HasProperty(prop))paint.SetTexture(prop,PanelTexture());
                    if(paint.HasProperty("_Cull"))paint.SetInt("_Cull",2);
                    if(detached){if(Application.isPlaying)Destroy(paint,61);}
                    else finishes.Add(paint);
                }
                go.AddComponent<MeshRenderer>().sharedMaterial=paint;
                if(detached){if(Application.isPlaying)Destroy(lining,61);}
                else copies.Add(lining);
            }
            for(int i=0;i<tri.Length;i+=3){int tmp=tri[i];tri[i]=tri[i+1];tri[i+1]=tmp;}
            var v=src.vertices;var uv=new Vector2[v.Length];
            var mat=root.transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
            for(int i=0;i<v.Length;i++){
                var q=mat.MultiplyPoint3x4(v[i]);
                uv[i]=new Vector2(q.z+.27f*q.y,q.x+.83f*q.y);
            }
            lining.vertices=v;lining.uv=uv;lining.triangles=tri;lining.RecalculateNormals();
        }
    }
    static Texture2D panelTexture;
    static Texture2D PanelTexture(){
        if(panelTexture)return panelTexture;
        panelTexture=new Texture2D(128,128,TextureFormat.RGBA32,true){name="Inner metal panels",wrapMode=TextureWrapMode.Repeat};
        var pixels=new Color32[128*128];
        for(int i=0;i<pixels.Length;i++){
            int x=i%128,y=i/128;
            byte shade=(byte)(x<2||y<2?126:x==2||y==2?246:
                ((x==5&&y%16<2)||(y==5&&x%16<2))?155:211+(i*73%17));
            pixels[i]=new Color32(shade,shade,shade,255);
        }
        panelTexture.SetPixels32(pixels);panelTexture.Apply(true,true);return panelTexture;
    }
    static Vector3[] structure;
    static Vector3[] LoadFrames(){
        if(structure!=null)return structure;
        Stream data=typeof(AirframeRig).Assembly.GetManifestResourceStream("Mistel3A.Frames");
#if UNITY_EDITOR
        if(data==null)data=File.OpenRead(Path.Combine(Application.dataPath,"../../assets/visual_frames.bytes"));
#endif
        if(data==null)return new Vector3[0];
        var list=new List<Vector3>();
        using(var reader=new BinaryReader(data)){
            int count=reader.ReadInt32();
            for(int i=0;i<count;i++){
                var verts=new Vector3[reader.ReadInt32()];int faces=reader.ReadInt32();
                for(int j=0;j<verts.Length;j++)verts[j]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                for(int j=0;j<faces;j++){
                    var a=verts[reader.ReadUInt16()];var b=verts[reader.ReadUInt16()];var c=verts[reader.ReadUInt16()];
                    // Duct clearance is fitted to the actual shell during Blender export.
                    list.Add(a);list.Add(b);list.Add(c);
                    reader.ReadByte();
                }
            }
        }
        return structure=list.ToArray();
    }
    Material Metal(bool edge){
        if(finishes.Count==0){
            var source=GetComponentsInChildren<MeshRenderer>().First(r=>r.name.StartsWith("vehicle#") && r.sharedMaterial);
            foreach(var color in new[]{new Color(.19f,.28f,.24f),new Color(.42f,.39f,.33f)}){
                var m=new Material(source.sharedMaterial);
                if(m.HasProperty("_MainTex"))m.mainTexture=null;
                if(m.HasProperty("_Color"))m.color=color;
                if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
                if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",null);
                finishes.Add(m);
            }
        }
        return finishes[edge?1:0];
    }
    void AddMetal(string label,List<Vector3> tri,string zone){
        if(tri.Count<3)return;
        var part=new GameObject(label+"_"+zone);part.layer=gameObject.layer;
        part.transform.SetParent(transform,false);
        var mesh=new Mesh{name=label};
        mesh.SetVertices(tri);mesh.triangles=Enumerable.Range(0,tri.Count).ToArray();
        mesh.RecalculateNormals();mesh.RecalculateBounds();copies.Add(mesh);
        part.AddComponent<MeshFilter>().sharedMesh=mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial=Metal(label=="DMG_Torn");
    }
    void Expose(Vector3 p,float r,string zone,System.Func<Vector3,Vector3> flex){
        var tri=LoadFrames();var patch=new List<Vector3>();
        for(int j=0;j<tri.Length;j+=3){
            var center=(tri[j]+tri[j+1]+tri[j+2])/3;
            if((center-p).sqrMagnitude>(r+.68f)*(r+.68f))continue;
            for(int i=0;i<3;i++){
                var q=tri[j+i];foreach(var bend in frameBends)q=bend(q);patch.Add(q);
            }
        }
        AddMetal("DMG_Frame",patch,zone);
    }
#if UNITY_EDITOR
    public static bool PreviewFragments;
#endif
    void Scatter(Vector3 p,float amount){

#if UNITY_EDITOR
        if(!Application.isPlaying && !PreviewFragments)return;
#endif
        var rb=GetComponentInParent<Rigidbody>();
        var world=transform.TransformPoint(p);
        var velocity=rb?rb.GetPointVelocity(world):Vector3.zero;
        var rng=new System.Random(hits.Count*997);
        float Noise()=>(float)rng.NextDouble()*2-1;
        for(int i=0;i<3+(int)(amount*6);i++){
            var g=new GameObject("Mistel paint shard");g.layer=gameObject.layer;
            if(Datum.origin)g.transform.SetParent(Datum.origin,true);
            g.transform.position=world;
            var m=new Mesh();float size=.06f+.08f*amount*(1+Noise());
            m.vertices=new[]{Vector3.left*size,Vector3.up*size,Vector3.right*(size*.73f),new Vector3(.4f,-.6f,.35f)*size};
            m.triangles=new[]{0,1,2,2,3,0,2,1,0,0,3,2};m.RecalculateNormals();
            g.AddComponent<MeshFilter>().sharedMesh=m;
            var material=new Material(Metal(true));g.AddComponent<MeshRenderer>().sharedMaterial=material;
            var shard=g.AddComponent<MistelShard>();
            var flake=g.AddComponent<Rigidbody>();
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
            flake.mass=Mathf.Max(.01f,size*size*3);flake.drag=1.5f;flake.angularDrag=1.2f;
#else
            flake.mass=Mathf.Max(.01f,size*size*3);flake.linearDamping=1.5f;flake.angularDamping=1.2f;
#endif
            flake.maxDepenetrationVelocity=.25f;
            var shape=g.AddComponent<SphereCollider>();shape.radius=size*.4f;shape.sharedMaterial=DeadRubber;
            foreach(var col in (rb?rb.GetComponentsInChildren<Collider>():GetComponentsInChildren<Collider>()))
                if(col.enabled)Physics.IgnoreCollision(shape,col,true);
            foreach(var col in siblingShapes)if(col && col.enabled)Physics.IgnoreCollision(shape,col,true);
            siblingShapes.Add(shape);
            ShedKg+=flake.mass;
            if(MassRemoved!=null)MassRemoved(flake.mass);
            else if(rb)rb.mass=Mathf.Max(1,rb.mass-flake.mass);
            shard.velocity=velocity*.91f+new Vector3(Noise(),Noise()+.45f,Noise())*5;
            shard.spin=new Vector3(Noise(),Noise(),Noise())*540;
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
            flake.velocity=shard.velocity;flake.angularVelocity=shard.spin*Mathf.Deg2Rad;
#else
            flake.linearVelocity=shard.velocity;flake.angularVelocity=shard.spin*Mathf.Deg2Rad;
#endif
            if(Application.isPlaying){Destroy(g,3);Destroy(m,3.1f);Destroy(material,3.1f);}
        }
    }
    // Keep the full internal mesh after separation, even when Wreck bypasses Scar.
    readonly List<System.Func<Vector3,Vector3>> frameBends=new List<System.Func<Vector3,Vector3>>();
    readonly Dictionary<string,GameObject> interiors=new Dictionary<string,GameObject>();
    void SplitInterior(Dictionary<string,GameObject> parts){
        if(shattered && interiors.TryGetValue("body",out var oldCore)){
            oldCore.SetActive(false);interiors.Clear();
        }
        if(interiors.Count==0){
            var frames=LoadFrames();
            var groups=new Dictionary<string,List<Vector3>>();
            for(int i=0;i<frames.Length;i+=3){
                string zone=Fragment((frames[i]+frames[i+1]+frames[i+2])/3);
                if(!groups.TryGetValue(zone,out var verts))groups.Add(zone,verts=new List<Vector3>());
                for(int k=0;k<3;k++){
                    var x=frames[i+k];
                    foreach(var bend in frameBends)x=bend(x);
                    verts.Add(x);
                }
            }
            foreach(var group in groups){
                if(missing.Contains(group.Key)&&!parts.ContainsKey(group.Key))continue;
                var node=new GameObject("Interior_"+group.Key);
                node.layer=gameObject.layer;node.transform.SetParent(transform,false);
                interiors.Add(group.Key,node);
                BuildInterior(node,"Ribs",group.Value,Metal(false));
            }
            foreach(var mf in GetComponentsInChildren<MeshFilter>())
                if(mf.name.StartsWith("DMG_Frame"))mf.gameObject.SetActive(false);
        }
        foreach(var pair in parts){
            if(!interiors.TryGetValue(pair.Key,out var piece) || !piece)continue;
            if(pair.Value)piece.transform.SetParent(pair.Value.transform,true);
            else piece.SetActive(false);
            if(extraChunks.ContainsKey(pair.Key))continue;
            var core=interiors["body"];
            bool mid=pair.Key=="frontSection"||pair.Key=="rearSection";
            if(!mid&&interiors.TryGetValue(pair.Key=="nose"?"frontSection":pair.Key=="tail"?"rearSection":"body",out var join))core=join;
            var dark=new Material(Metal(false));
            if(dark.HasProperty("_Color"))dark.color=new Color(.067f,.084f,.087f);
            if(dark.HasProperty("_BaseColor"))dark.SetColor("_BaseColor",new Color(.067f,.084f,.087f));
            finishes.Add(dark);
            bool wing=pair.Key=="left"||pair.Key=="right";
            float sign=pair.Key=="left"||pair.Key=="tail"||pair.Key=="rearSection"?-1:1;
            for(int side=-1;side<=1;side+=2){
                var owner=side<0?core:piece;
                if(!owner.activeSelf)continue;
                var plate=new List<Vector3>();
                Vector3 center=wing?new Vector3(sign*(6.68f+side*.38f),.002f,-side*.25f):
                    (sign>0?new Vector3(0,-.08f,(mid?4.9f:8)+side*.74f):new Vector3(0,.06f,(mid?-6.6f:-11)-side*.74f));
                Vector3 Rim(float angle){
                    float x=Mathf.Cos(angle),y=Mathf.Sin(angle);
                    return center+(wing?new Vector3(0,.135f*y,1.36f*x):new Vector3(x,y,0)*(sign>0?.92f:.72f));
                }
                for(int i=0;i<32;i++){
                    var a=Rim(i*Mathf.PI/16);var b=Rim((i+1)*Mathf.PI/16);
                    plate.AddRange(new[]{center,a,b,center,b,a});
                }
                BuildInterior(owner,"Liner_"+pair.Key,plate,dark);
            }
            }
        foreach(var item in parts){
            if(item.Value && interiors.TryGetValue(item.Key,out var piece)){
                // Separated objects live longer than the parent rig.
                foreach(var mf in piece.GetComponentsInChildren<MeshFilter>()){
                    copies.Remove(mf.sharedMesh);
                    var mr=mf.GetComponent<MeshRenderer>();
                    mr.sharedMaterial=new Material(mr.sharedMaterial);
                    if(Application.isPlaying){Destroy(mf.sharedMesh,61);Destroy(mr.sharedMaterial,61);}
                }
            }
        }
    }
    void BuildInterior(GameObject owner,string label,List<Vector3> verts,Material material){
        var go=new GameObject(label);go.layer=gameObject.layer;
        go.transform.SetParent(owner.transform,false);
        var mesh=new Mesh{name=label};
        if(verts.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);mesh.triangles=Enumerable.Range(0,verts.Count).ToArray();
        mesh.RecalculateNormals();mesh.RecalculateBounds();copies.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=material;
    }
    void RemoveScars(string zone){
        foreach(var m in GetComponentsInChildren<MeshFilter>())
            if(m.name.StartsWith("DMG_") && (m.name.EndsWith("_"+zone) || shattered))m.gameObject.SetActive(false);
    }
 }
 public sealed class MistelShard:MonoBehaviour {
    internal Vector3 velocity,spin;
    
    public void StepVisual(float d){
        velocity=(velocity+Physics.gravity*d)/(1+1.5f*d);
        transform.position+=velocity*d;transform.Rotate(spin*d);
    }
 }
}


