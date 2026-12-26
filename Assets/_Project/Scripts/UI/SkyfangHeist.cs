using System.Linq;
using HijackHighway.Systems.Audio;
using UnityEngine;

namespace HijackHighway.UI
{
    /// Skyfang Striker does not run from the police. An officer blows his whistle behind her in the lobby, she snaps her fingers, and the shark takes his cap
    /// and chases him out of the picture. The cap comes flying back to her, she spins it on a finger and flicks it away.
    /// She plays Skyfang_LobbyHunt herself (Resources/Characters/SkyfangLobby). The officer is the one of GraffitiChase with another take of the same length;
    /// the water and the shark are SkyfangTide.Lobby.cs, laid out in the same space.
    internal sealed class SkyfangHeist
    {
        internal const string Clip = SkyfangTide.Hunt;
        private const string Take = "Officer_LobbyHunt";
        private const float Shout = 2.8f, Noticed = 7.58f;      // the whistle; what to take off the time for the mark of NoticeMark
        private const float Catch = 10.06f, Flick = 11.52f;     // between these the cap turns on her finger
        private const float Nail = .0352f;                      // from the last joint of her finger to its tip, in the lobby

        private readonly GameObject officer;
        private readonly AnimationClip clip;
        private readonly Transform hips, cap, finger, knuckle, shade;
        private readonly NoticeMark mark;
        private readonly float size;
        private Vector3 drift;
        private bool whistled;

        internal static SkyfangHeist Create(GameObject actor, GameObject officer, Transform shade, int layer)
        {
            var rig = actor.GetComponentInChildren<Animator>();
            if (!officer || !rig || !rig.isHuman) return null;
            var clip = Resources.LoadAll<AnimationClip>(GraffitiChase.Officer).FirstOrDefault(c => c.name.EndsWith(Take));
            var parts = officer.GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => parts.FirstOrDefault(p => p.name.EndsWith(name));
            var hips = Part("Hips");
            var head = Part("Head");
            return clip && hips && head ? new SkyfangHeist(rig, actor, officer, clip, hips, head, Part("PO_Cap"), shade, layer) : null;
        }

        private SkyfangHeist(Animator rig, GameObject actor, GameObject officer, AnimationClip clip, Transform hips, Transform head, Transform cap, Transform shade, int layer)
        {
            this.officer = officer;
            this.clip = clip;
            this.hips = hips;
            this.cap = cap;
            this.shade = shade;
            finger = rig.GetBoneTransform(HumanBodyBones.LeftIndexDistal);
            knuckle = rig.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate);
            mark = new NoticeMark(actor.transform.parent, head, layer, 0f, .44f);
            size = GraffitiChase.Fit(officer, clip, hips, head);
            Show(false);
        }

        private void Show(bool on)
        {
            if (officer && officer.activeSelf != on) officer.SetActive(on);
            if (shade && shade.gameObject.activeSelf != on) shade.gameObject.SetActive(on);
        }

        /// The quiet parts of her 20 s idle, where the act can begin without cutting into another gesture.
        internal static bool Calm(float idle) => idle > 5f && idle < 7.5f || idle > 13f && idle < 15.5f;

        /// After the pose of this frame, before the water is drawn.
        internal void Tick(string playing, float t, Vector3 stand, float facing, Quaternion view, SkyfangTide tide)
        {
            bool on = playing == Clip;
            Show(on);
            if (!on)
            {
                mark.Tick(false, 0f, view);
                whistled = false;
                drift = Vector3.zero;
                return;
            }
            if (!whistled && t > Shout && t < Shout + .6f) { whistled = true; GraffitiChase.Blow(.3f); }
            var turn = Quaternion.Euler(0f, facing, 0f);
            officer.transform.localScale = Vector3.one * size;
            officer.transform.SetPositionAndRotation(stand - turn * GraffitiChase.Soles * GraffitiChase.Scale, turn);
            tide?.Lay(officer.transform.position, turn, GraffitiChase.Scale);
            clip.SampleAnimation(officer.transform.GetChild(0).gameObject, Mathf.Min(t, clip.length));
            if (cap && finger && knuckle && t > Catch)
            {
                // Her finger is posed by the avatar, which can put it a little beside the place the clip of the cap was made for.
                // The bone of the cap is where a fingertip touches its lining.
                if (t < Flick) drift = finger.position + (finger.position - knuckle.position).normalized * Nail - cap.position;
                cap.position += drift;
            }
            if (shade) shade.position = new Vector3(hips.position.x, stand.y, hips.position.z);
            mark.Tick(true, t - Noticed, view);
        }

        internal void Dispose()
        {
            Show(false);
            mark.Dispose();
        }
    }
}
