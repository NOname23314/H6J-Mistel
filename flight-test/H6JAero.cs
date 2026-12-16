using System;
using UnityEngine;

namespace Mistel3A
{
 // Distributed lifting-surface aerodynamics for the released H-6J.
 // Every panel evaluates the local airflow (including the airframe's rotation),
 // so pitch/roll damping, stall and the moments from a missing wing or tail come
 // out of geometry instead of a single force at the centre of mass.
 public sealed class H6JAero
 {
    public sealed class Panel {
        public Vector3 Position;   // local centre of pressure
        public float Area;         // m2
        public float Span;         // m
        public float ClAlpha;      // per radian
        public float Cd0;
        public float Stall;        // radians
        public float Incidence;    // built-in rigging angle, radians
        public string Zone;        // damage zone feeding the area scale
        public bool Vertical;      // true: side force in X instead of lift in Y
    }
    public static readonly Panel[] Panels={
        // Wing halves: 2 x 64.7 m2, 17.05 m semi-span, AR 9.
        new Panel{Position=new Vector3(-8.5f,0f,0f),Area=64.7f,Span=17.05f,ClAlpha=4.5f,Cd0=.014f,Stall=.26f,Zone="left"},
        new Panel{Position=new Vector3( 8.5f,0f,0f),Area=64.7f,Span=17.05f,ClAlpha=4.5f,Cd0=.014f,Stall=.26f,Zone="right"},
        // Tailplane: 2 x 16 m2 at the rear.
        // 0.86 deg of tailplane rigging keeps the tail at zero lift near cruise.
        new Panel{Position=new Vector3(-3.2f,1.3f,-12.8f),Area=16f,Span=6.5f,ClAlpha=3.6f,Cd0=.010f,Stall=.30f,Incidence=.015f,Zone="tail"},
        new Panel{Position=new Vector3( 3.2f,1.3f,-12.8f),Area=16f,Span=6.5f,ClAlpha=3.6f,Cd0=.010f,Stall=.30f,Incidence=.015f,Zone="tail"},
        // Fin: side force from sideslip, same q scaling.
        new Panel{Position=new Vector3(0f,4.2f,-13.2f),Area=22f,Span=6.6f,ClAlpha=2.2f,Cd0=.012f,Stall=.35f,Zone="tail",Vertical=true},
    };
    public static void Apply(Rigidbody body,Transform frame,float density,Func<string,float> loss){
        if(!body)return;
        foreach(var p in Panels){
            var world=frame.TransformPoint(p.Position);
            var velocity=body.GetPointVelocity(world);
            var speed=velocity.magnitude;
            if(speed<3f)continue;
            var scale=Mathf.Clamp01(1f-(loss!=null?loss(p.Zone):0f));
            if(scale<=.02f)continue;
            var local=frame.InverseTransformDirection(velocity);
            var aoa=(p.Vertical?Mathf.Atan2(local.x,Mathf.Max(1f,local.z)):Mathf.Atan2(-local.y,Mathf.Max(1f,local.z)))-p.Incidence;
            var limit=p.Vertical?p.Stall:p.Stall;
            var cl=p.ClAlpha*aoa;
            if(Mathf.Abs(aoa)>limit)cl*=Mathf.Max(0f,1f-(Mathf.Abs(aoa)-limit)*3.2f);
            cl=Mathf.Clamp(cl,-1.7f,1.7f)*scale;
            var aspect=p.Span*p.Span/p.Area;
            var cd=(p.Cd0+cl*cl/(Mathf.PI*aspect*.85f))*scale;
            var q=.5f*density*speed*speed*p.Area;
            var direction=p.Vertical?-frame.right:frame.up;
            // Sideslip to the right pushes the fin left, so the fin direction flips.
            body.AddForceAtPosition(direction*(cl*q)-velocity.normalized*(cd*q),world,ForceMode.Force);
        }
    }
}
}
