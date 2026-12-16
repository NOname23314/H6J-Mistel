using UnityEngine;

namespace Mistel3A
{
    // Also compiled by the isolated Unity editor verification project.
    public sealed class ExitGate
    {
        int consecutive;
        public bool Ready(float distance, float configured, bool blocked)
        {
            if(blocked || !(distance >= configured)) consecutive=0;
            else consecutive++;
            return consecutive>=3;
        }

        public static float RearDistance(BoxCollider[] boxes,Vector3 displacement,Vector3 root){
            float distance=displacement.magnitude;
            var axis=displacement.normalized;
            foreach(var box in boxes){
                var t=box.transform;
                var center=t.TransformPoint(box.center)-root;
                var half=box.size*.5f;
                var local=t.localToWorldMatrix.transpose.MultiplyVector(axis);
                float radius=Mathf.Abs(local.x)*half.x+Mathf.Abs(local.y)*half.y+Mathf.Abs(local.z)*half.z;
                distance=Mathf.Min(distance,displacement.magnitude+Vector3.Dot(center,axis)-radius);
            }
            return Mathf.Max(0,distance);
        }
        public static bool Blocked(BoxCollider[] boxes, Transform owner, Collider[] buffer)
        {
            foreach(var box in boxes)
            {
                var t=box.transform;
                var half=Vector3.Scale(box.size,t.lossyScale)*.5f;
                int n=Physics.OverlapBoxNonAlloc(t.TransformPoint(box.center),half+Vector3.one*.65f,
                    buffer,t.rotation,~0,QueryTriggerInteraction.Ignore);
                if(n==buffer.Length)return true;
                for(int i=0;i<n;i++)if(!buffer[i].transform.IsChildOf(owner))return true;
            }
            return false;
        }
    }
}
