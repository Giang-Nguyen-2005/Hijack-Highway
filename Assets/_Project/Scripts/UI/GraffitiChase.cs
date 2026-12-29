using System.Linq;
using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using UnityEngine;

namespace HijackHighway.UI
{
    /// A rider tosses his bag of money in the lobby until an officer blows the whistle some way behind him: the bag bursts on the floor, the money
    /// flies, both run out of the picture, and only he comes back, out of breath.
    /// He plays <rider>_LobbyChase himself (Graffiti Kid had it first). The officer and the money are one model with one clip of the same length
    /// (Resources/Characters/OfficerLobby, which also has his take for SkyfangHeist), laid out around the stand of the rider, so both only have to be shown at the same time.
    internal sealed class GraffitiChase
    {
        internal const string Take = "_LobbyChase";
        internal string Clip { get; }
        internal const string Officer = "Characters/OfficerLobby";
        internal const float Scale = 1.135f;                    // the size the lobby gives Graffiti Kid; the clips were made together
        private const float Body = .5701f;                      // hips to head of the officer on his first frame, before that size
        internal static readonly Vector3 Soles = new Vector3(-.046f, 0f, .12f);    // where the rider stands in the space of the clips
        private const float Shout = 2.8f, FarShout = 5.7f, Noticed = 2.64f;      // the whistle, and again far off in the empty street; what to take off the time for the mark of NoticeMark

        private readonly GameObject officer;
        private readonly AnimationClip clip;
        private readonly Transform hips, rider, shade;
        private readonly NoticeMark mark;
        private static AudioClip whistle;
        private int heard;

        // The clip brings the last note down into a hand and to a hip pocket. Street Thief has no pocket and gets none.
        // The chicken has none either: the note stays with the hand until the beak takes it, and is swallowed.
        private const float Caught = 9.8f, Taken = 10.2f, Gulp = 10.3f, Gone = 10.47f, Late = .15f, Reach = .085f, HalfNote = .115f;
        private readonly Transform note, palm, head;
        private readonly bool noNote;
        private Transform keeper;
        private Vector3 notePlace;
        private Quaternion noteTurn;

        /// The floor below the rider, who leaves his stand in this act.
        internal Vector3 Under { get; private set; }

        internal static GraffitiChase Create(string take, GameObject actor, GameObject officer, Transform shade, int layer)
        {
            var rig = actor.GetComponentInChildren<Animator>();
            if (!officer || !rig || !rig.isHuman) return null;
            var clip = Resources.LoadAll<AnimationClip>(Officer).FirstOrDefault(c => c.name.EndsWith("Officer_LobbyChase"));
            var parts = officer.GetComponentsInChildren<Transform>(true);
            var hips = parts.FirstOrDefault(p => p.name.EndsWith("Hips"));
            var head = parts.FirstOrDefault(p => p.name.EndsWith("Head"));
            return clip && hips && head ? new GraffitiChase(take, rig, actor, officer, clip, hips, head, shade, layer) : null;
        }

        private GraffitiChase(string take, Animator rig, GameObject actor, GameObject officer, AnimationClip clip, Transform hips, Transform head, Transform shade, int layer)
        {
            Clip = take;
            this.officer = officer;
            this.clip = clip;
            this.hips = hips;
            this.shade = shade;
            rider = rig.GetBoneTransform(HumanBodyBones.Hips);
            mark = new NoticeMark(actor.transform.parent, rig.GetBoneTransform(HumanBodyBones.Head), layer, 1f);
            noNote = take.StartsWith("Thief");
            if (noNote || take.StartsWith("Chicken"))
                note = officer.GetComponentsInChildren<Transform>(true).FirstOrDefault(p => p.name.EndsWith("MN_Bill9"));
            if (note && !noNote)
            {
                palm = rig.GetBoneTransform(HumanBodyBones.RightHand);
                this.head = rig.GetBoneTransform(HumanBodyBones.Head);
            }
            Fit(officer, clip, hips, head);
            Show(false);
        }

