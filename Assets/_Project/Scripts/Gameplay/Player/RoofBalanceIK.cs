using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    // Unity sends IK callbacks to the Animator object, not the parent controller.
    // Runs after the cars have moved (their Update has the default order).
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(50)]
    public sealed class RoofBalanceIK : MonoBehaviour
    {
        internal PlayerController Rider;
        internal float Compression;
        internal bool Landing;                                       // the clip of the flight may still be fading out
        private Animator rig;

        private void Awake() => rig = GetComponent<Animator>();

        // RidingState places the rider before the car moves on, so he trailed it by one frame of travel and
        // jerked back and forth on the roof whenever the frame time changed. Put him on the roof of this frame.
        private void Update()
        {
            if (Rider == null || GameSessionManager.Instance?.CurrentState != SessionState.Playing) return;
            var car = Rider.CurrentVehicle;
            if (Rider.CurrentState != Rider.RidingState || car == null || !car.IsPlayerHijacked) return;
            Rider.transform.SetPositionAndRotation(car.RiderPosition,car.RoofPivot.rotation);
        }

        private void OnAnimatorIK(int layer)
        {
            if (layer != 0 || Rider == null || !rig.isHuman) return;
            rig.SetLookAtWeight(0f);
            Clear(AvatarIKGoal.LeftFoot);
            Clear(AvatarIKGoal.RightFoot);
            rig.SetIKHintPositionWeight(AvatarIKHint.LeftKnee,0);
            rig.SetIKHintPositionWeight(AvatarIKHint.RightKnee,0);
            var state = GameSessionManager.Instance?.CurrentState;
            if (state != SessionState.Playing && state != SessionState.Paused) return;
            var car = Rider.CurrentVehicle;
            if (Rider.CurrentState != Rider.RidingState || car == null || !car.IsPlayerHijacked) return;

            // Keep the authored stance, only correcting height and excessive ankle roll.
            var left = rig.GetIKPosition(AvatarIKGoal.LeftFoot);
            var right = rig.GetIKPosition(AvatarIKGoal.RightFoot);
            var roof = car.RiderPosition;
            var feet = (left + right) * .5f;
            float leftY = roof.y + Mathf.Clamp(rig.leftFeetBottomHeight,.065f,.21f);
            float rightY = roof.y + Mathf.Clamp(rig.rightFeetBottomHeight,.065f,.21f);
            float height = Mathf.Clamp(Mathf.Min(leftY-left.y,rightY-right.y),-.32f,Landing ? 2f : .12f);
            Vector3 shift = Vector3.ClampMagnitude(new Vector3(roof.x-feet.x,0,roof.z-feet.z),.28f);
            rig.bodyPosition += shift + Vector3.up * (height - Compression);
            Plant(AvatarIKGoal.LeftFoot,left+shift,leftY);
            Plant(AvatarIKGoal.RightFoot,right+shift,rightY);
            // Pull the knees forward: with foot IK, Unity picks the knee bend from the bind pose,
            // and Meshy rigs with near-straight bind legs folded backward on landing.
            Hint(AvatarIKHint.LeftKnee,HumanBodyBones.LeftLowerLeg,shift);
            Hint(AvatarIKHint.RightKnee,HumanBodyBones.RightLowerLeg,shift);
            float steer = Mathf.Clamp(car.Velocity.x / 12f,-1f,1f);
            rig.SetLookAtWeight(.54f,.16f,.65f,0f,.68f);
            rig.SetLookAtPosition(roof + new Vector3(steer*3f,1.55f,8f));
        }

        private void Hint(AvatarIKHint hint,HumanBodyBones knee,Vector3 shift)
        {
            var bone = rig.GetBoneTransform(knee);
            if (bone == null) return;
            var forward = Vector3.ProjectOnPlane(rig.bodyRotation * Vector3.forward,Vector3.up).normalized;
            rig.SetIKHintPositionWeight(hint,.85f);
            rig.SetIKHintPosition(hint,bone.position + shift + forward * .45f);
        }

        private void Clear(AvatarIKGoal goal)
        {
            rig.SetIKPositionWeight(goal,0);
            rig.SetIKRotationWeight(goal,0);
        }

        private void Plant(AvatarIKGoal goal,Vector3 foot,float y)
        {
            foot.y = y;
            rig.SetIKPositionWeight(goal,1f);
            rig.SetIKPosition(goal,foot);
            var orientation = rig.GetIKRotation(goal);
            var forward = Vector3.ProjectOnPlane(orientation * Vector3.forward,Vector3.up);
            if (forward.sqrMagnitude < .01f) return;
            rig.SetIKRotationWeight(goal,.82f);
            rig.SetIKRotation(goal,Quaternion.LookRotation(forward,Vector3.up));
        }
    }
}
