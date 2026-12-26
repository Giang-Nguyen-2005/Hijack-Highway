using System.Linq;
using UnityEngine;

namespace HijackHighway.UI
{
    /// Kitsune Striker tosses a flame in the lobby until an officer blows his whistle behind him, runs up and throws his arms round him: round a flame.
    /// While the officer looks for him, Kitsune stands on his old place again, snaps his fingers, and the officer runs away with his cap on fire.
    /// He plays Kitsune_LobbyDecoy himself (Resources/Characters/KitsuneLobby). The officer is the one of GraffitiChase with another take of the same length;
    /// the fire is KitsuneFlames.Decoy.cs.
    internal sealed class KitsuneDecoy
    {
        internal const string Clip = KitsuneFlames.Decoy;
        private const string Take = "Officer_LobbyDecoy";
        private const float Shout = 2.8f;

        private readonly GameObject officer;
        private readonly AnimationClip clip;
        private readonly Transform hips, shade;
        private readonly KitsuneFlames fire;
        private readonly float size;
        private bool whistled;

        internal static KitsuneDecoy Create(GameObject officer, Transform shade, KitsuneFlames fire)
        {
            if (!officer || fire == null) return null;
            var clip = Resources.LoadAll<AnimationClip>(GraffitiChase.Officer).FirstOrDefault(c => c.name.EndsWith(Take));
            var parts = officer.GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => parts.FirstOrDefault(p => p.name.EndsWith(name));
            var hips = Part("Hips");
            var head = Part("Head");
            if (!clip || !hips || !head) return null;
            fire.Meet(Part("PO_Cap"), Part("LeftHand"), Part("RightHand"));
            return new KitsuneDecoy(officer, clip, hips, head, shade, fire);
        }

        private KitsuneDecoy(GameObject officer, AnimationClip clip, Transform hips, Transform head, Transform shade, KitsuneFlames fire)
        {
            this.officer = officer;
            this.clip = clip;
            this.hips = hips;
            this.shade = shade;
            this.fire = fire;
            size = GraffitiChase.Fit(officer, clip, hips, head);
            Show(false);
        }

        private void Show(bool on)
        {
            if (officer && officer.activeSelf != on) officer.SetActive(on);
            if (shade && shade.gameObject.activeSelf != on) shade.gameObject.SetActive(on);
        }

        /// After the pose of this frame, before the fire is drawn.
        internal void Tick(string playing, float t, Vector3 stand, float facing)
        {
            bool on = playing == Clip;
            Show(on);
            if (!on) { whistled = false; return; }
            if (!whistled && t > Shout && t < Shout + .6f) { whistled = true; GraffitiChase.Blow(.3f); }
            var turn = Quaternion.Euler(0f, facing, 0f);
            officer.transform.localScale = Vector3.one * size;
            officer.transform.SetPositionAndRotation(stand - turn * GraffitiChase.Soles * GraffitiChase.Scale, turn);
            clip.SampleAnimation(officer.transform.GetChild(0).gameObject, Mathf.Min(t, clip.length));
            if (shade) shade.position = new Vector3(hips.position.x, stand.y, hips.position.z);
        }

        internal void Dispose()
        {
            Show(false);
            fire.Meet(null, null, null);
        }
    }
}