        /// Gives the officer his size: measured, so that the units of the file do not matter. Every take of his begins with the same stance.
        internal static float Fit(GameObject officer, AnimationClip clip, Transform hips, Transform head)
        {
            officer.transform.localScale = Vector3.one;
            clip.SampleAnimation(officer.transform.GetChild(0).gameObject, 0f);
            float size = Scale * Body / Mathf.Max(.0001f, Vector3.Distance(hips.position, head.position));
            officer.transform.localScale = Vector3.one * size;
            return size;
        }

        // The holder keeps the place, the clip moves what is below it.
        private GameObject Model => officer.transform.GetChild(0).gameObject;

        private void Show(bool on)
        {
            if (officer && officer.activeSelf != on) officer.SetActive(on);
            if (shade && shade.gameObject.activeSelf != on) shade.gameObject.SetActive(on);
        }

        private static float Ramp(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// After the pose of this frame.
        internal void Tick(string playing, float t, Vector3 stand, float facing, Quaternion view)
        {
            bool on = playing == Clip;
            mark.Tick(on, t - Noticed, view);
            float away = on ? Ramp(t, 3.3f, 3.6f) * (1f - Ramp(t, 7.5f, 8.05f)) : 0f;
            Under = Vector3.Lerp(stand, new Vector3(rider.position.x, stand.y, rider.position.z), away);
            if (!on) heard = 0;
            else if (heard == 0 && t > Shout && t < Shout + .6f) { heard = 1; Blow(.3f); }
            else if (heard == 1 && t > FarShout) { heard = 2; Blow(.07f); }
            Show(on);
            if (!on || t < Caught) keeper = null;
            if (!on) return;
            var turn = Quaternion.Euler(0f, facing, 0f);
            officer.transform.SetPositionAndRotation(stand - turn * Soles * Scale, turn);
            clip.SampleAnimation(Model, Mathf.Min(t, clip.length));
            if (note && noNote) note.localScale = Vector3.zero;
            else if (note && palm && head && t >= Caught) Hold(t, turn * Vector3.back);
            if (shade) shade.position = new Vector3(hips.position.x, stand.y, hips.position.z);
        }

        private void Hold(float t, Vector3 into)
        {
            if (!keeper && t < Caught + Late) Keep(palm);
            if (!keeper || t >= Gone)
            {
                note.localScale = Vector3.zero;
                return;
            }
            Place();
            if (t < Taken) return;
            if (keeper != head) Keep(head);
            // lengthways down the throat: the front end stops short of the face in there, the rest follows it and is gone
            float sunk = Mathf.InverseLerp(Gulp, Gone, t);
            var along = note.rotation * Vector3.up;
            note.position += along * (Mathf.Sign(Vector3.Dot(along, into)) * (Reach * Mathf.Min(1f, 2f * sunk) + HalfNote * sunk));
            note.localScale = Vector3.Scale(note.localScale, new Vector3(Mathf.Sqrt(1f - sunk), 1f - sunk, 1f));
        }

        private void Keep(Transform by)
        {
            keeper = by;
            var undo = Quaternion.Inverse(by.rotation);
            notePlace = undo * (note.position - by.position);
            noteTurn = undo * note.rotation;
        }

        private void Place() => note.SetPositionAndRotation(keeper.position + keeper.rotation * notePlace, keeper.rotation * noteTurn);

        internal static void Blow(float volume)
        {
            if (AudioService.Comic("Whistle", volume * 2f)) return;
            if (ServiceLocator.TryGet<IAudioService>(out var sound)) sound.PlaySFX(whistle ? whistle : whistle = Whistle(), volume);
        }

        // A pea whistle: one short blast, one long.
        private static AudioClip Whistle()
        {
            const int rate = 22050;
            var wave = new float[(int)(rate * .95f)];
            float phase = 0f, second = 0f;
            for (int i = 0; i < wave.Length; i++)
            {
                float t = (float)i / rate;
                float trill = Mathf.Sin(2f * Mathf.PI * 34f * t);
                phase += 2f * Mathf.PI * (2350f + 90f * trill) / rate;
                second += 2f * Mathf.PI * (2790f + 110f * trill) / rate;
                float blow = Mathf.Clamp01(t * 90f) * Mathf.Clamp01((.17f - t) * 50f)
                    + Mathf.Clamp01((t - .24f) * 90f) * Mathf.Clamp01((.92f - t) * 9f);
                wave[i] = (.42f * Mathf.Sin(phase) + .3f * Mathf.Sin(second)) * (.72f + .28f * trill) * blow;
            }
            var made = AudioClip.Create("Lobby whistle", wave.Length, 1, rate, false);
            made.SetData(wave, 0);
            return made;
        }

        internal void Dispose()
        {
            Show(false);
            mark.Dispose();
        }
    }

