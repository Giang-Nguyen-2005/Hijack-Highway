using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    // Fixed-step ragdoll. Each joint follows a weighted point, with distance
    // constraints to keep the torso rigid and the limbs free to swing.
    internal sealed class CrashTumble
    {
        private static readonly string[] names = {
            "Hips","Spine2","Head","HeadTop_End",
            "LeftArm","LeftForeArm","LeftHand","RightArm","RightForeArm","RightHand",
            "LeftUpLeg","LeftLeg","LeftFoot","RightUpLeg","RightLeg","RightFoot"
        };
        private static readonly int[] parent={-1,0,1,2,1,4,5,1,7,8,0,10,11,0,13,14};
        private static readonly int[] aim={1,2,3,-1,5,6,-1,8,9,-1,11,12,-1,14,15,-1};
        private readonly Transform[] bones=new Transform[16];
        private readonly Vector3[] point=new Vector3[16], before=new Vector3[16], axis=new Vector3[16];
        private readonly Quaternion[] bind=new Quaternion[16], restore=new Quaternion[16];
        private readonly List<(int a,int b,float distance)> links=new List<(int,int,float)>(28);
        private Vector3 hipsHome;
        private float accumulator;
        private const float Step=1f/90f;
        private readonly Animator animator;
        internal bool Active {get;private set;}

        internal CrashTumble(Transform model,Animator driver)
        {
            animator=driver;
            foreach(var bone in model.GetComponentsInChildren<Transform>(true))
                for(int i=0;i<names.Length;i++)
                    if(bone.name=="mixamorig:"+names[i] || bone.name==names[i] ||
                       (i==1 && bone.name=="Spine") || (i==3 && bone.name=="head_end")) bones[i]=bone;
        }

        private void Link(int a,int b) => links.Add((a,b,(point[a]-point[b]).magnitude));

        internal void Launch(bool collision)
        {
            if(Active || animator==null) return;
            foreach(var bone in bones) if(bone==null) return;
            hipsHome=bones[0].localPosition;
            links.Clear();
            accumulator=0;
            float side=bones[0].position.x>0 ? -1 : 1;
            for(int i=0;i<16;i++)
            {
                point[i]=bones[i].position;
                bind[i]=bones[i].rotation;
                restore[i]=bones[i].localRotation;
                Vector3 radius=point[i]-point[0];
                Vector3 velocity=new Vector3(side*2.2f,collision ? 5.8f : 2.5f,collision ? 8 : 6)
                    +Vector3.Cross(new Vector3(6,side*2,side*3),radius);
                before[i]=point[i]-velocity*Step;
                if(i>0) Link(parent[i],i);
            }
            Link(4,7); Link(10,13); Link(4,13); Link(7,10); Link(0,4); Link(0,7);
            Link(1,10); Link(1,13); Link(0,2);
            for(int i=0;i<16;i++) if(aim[i]>=0) axis[i]=point[aim[i]]-point[i];
            animator.enabled=false;
            Active=true;
        }

        internal void Pose(float dt)
        {
            if(!Active) return;
            accumulator+=Mathf.Min(.075f,dt);
            while(accumulator>=Step)
            {
                accumulator-=Step;
                for(int i=0;i<16;i++)
                {
                    Vector3 p=point[i];
                    point[i]+= (p-before[i])*.995f+Vector3.down*(24*Step*Step);
                    before[i]=p;
                }
                for(int pass=0;pass<6;pass++)
                {
                    foreach(var link in links)
                    {
                        Vector3 delta=point[link.b]-point[link.a];
                        float len=delta.magnitude;
                        if(len<.0001f) continue;
                        var correction=delta*(.5f*(len-link.distance)/len);
                        point[link.a]+=correction;
                        point[link.b]-=correction;
                    }
                    for(int i=0;i<16;i++)
                    {
                        float floor=i<4 ? .24f : .115f;
                        if(point[i].y>=floor) continue;
                        Vector3 speed=point[i]-before[i];
                        point[i].y=floor;
                        before[i]=point[i]-new Vector3(speed.x*.82f,Mathf.Abs(speed.y)*.24f,speed.z*.82f);
                    }
                }
            }
            bones[0].position=point[0];
            for(int i=0;i<16;i++)
            {
                if(aim[i]<0) continue;
                Vector3 direction=point[aim[i]]-point[i];
                if(direction.sqrMagnitude>.000001f && axis[i].sqrMagnitude>.000001f)
                    bones[i].rotation=Quaternion.FromToRotation(axis[i],direction)*bind[i];
            }
        }

        internal void Reset()
        {
            if(!Active) return;
            Active=false;
            bones[0].localPosition=hipsHome;
            for(int i=0;i<16;i++) bones[i].localRotation=restore[i];
            animator.enabled=true;
            animator.Play("Base Layer.Riding",0,0);
        }
    }
}