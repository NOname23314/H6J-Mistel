#if !UNITY_EDITOR
using PhysicMaterial = UnityEngine.PhysicsMaterial;
using PhysicMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#endif
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace Mistel3A {
 // All hinge points are calculated in the aircraft frame. FBX mesh origins
 // are shared, so rotating around transform.position would move whole panels.
 public sealed partial class AirframeRig:MonoBehaviour {
    sealed class Panel {
        public Transform node;
        public Vector3 home, pivot, axis;
        public Quaternion rotation;
        public int channel;
        public float sign, angle;
        public string zone;
    }
    readonly List<Panel> panels=new List<Panel>();
    readonly Dictionary<string,float> damage=new Dictionary<string,float>();
    readonly List<Mesh> copies=new List<Mesh>();
    readonly float[] commands=new float[4];
    public float Health {get;private set;}=1;
    public float ZoneLoss(string zone)=>damage.TryGetValue(zone,out float value)?value:0f;
    public int Count=>panels.Count;
    static string Stabilizer(Vector3 p){
        if(p.z> -9.8f)return null;
        if(Mathf.Abs(p.x)<.5f && p.y>1.86f)return "vertical";
        if(p.z< -11 && Mathf.Abs(p.x)>.46f && p.y>.97f && p.y<2.1f)
            return p.x<0?"stabL":"stabR";
        return null;
    }
    public static string Zone(Vector3 p){
        var surface=Stabilizer(p);if(surface!=null)return surface;
        if(p.z < -11)return "tail";
        if(Mathf.Abs(p.x)>2.5f)return p.x<0?"left":"right";
        return p.z>8?"nose":"body";
    }
    ParticleSystem[] exhaust;
    Material soot;
    Texture2D puff;
    public void Exhaust(float left,float right){
        if(exhaust==null){
            if(Mathf.Max(left,right)<.04f)return;
            var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Particles/Standard Unlit")??Shader.Find("Sprites/Default")??Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if(!shader)return;
            soot=new Material(shader);finishes.Add(soot);
            puff=new Texture2D(64,64,TextureFormat.RGBA32,false);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                float d=new Vector2(x-31.5f,y-31.5f).magnitude/32;
                puff.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d*d),2)*(.55f+.45f*Mathf.PerlinNoise(x*.16f,y*.16f))));
            }
            puff.Apply(false,true);
            foreach(var prop in new[]{"_MainTex","_BaseMap"})if(soot.HasProperty(prop))soot.SetTexture(prop,puff);
            soot.SetInt("_Surface",1);soot.SetInt("_ZWrite",0);soot.SetInt("_SrcBlend",5);soot.SetInt("_DstBlend",10);
            soot.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");soot.EnableKeyword("_ALPHABLEND_ON");soot.renderQueue=3000;
            exhaust=new ParticleSystem[2];
            for(int i=0;i<2;i++){
                var go=new GameObject("Exhaust_"+i);go.layer=gameObject.layer;go.transform.SetParent(transform,false);
                go.transform.localPosition=new Vector3(i==0?-1.84f:1.84f,-.52f,-5.16f);
                go.transform.localRotation=Quaternion.Euler(0,180,0);
                var ps=exhaust[i]=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=160;
                main.startLifetime=1.5f;main.startSize=1.05f;main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.2f;shape.angle=3;
                var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,4.5f));
                var fade=ps.colorOverLifetime;fade.enabled=true;
                var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.85f,0),new GradientAlphaKey(0,1)});
                fade.color=g;
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=soot;
                ps.Play();
            }
        }
        for(int i=0;i<2;i++){
            float rpm=Health>0?Mathf.Clamp01(i==0?left:right):0;
            var ps=exhaust[i];var main=ps.main;main.startSpeed=12+rpm*21;
            main.startColor=new Color(.20f,.195f,.18f,.09f+.26f*rpm);
            var emission=ps.emission;emission.rateOverTime=rpm<.04f?0:16+rpm*78;
        }
    }
    public static BoxCollider[] SupportBoxes(Transform group){
        var boxes=new List<BoxCollider>();
        foreach(var f in group.GetComponentsInChildren<MeshFilter>(true)){
            if(!f.name.StartsWith("Mistel_Strut"))continue;
            var v=f.sharedMesh.vertices.Select(x=>group.InverseTransformPoint(f.transform.TransformPoint(x))).ToArray();
            var low=v.OrderBy(x=>x.y).First();var high=v.OrderByDescending(x=>x.y).First();
            Vector3 End(float y){
                var cap=v.Where(x=>Mathf.Abs(x.y-y)<.085f).ToArray();
                return cap.Aggregate(Vector3.zero,(a,b)=>a+b)/cap.Length;
            }
            var a=End(low.y);var b=End(high.y);
            if((b-a).magnitude<.2f)continue;
            var t=new GameObject("Support_"+boxes.Count).transform;t.SetParent(group,false);
            t.gameObject.layer=f.gameObject.layer;t.localPosition=(a+b)*.5f;
            t.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
            var c=t.gameObject.AddComponent<BoxCollider>();c.size=new Vector3(.115f,(b-a).magnitude,.115f);
            boxes.Add(c);
        }
        return boxes.ToArray();
    }
    public Rigidbody PassiveWreck(float kg,Vector3 velocity,Vector3 spin,bool severe){
        MassRemoved=null;Protected=false;
        transform.SetParent(Datum.origin?Datum.origin:null,true);
        foreach(var box in GetComponentsInChildren<BoxCollider>()){
            box.enabled=!Broken(box);box.isTrigger=false;box.sharedMaterial=DeadRubber;
        }
        foreach(var w in GetComponentsInChildren<SphereCollider>())w.enabled=false;
        var rb=gameObject.AddComponent<Rigidbody>();
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        rb.mass=Mathf.Max(1,kg);rb.velocity=velocity;rb.angularVelocity=spin;
#else
        rb.mass=Mathf.Max(1,kg);rb.linearVelocity=velocity;rb.angularVelocity=spin;
#endif
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        rb.maxDepenetrationVelocity=.5f;rb.angularDrag=1.8f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
#else
        rb.maxDepenetrationVelocity=.5f;rb.angularDamping=1.8f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
#endif
        Wreck(severe);Exhaust(0,0);
        if(Application.isPlaying)Destroy(gameObject,65);
        return rb;
    }
    void FitHull(){
        foreach(var box in GetComponentsInChildren<BoxCollider>()){
            if(!box.name.StartsWith("COL_Body_"))continue;
            int n=int.Parse(box.name.Substring(9));
            float radius=new[]{.88f,1.02f,1.12f,1.16f,1.25f,1.29f}[n];
            var size=box.size;size.x=2*radius/Mathf.Abs(box.transform.lossyScale.x);
            size.z=2*radius/Mathf.Abs(box.transform.lossyScale.z);box.size=size;
        }
        foreach(int sign in new[]{-1,1}){
            var shell=new GameObject("COL_Fairing_"+sign);shell.layer=gameObject.layer;
            shell.transform.SetParent(transform,false);shell.transform.localPosition=new Vector3(sign*4.88f,.04f,-.82f);
            shell.AddComponent<BoxCollider>().size=new Vector3(.96f,.94f,4.2f);
        }
        foreach(int sign in new[]{-1,1})for(int k=0;k<3;k++){
            var go=new GameObject("COL_Duct_"+sign+"_"+k);go.layer=gameObject.layer;
            go.transform.SetParent(transform,false);go.transform.localPosition=new Vector3(sign*1.81f,-.37f,-3+4.05f*k);
            go.AddComponent<BoxCollider>().size=new Vector3(1.25f,1.49f,4.05f);
        }
    }
    public void Bind(){
        if(panels.Count!=0)return;
        FitHull();
        foreach(var mf in GetComponentsInChildren<MeshFilter>()){
            string n=mf.name;
            int ch=n.Contains("aileron")?0:n.Contains("elevator")?1:n.Contains("rudder")?2:
                (n.Contains("_flap_89")||n.Contains("_flap_90"))?3:-1;
            if(ch<0)continue;
            var t=mf.transform;
            var matrix=transform.worldToLocalMatrix*t.localToWorldMatrix;
            var vertices=mf.sharedMesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();
            int k=ch==2?1:0;
            float lo=vertices.Min(v=>v[k]),hi=vertices.Max(v=>v[k]);
            Vector3 Leading(float end)=>vertices.Where(v=>Mathf.Abs(v[k]-end)<(hi-lo)*.09f).OrderByDescending(v=>v.z).First();
            var a=Leading(lo);var b=Leading(hi);
            var mid=(a+b)*.5f;
            panels.Add(new Panel{node=t,home=transform.InverseTransformPoint(t.position),
                rotation=Quaternion.Inverse(transform.rotation)*t.rotation,pivot=mid,axis=(b-a).normalized,
                channel=ch,sign=ch==0?Mathf.Sign(mid.x):1,zone=Zone(mid)});
        }
    }
    public void Drive(float roll,float pitch,float yaw,float flap){
        commands[0]=Mathf.Clamp(roll,-1,1)*19;
        commands[1]=-Mathf.Clamp(pitch,-1,1)*22;
        commands[2]=-Mathf.Clamp(yaw,-1,1)*24;
        commands[3]=-Mathf.Clamp01(flap)*29;
    }
    bool physicsPose;
    void LateUpdate(){if(!physicsPose)Pose(Time.deltaTime);}
    public void PilotPose(float roll,float pitch,float yaw,float flap,float dt){
        physicsPose=true;Drive(roll,pitch,yaw,flap);Pose(dt);
    }
    // Apply a balanced force pair at each hinge and its projection through the COM.
    // The native AeroParts already supply the steady wing load.
    public void SurfaceForces(Rigidbody body,float mass,float effectiveness,float rotationBoost,float elevatorScale=1){
        var center=body.worldCenterOfMass;
        foreach(var p in panels){
            if(p.channel==3 || Lost(p.zone) || Lost(p.node.name))continue;
            var point=transform.TransformPoint(p.pivot);
            var axis=p.channel==0?transform.right:transform.forward;
            float arm=Vector3.Dot(point-center,axis);
            if(Mathf.Abs(arm)<1)continue;
            float deflection=p.angle/(p.channel==0?19f:p.channel==1?22f:24f);
            float strength=p.channel==0?19f:p.channel==1?15f+rotationBoost:23f;
            float load=(p.channel==1?elevatorScale:1)*deflection*mass*effectiveness*strength/Mathf.Abs(arm);
            var force=(p.channel==2?transform.right:-transform.up)*load;
            // Native negative pitch is pull. The elevator trailing edge rises,
            // so its reaction on the aft hinge points down (negative local X moment).
            body.AddForceAtPosition(force,point);
            body.AddForceAtPosition(-force,point-axis*arm);
        }
    }
    public void Pose(float dt){
        foreach(var p in panels){
            damage.TryGetValue(p.zone,out float loss);
            damage.TryGetValue(p.node.name,out float local);
            loss=Mathf.Max(loss,local);
            if(local>=.95f)p.angle=Mathf.MoveTowards(p.angle,p.channel==2?28:-32,dt*55);
            else if(loss<.95f)p.angle=Mathf.MoveTowards(p.angle,commands[p.channel]*p.sign*(1-loss),dt*80);
            var q=Quaternion.AngleAxis(p.angle,p.axis);
            p.node.SetPositionAndRotation(transform.TransformPoint(p.pivot+q*(p.home-p.pivot)),transform.rotation*q*p.rotation);
        }
    }
    public void CopyFrom(AirframeRig source){
        foreach(var item in source.damage)damage[item.Key]=item.Value;
        Health=source.Health;shattered=source.shattered;
        foreach(var key in source.failed)if(key.StartsWith("gear"))DropGear(key,false);
        foreach(var p in panels){
            var old=source.panels.Find(x=>x.node.name==p.node.name);
            if(old!=null)p.angle=old.angle;
        }
        foreach(var hit in source.hits)Visual(hit.point,hit.amount,hit.zone,hit.normal,true);
        if(damage.Count>0 || Health<=0)BreakParts(false);Pose(0);
    }

    bool shattered;
    readonly HashSet<string> blastZones=new HashSet<string>();
    float blastStart=float.NegativeInfinity;
    public void Blast(Vector3 world,float amount,Collider shape){
        if(amount<=0 || Health<=0)return;
        if(Time.time-blastStart>.12f){blastZones.Clear();blastStart=Time.time;}
        var zone=Zone(transform.InverseTransformPoint(world));
        if(!blastZones.Add(zone))return;
        Hit(world,amount*(zone=="body"?.94f:.63f),shape);
    }
    public bool Protected;
    public void Hit(Vector3 world,float amount,Collider shape=null){
        if(amount<=0 || Health<=0)return;
        var p=transform.InverseTransformPoint(world);
        if(Protected && !MainWing(shape) && Stabilizer(p)==null)return;
        string zone=shape && shape.name.StartsWith("COL_Surface_")?shape.transform.parent.name:Zone(p);
        if(shape is BoxCollider box && (box.name=="COL_Fin" || (box.name.StartsWith("COL_Panel_")&&!MainWing(box))))zone=BoxSection(box);
        if(missing.Contains(zone))return;
        damage.TryGetValue(zone,out float old);
        if(old>=1)return;
        damage[zone]=Mathf.Clamp01(old+amount*(zone=="body"?.76f:1));
        Health=zone=="body" && damage[zone]>=1?0:Mathf.Max(0,Health-amount*(zone=="body"?.48f:zone.StartsWith("vehicle#")?.06f:.24f));
        Scar(p,amount,zone);
        if(damage[zone]>=1 || Health<=0)BreakParts();
    }
    public void Wreck(bool catastrophic=true){
        if(shattered || (!catastrophic && Health<=0))return;
        if(!catastrophic)Visual(new Vector3(0,-.92f,0),.64f,"body",Vector3.up,false);
        shattered=catastrophic;
        Health=0;Exhaust(0,0);BreakParts();
    }
    static bool IsStabilizer(string key)=>key=="stabL"||key=="stabR"||key=="vertical";
    bool Lost(string zone)=> (IsStabilizer(zone)&&ZoneLoss("tail")>=1) || zone!="body" && (shattered || (damage.TryGetValue(zone,out var loss)&&loss>=1));
    public static bool MainWing(Collider shape){
        if(!shape || !shape.name.StartsWith("COL_Panel_"))return false;
        return !shape.name.EndsWith("_3_0") && !shape.name.EndsWith("_3_1");
    }
    // Six sections per side; chord envelope from the Phase 2 wing samples.
    public static void FitWing(BoxCollider box,Transform root){
        var fields=box.name.Split('_');
        int side=int.Parse(fields[2]),index=int.Parse(fields[3])*2+int.Parse(fields[4]);
        float start=1.5f+index*(17.05f-1.5f)/6;
        float end=1.5f+(index+1)*(17.05f-1.5f)/6;
        Vector3 Point(float x,float chord){
            float z=x<8?2.292f-(x-3)*.667f:-1.044f-(x-8)*.653f;
            float width=x<8?6.584f-(x-3)*.3622f:4.773f-(x-8)*.196f;
            var v=new Vector3(side*x,-.045f*(x-3),z+chord*width);
            return v;
        }
        var span=(Point(end,0)-Point(start,0)).normalized*side;
        // Cap the end section perpendicular to span so the swept box does not
        // create an invisible extension beyond the physical wingtip.
        if(index==5)span=Vector3.ProjectOnPlane(span,Vector3.forward).normalized;
        var up=Vector3.Cross(Vector3.forward,span).normalized;
        var rotation=Quaternion.LookRotation(Vector3.Cross(span,up),up);
        var inv=Quaternion.Inverse(rotation);
        var bounds=new Bounds(inv*Point(start,0),Vector3.zero);
        for(int i=0;i<=12;i++)
            for(int j=-2;j<=2;j++)bounds.Encapsulate(inv*Point(Mathf.Lerp(start,end,i/12f),j*.25f));
        var t=box.transform;
        t.SetPositionAndRotation(root.TransformPoint(rotation*bounds.center),root.rotation*rotation);
        box.center=Vector3.zero;
        box.size=bounds.size+new Vector3(.08f,.42f,.08f);
    }
    static string Section(Vector3 v){
        var surface=Stabilizer(v);if(surface!=null)return surface;
        if(v.z< -11)return "tail";
        if(v.z>8)return "nose";
        if(Mathf.Abs(v.x)>6.68f)return v.x<0?"left":"right";
        return "body";
    }
    string BoxSection(BoxCollider box){
        if(box.name.StartsWith("COL_Surface_")){
            var p=panels.Find(x=>x.node==box.transform.parent);
            if(p!=null)return p.zone;
        }
        return Fragment(transform.InverseTransformPoint(box.transform.TransformPoint(box.center)));
    }
    public bool Broken(BoxCollider box)=>Lost(BoxSection(box));
    public readonly List<GameObject> Debris=new List<GameObject>();
    public static void Settle(Rigidbody body,Vector3 normal){
        if(!body || body.isKinematic)return;
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        float rebound=Vector3.Dot(body.velocity,normal);
#else
        float rebound=Vector3.Dot(body.linearVelocity,normal);
#endif
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        if(rebound>0)body.velocity-=normal*rebound;
#else
        if(rebound>0)body.linearVelocity-=normal*rebound;
#endif
        body.maxDepenetrationVelocity=.45f;
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        body.angularDrag=3;
#else
        body.angularDamping=3;
#endif
        body.angularVelocity=Vector3.ClampMagnitude(body.angularVelocity,1.4f);
    }
    Mesh Editable(MeshFilter mf){
        if(copies.Contains(mf.sharedMesh))return mf.sharedMesh;
        var mesh=Instantiate(mf.sharedMesh);copies.Add(mesh);mf.sharedMesh=mesh;return mesh;
    }
    readonly HashSet<string> missing=new HashSet<string>();
    static readonly Dictionary<string,float> extraChunks=new Dictionary<string,float>{
        {"tipL",.038f},{"tipR",.038f},{"outerL",.025f},{"outerR",.025f},
        {"rootL",.031f},{"rootR",.031f},{"bayL",.042f},{"bayR",.042f},
        {"aftL",.034f},{"aftR",.034f},{"cap",.048f},{"fin",.013f},{"stabL",.013f},{"stabR",.013f},{"vertical",.014f},
        {"forward",.029f},{"back",.034f},{"belly",.045f}
    };
    static void Crumple(Mesh mesh,Matrix4x4 matrix){
        var inv=matrix.inverse;
        var v=mesh.vertices;
        for(int i=0;i<v.Length;i++){
            var p=matrix.MultiplyPoint3x4(v[i]);
            float x=Mathf.Abs(p.x);
            bool flat=x>3.65f || (p.z< -11 && x>1.1f);
            float a=flat?p.x*1.9f:p.x*1.7f+p.y*2.3f;
            float b=p.z*1.62f+.48f*Mathf.Sin(a*1.5f);
            float r=1.1f-.58f*Mathf.Cos(a+.63f*Mathf.Sin(b))-.52f*Mathf.Cos(b);
            float dent=Mathf.Exp(-3.6f*r)-.16f*Mathf.Exp(-28*(r-.57f)*(r-.57f));
            float fold=.5f-Mathf.Abs(Mathf.Sin(3*b+.8f*a));
            var radial=new Vector3(p.x,p.y,0);
            if(x>1.55f && x<3.65f && p.z> -9 && p.z<6)radial.x-=Mathf.Sign(p.x)*2.45f;
            if(flat)p.y+=.09f*fold-.26f*dent;
            else p-=radial.normalized*Mathf.Min(radial.magnitude*.58f,.37f*dent+.105f*fold);
            v[i]=inv.MultiplyPoint3x4(p);
        }
        mesh.vertices=v;mesh.RecalculateBounds();mesh.RecalculateNormals();
    }
    static Mesh Extract(Mesh src,List<int>[] faces){
        var ids=new Dictionary<int,int>();
        var old=new List<int>();
        foreach(var list in faces)if(list!=null)for(int j=0;j<list.Count;j++){
            int idx=list[j];
            if(!ids.TryGetValue(idx,out int n)){n=old.Count;ids.Add(idx,n);old.Add(idx);}
            list[j]=n;
        }
        var m=new Mesh{indexFormat=src.indexFormat};
        var v=src.vertices;var uv=src.uv;var colors=src.colors32;
        m.vertices=old.Select(i=>v[i]).ToArray();
        if(uv.Length==v.Length)m.uv=old.Select(i=>uv[i]).ToArray();
        if(colors.Length==v.Length)m.colors32=old.Select(i=>colors[i]).ToArray();
        m.subMeshCount=faces.Length;
        for(int k=0;k<faces.Length;k++)if(faces[k]!=null)m.SetTriangles(faces[k],k,false);
        return m;
    }
    void BreakParts(bool debris=true){
        foreach(var panel in panels)
            if(Lost(panel.zone)||Lost(panel.node.name))SplitPanel(panel,debris);
        if(shattered)foreach(var key in new[]{"gearN","gearL","gearR"})DropGear(key,debris);
        else if(Lost("nose"))DropGear("gearN",debris);
        var parts=new Dictionary<string,GameObject>();
        var previous=new HashSet<string>(missing);
        foreach(var zone in new[]{"left","right","nose","tail","frontSection","rearSection"}.Concat(extraChunks.Keys)){
            if(shattered && ((zone=="cap"&&previous.Contains("nose"))||(zone=="fin"&&previous.Contains("tail"))||
                ((zone.StartsWith("tip")||zone.StartsWith("outer"))&&previous.Contains(zone.EndsWith("L")?"left":"right")))){missing.Add(zone);continue;}
            if(!Lost(zone)||!missing.Add(zone))continue;
            var chunk=debris?NewPart(zone):null;
            RemoveScars(zone);parts.Add(zone,chunk);
        }
        if(parts.Count==0)return;
        foreach(var box in GetComponentsInChildren<BoxCollider>()){
            if(box.name.StartsWith("COL_Surface_"))continue;
            if(!parts.TryGetValue(BoxSection(box),out var chunk))continue;
            box.enabled=false;
            if(!chunk || shattered || IsStabilizer(BoxSection(box)))continue;
            var shape=new GameObject(box.name);
            shape.transform.SetParent(chunk.transform,false);
            shape.transform.SetPositionAndRotation(box.transform.TransformPoint(box.center),box.transform.rotation);
            var copy=shape.AddComponent<BoxCollider>();
            copy.size=Vector3.Scale(box.size,box.transform.lossyScale);
        }
        foreach(var mf in GetComponentsInChildren<MeshFilter>()){
            bool noseGear=mf.name.Contains("__f_gear_");
            if(!mf.name.StartsWith("vehicle#") || (mf.name.Contains("gear") && !noseGear))continue;
            var panel=panels.Find(p=>p.node==mf.transform);
            if(panel!=null || !mf.GetComponent<MeshRenderer>().enabled)continue;
            var src=mf.sharedMesh;
            var vertices=src.vertices;
            var matrix=transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
            var keep=new List<int>[src.subMeshCount];
            var removed=new Dictionary<string,List<int>[]>();
            for(int sub=0;sub<src.subMeshCount;sub++){
                var tri=src.GetTriangles(sub);keep[sub]=new List<int>(tri.Length);
                for(int i=0;i<tri.Length;i+=3){
                    var pos=(vertices[tri[i]]+vertices[tri[i+1]]+vertices[tri[i+2]])/3;
                    var section=Fragment(matrix.MultiplyPoint3x4(pos));
                    var dest=keep[sub];
                    if(parts.ContainsKey(section)){
                        if(!removed.TryGetValue(section,out var indices)){
                            indices=new List<int>[src.subMeshCount];removed.Add(section,indices);
                        }
                        dest=indices[sub]??(indices[sub]=new List<int>());
                    }
                    dest.Add(tri[i]);dest.Add(tri[i+1]);dest.Add(tri[i+2]);
                }
            }
            if(removed.Count==0 && !shattered)continue;
            var renderer=mf.GetComponent<MeshRenderer>();
            foreach(var pair in removed){
                var chunk=parts[pair.Key];
                if(!chunk)continue;
                var piece=new GameObject(mf.name);
                piece.transform.SetParent(chunk.transform,false);
                piece.transform.SetPositionAndRotation(mf.transform.position,mf.transform.rotation);
                piece.transform.localScale=mf.transform.lossyScale;
                var mesh=Extract(src,pair.Value);
                Crumple(mesh,matrix);
                piece.AddComponent<MeshFilter>().sharedMesh=mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                if(Application.isPlaying)Destroy(mesh,61);
            }
            var retained=Editable(mf);
            for(int k=0;k<retained.subMeshCount;k++)retained.SetTriangles(keep[k],k,false);
            if(keep.All(list=>list.Count==0))renderer.enabled=false;
            else if(shattered)Crumple(retained,matrix);
        }
        LineSkin(gameObject,false);
        SplitInterior(parts);
        foreach(var item in parts){
            if(!item.Value)continue;
            float share=item.Key=="nose"?.105f:item.Key=="tail"?.045f:
                item.Key=="frontSection"?.072f:item.Key=="rearSection"?.085f:.094f;
            if(extraChunks.TryGetValue(item.Key,out float budget))share=budget;
            else if(shattered)share-=item.Key=="nose"?.048f:item.Key=="tail"?.013f:
                item.Key=="frontSection"?.029f:item.Key=="rearSection"?.034f:.063f;
            ReleasePart(item.Value,share);
        }
    }
    // Fractional game-mass budget, independent of the number of mesh renderers.
    public float InitialKg=34100f;
    public float ShedKg {get;private set;}
    public System.Action<float> MassRemoved;
    readonly HashSet<string> failed=new HashSet<string>();
    readonly List<Collider> siblingShapes=new List<Collider>();
    public static string GearKey(string n){
        if(n=="COL_82")return "gearN";
        if(n=="COL_36"||n=="COL_37")return "gearL";
        if(n=="COL_62"||n=="COL_63")return "gearR";
        return null;
    }
    public void WheelImpact(SphereCollider w,Vector3 point,Vector3 normal,float speed){
        var key=GearKey(w.name);
        if(key==null||failed.Contains(key)||Health<=0)return;
        if(speed>5.5f)GroundVisual(point,normal,speed,w);
        if(speed>=(key=="gearN"?9:11))DropGear(key,true);
    }
    void DropGear(string key,bool spawn){
        if(!failed.Add(key))return;
        foreach(var w in GetComponentsInChildren<SphereCollider>(true))
            if(GearKey(w.name)==key){w.enabled=false;w.gameObject.SetActive(false);}
        var part=spawn?NewPart(key):null;GameObject wheels=null;
        foreach(var mf in GetComponentsInChildren<MeshFilter>(true)){
            if(!mf.name.StartsWith("vehicle#")||!int.TryParse(mf.name.Substring(8).Split('_')[0],out var id))continue;
            if(!(key=="gearN"?id>=75&&id<=86:key=="gearL"?id>=32&&id<=48:id>=49&&id<=65))continue;
            var mr=mf.GetComponent<MeshRenderer>();if(!mr||!mr.enabled)continue;
            if(part){
                bool tire=id==82||id==36||id==37||id==62||id==63;
                if(tire&&!wheels)wheels=NewPart(key+"_wheels");
                Piece(tire?wheels:part,mf,mf.sharedMesh);
            }
            mr.enabled=false;
        }
        float budget=key=="gearN"?.008f:.016f;
        if(wheels)ReleasePart(wheels,budget*.35f);
        if(part)ReleasePart(part,budget*(wheels?.65f:1));
    }
    GameObject NewPart(string key){
        var go=new GameObject("H6J detached "+key);
        go.transform.SetPositionAndRotation(transform.position,transform.rotation);
        if(Datum.origin)go.transform.SetParent(Datum.origin,true);
        Debris.Add(go);return go;
    }
    void Piece(GameObject part,MeshFilter mf,Mesh mesh){
        var t=new GameObject(mf.name).transform;t.SetParent(part.transform,false);
        t.SetPositionAndRotation(mf.transform.position,mf.transform.rotation);t.localScale=mf.transform.lossyScale;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mf.GetComponent<MeshRenderer>().sharedMaterials;
    }
    void ReleasePart(GameObject part,float fraction){
        LineSkin(part,true);
        var host=GetComponentInParent<Rigidbody>();
        var own=host?host.GetComponentsInChildren<Collider>():GetComponentsInChildren<Collider>();
        if(!part.GetComponentInChildren<Collider>()){
            bool any=false;Bounds bounds=default;
            foreach(var mf in part.GetComponentsInChildren<MeshFilter>()){
                var m=mf.sharedMesh;var verts=m.vertices;
                var matrix=part.transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                if(mf.name=="InnerSkin")continue;
                foreach(var idx in m.triangles){
                    var p=matrix.MultiplyPoint3x4(verts[idx]);
                    if(!any){bounds=new Bounds(p,Vector3.zero);any=true;}else bounds.Encapsulate(p);
                }
            }
            if(!any){Debris.Remove(part);if(Application.isPlaying)Destroy(part);else DestroyImmediate(part);return;}
            var box=part.AddComponent<BoxCollider>();box.center=bounds.center;
            box.size=Vector3.Max(bounds.size*.73f,Vector3.one*.075f);
        }
        var rb=part.AddComponent<Rigidbody>();
        rb.mass=Mathf.Max(.01f,InitialKg*fraction);
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        rb.drag=.16f;rb.angularDrag=1.25f;rb.maxDepenetrationVelocity=.32f;
#else
        rb.linearDamping=.16f;rb.angularDamping=1.25f;rb.maxDepenetrationVelocity=.32f;
#endif
        rb.maxAngularVelocity=4;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        foreach(var c in part.GetComponentsInChildren<Collider>()){
            c.sharedMaterial=DeadRubber;
            foreach(var other in own)if(other.enabled)Physics.IgnoreCollision(c,other,true);
            foreach(var other in siblingShapes)if(other&&other.enabled)Physics.IgnoreCollision(c,other,true);
            siblingShapes.Add(c);
        }
        rb.ResetCenterOfMass();rb.ResetInertiaTensor();
        if(host){
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
            rb.velocity=host.velocity+Vector3.ClampMagnitude(host.GetPointVelocity(rb.worldCenterOfMass)-host.velocity,8);
#else
            rb.linearVelocity=host.linearVelocity+Vector3.ClampMagnitude(host.GetPointVelocity(rb.worldCenterOfMass)-host.linearVelocity,8);
#endif
            rb.angularVelocity=Vector3.ClampMagnitude(host.angularVelocity,3);
        }
        ShedKg+=rb.mass;
        if(MassRemoved!=null)MassRemoved(rb.mass);
        else if(host)host.mass=Mathf.Max(1,host.mass-rb.mass);
        if(Application.isPlaying)Destroy(part,60);
    }
    static PhysicMaterial dead;
    static PhysicMaterial DeadRubber=>dead?dead:(dead=new PhysicMaterial("Mistel debris"){
        bounciness=0,bounceCombine=PhysicMaterialCombine.Minimum,dynamicFriction=.62f,staticFriction=.74f
    });
    void SplitPanel(Panel panel,bool spawn){
        if(!failed.Add(panel.node.name))return;
        var mf=panel.node.GetComponent<MeshFilter>();var mesh=mf.sharedMesh;
        mf.GetComponent<MeshRenderer>().enabled=false;
        foreach(var c in panel.node.GetComponentsInChildren<Collider>())c.enabled=false;
        if(!spawn)return;
        var matrix=transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
        int axis=panel.channel==2?1:0;
        var x=mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)[axis]).ToArray();
        float lo=x.Min(),width=Mathf.Max(.001f,x.Max()-lo);
        var pieces=new List<int>[5,mesh.subMeshCount];
        var area=new float[5];var coords=mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();
        for(int k=0;k<mesh.subMeshCount;k++){
            var idx=mesh.GetTriangles(k);
            for(int i=0;i<idx.Length;i+=3){
                int j=Mathf.Clamp((int)((x[idx[i]]+x[idx[i+1]]+x[idx[i+2]]-3*lo)*5/(3*width)),0,4);
                var a=coords[idx[i]];
                area[j]+=Vector3.Cross(coords[idx[i+1]]-a,coords[idx[i+2]]-a).magnitude;
                var list=pieces[j,k]??(pieces[j,k]=new List<int>());
                list.Add(idx[i]);list.Add(idx[i+1]);list.Add(idx[i+2]);
            }
        }
        for(int j=0;j<5;j++){
            int n=0;for(int k=0;k<mesh.subMeshCount;k++)n+=pieces[j,k]?.Count??0;
            if(n==0)continue;
            var chunk=NewPart(panel.node.name+"_"+j);
            var cut=Instantiate(mesh);
            for(int k=0;k<mesh.subMeshCount;k++)cut.SetTriangles(pieces[j,k]??new List<int>(),k,false);
            Crumple(cut,matrix);Piece(chunk,mf,cut);
            if(Application.isPlaying)Destroy(cut,61);
            ReleasePart(chunk,.004f*area[j]/Mathf.Max(.000001f,area.Sum()));
        }
    }
    string Fragment(Vector3 p){
        var zone=Section(p);
        if(!shattered || IsStabilizer(zone))return zone;
        float x=Mathf.Abs(p.x);
        string side=p.x<0?"L":"R";
        float z=p.z+.24f*Mathf.Sin(4*p.x+2*p.y);
        if(zone=="nose")return z>11?"cap":zone;
        if(zone=="tail")return z< -14?"fin":zone;
        if(zone!="body")return x>13?"tip"+side:x>9.7f?"outer"+side:zone;
        if(x>4.1f)return "root"+side;
        if(x>1.54f)return (z>0?"bay":"aft")+side;
        if(z>6.4f)return "forward";
        if(z< -8.8f)return "back";
        if(p.y<-.46f && Mathf.Abs(z)<4.45f)return "belly";
            return p.z>4.9f?"frontSection":p.z< -6.6f?"rearSection":zone;
    }

    void OnDestroy(){if(puff){if(Application.isPlaying)Destroy(puff);else DestroyImmediate(puff);}foreach(var mat in finishes)if(mat){if(Application.isPlaying)Destroy(mat);else DestroyImmediate(mat);}foreach(var mesh in copies)if(mesh){if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);}}
 }
}
