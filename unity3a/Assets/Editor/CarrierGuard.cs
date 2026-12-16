using UnityEngine;
using System.Collections.Generic;
using System.Linq;
namespace Mistel3A {
 public sealed class CarrierGuard {
    public static ConfigurableJoint Brace(Rigidbody front,Rigidbody rear){
        var noseLock=front.gameObject.AddComponent<ConfigurableJoint>();
        noseLock.autoConfigureConnectedAnchor=false;
        noseLock.connectedBody=rear;
        noseLock.anchor=Vector3.zero;
        noseLock.connectedAnchor=rear.transform.InverseTransformPoint(front.transform.position);
        noseLock.xMotion=noseLock.yMotion=noseLock.zMotion=ConfigurableJointMotion.Locked;
        noseLock.angularXMotion=noseLock.angularYMotion=noseLock.angularZMotion=ConfigurableJointMotion.Locked;
        noseLock.projectionMode=JointProjectionMode.PositionAndRotation;
        noseLock.projectionDistance=.006f;noseLock.projectionAngle=.5f;
        return noseLock;
    }
    // Suppressing the last shape must not discard a part's inertia or move its COM.
    readonly Dictionary<Rigidbody,(bool tensor,bool center)> frozen=new Dictionary<Rigidbody,(bool,bool)>();
    public void Preserve(Rigidbody body){
        if(!body || frozen.ContainsKey(body))return;
        frozen.Add(body,(body.automaticInertiaTensor,body.automaticCenterOfMass));
        if(body.automaticCenterOfMass)body.centerOfMass=body.centerOfMass;
        if(body.automaticInertiaTensor){
            var tensor=body.inertiaTensor;
            var rotation=body.inertiaTensorRotation;
            body.inertiaTensorRotation=rotation;body.inertiaTensor=tensor;
        }
    }
    readonly HashSet<Rigidbody> isolated=new HashSet<Rigidbody>();
    public int BodyCount=>isolated.Count;
    public void Include(Transform part,Rigidbody rb,Rigidbody primary,Transform payload,Collider[] nativeGear){
        if(!part || part.IsChildOf(payload))return;
        Suppress(part,payload,nativeGear);
        if(rb && rb!=primary && rb.detectCollisions && !rb.transform.IsChildOf(payload)){
            isolated.Add(rb);rb.detectCollisions=false;
        }
    }
    readonly List<Collider> candidates=new List<Collider>();
    readonly Dictionary<Collider,Bounds> suppressed=new Dictionary<Collider,Bounds>();
    public int Count=>suppressed.Count;
    public Collider[] Restore(Collider[] initial){
        foreach(var body in isolated)if(body)body.detectCollisions=true; isolated.Clear();

        var all=initial.Concat(suppressed.Keys).Where(c=>c).Distinct().ToArray();
        foreach(var c in suppressed.Keys)if(c)c.enabled=true;
        foreach(var pair in frozen)if(pair.Key){
            if(pair.Value.center)pair.Key.ResetCenterOfMass();
            if(pair.Value.tensor)pair.Key.ResetInertiaTensor();
        }
        frozen.Clear();
        suppressed.Clear();
        return all;
    }
    public bool Blocked(Transform owner,Collider[] nearby){
        foreach(var entry in suppressed){
            var c=entry.Key;
            if(!c || !c.gameObject.activeInHierarchy)continue;
            var t=c.transform;
            var b=entry.Value;
            int count=Physics.OverlapBoxNonAlloc(t.TransformPoint(b.center),b.extents+Vector3.one*.65f,
                nearby,t.rotation,~0,QueryTriggerInteraction.Ignore);
            if(count==nearby.Length)return true;
            for(int i=0;i<count;i++)if(!nearby[i].transform.IsChildOf(owner))return true;
        }
        return false;
    }
    public void Suppress(Transform owner,Transform payload,Collider[] nativeGear){
        owner.GetComponentsInChildren<Collider>(true,candidates);
        foreach(var c in candidates){
            if(!c || !c.enabled || c.isTrigger || nativeGear.Contains(c) || c.transform.IsChildOf(payload))continue;
            if(!suppressed.ContainsKey(c)){
                var t=c.transform;
                var b=c.bounds;
                var r=Quaternion.Inverse(t.rotation);
                var e=b.extents;
                Vector3 Abs(Vector3 v)=>new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
                var half=Abs(r*Vector3.right)*e.x+Abs(r*Vector3.up)*e.y+Abs(r*Vector3.forward)*e.z;
                if(c is MeshCollider mesh && mesh.sharedMesh){
                    var local=mesh.sharedMesh.bounds;
                    suppressed[c]=new Bounds(local.center,Vector3.Scale(local.size,Abs(t.lossyScale)));
                }else if(c is BoxCollider box){
                    suppressed[c]=new Bounds(box.center,Vector3.Scale(box.size,Abs(t.lossyScale)));
                }else suppressed[c]=new Bounds(t.InverseTransformPoint(b.center),half*2);
            }
            c.enabled=false;
        }
    }

 }
}