    /// The exclamation mark that pops up beside the head of a lobby rider who has noticed something.
    internal sealed class NoticeMark
    {
        private readonly Transform head;
        private readonly float side, rise;                       // of the picture: -1 left of the head, 1 right, 0 above it when it rises
        private readonly GameObject mark;
        private readonly Mesh sign, rim;
        private readonly Material red, white;

        internal NoticeMark(Transform parent, Transform head, int layer, float side = -1f, float rise = -.02f)
        {
            this.head = head;
            this.side = side;
            this.rise = rise;
            var shader = Resources.Load<Shader>("HighwayUI/Showroom");
            if (!head || !shader || !shader.isSupported) return;
            red = new Material(shader) { name = "Mark" };
            red.SetFloat("_Part", 5f);
            white = new Material(shader) { name = "Mark rim" };
            white.SetFloat("_Part", 4f);
            mark = new GameObject("Mark") { layer = layer };
            mark.transform.SetParent(parent, false);
            Face(sign = Sign(0f, 0f), red);
            Face(rim = Sign(.035f, .01f), white);
            mark.SetActive(false);

            void Face(Mesh mesh, Material material)
            {
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
                part.transform.SetParent(mark.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                var face = part.GetComponent<MeshRenderer>();
                face.sharedMaterial = material;
                face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Faces the camera; grown by a rim and set back by depth.
        private static Mesh Sign(float grow, float depth)
        {
            float g = grow;
            var mesh = new Mesh { name = grow > 0f ? "Mark rim" : "Mark" };
            mesh.vertices = new[]
            {
                new Vector3(-.075f - g, .13f - g, depth), new Vector3(-.115f - g, .44f + g, depth), new Vector3(.115f + g, .44f + g, depth), new Vector3(.075f + g, .13f - g, depth),
                new Vector3(-.075f - g, -.07f - g, depth), new Vector3(-.075f - g, .07f + g, depth), new Vector3(.075f + g, .07f + g, depth), new Vector3(.075f + g, -.07f - g, depth),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static float Ramp(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// Up at .5 s, gone at 1.2 s.
        internal void Tick(bool on, float t, Quaternion view)
        {
            if (!mark) return;
            float size = on ? Ramp(t, .48f, .6f) * (1f - Ramp(t, 1.12f, 1.24f)) * (1f + .35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .5f) / .22f))) : 0f;
            bool shown = size > .01f;
            if (mark.activeSelf != shown) mark.SetActive(shown);
            if (!shown) return;
            mark.transform.SetPositionAndRotation(head.position + view * Vector3.right * (.54f * side) + Vector3.up * rise, view * Quaternion.Euler(0f, 0f, -10f * side));
            mark.transform.localScale = Vector3.one * size;
        }

        internal void Dispose()
        {
            foreach (var made in new Object[] { mark, sign, rim, red, white })
                if (made) Object.Destroy(made);
        }
    }
}
