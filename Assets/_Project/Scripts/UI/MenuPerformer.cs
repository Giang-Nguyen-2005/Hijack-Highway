using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HijackHighway.UI
{
    // Presentation only. The run prefab, controller and time scale are never modified.
    internal sealed class MenuPerformer
    {
        internal const string Idle = "Long_Breathe_and_Look_Around", Toss = "Lobby_MoneyBag",
            Taunt = "Lobby_Taunt", Cheer = "Cheer_with_Both_Hands", Agree = "Agree_Gesture",
            Dance = "Hip_Hop_Dance_2", Groove = "OMG_Groove", Cardio = "Cardio_Dance";
        readonly Transform actor, left, right, hand, head;
        readonly AnimationClip[] clips;
        readonly AnimationClipPlayable[] motions;
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly int idle;
        int action = -1;
        float elapsed, duration, idleTime, blend;
        Vector3 floor;
        bool onRoof;
        readonly Sole leftSole, rightSole;

        // Measure the rendered shoes once. A rig's Foot joint is at the ankle,
        // and its distance to the sole changes as the shoe tilts.
        readonly struct Sole
        {
            readonly Vector3 heel, toe;
            readonly Quaternion restFoot, restToe;
            readonly Transform toeJoint;
            readonly bool valid;
            public Sole(Transform foot, Transform other, Transform skin, Vector3[] vertices, Transform root, Transform toes)
            {
                var forward = root.forward;
                restFoot = Quaternion.Inverse(root.rotation) * foot.rotation;
                toeJoint = toes;
                restToe = toes != null ? toes.localRotation : Quaternion.identity;
                float low = float.PositiveInfinity;
                Vector3 front = foot.position, back = foot.position;
                foreach (var vertex in vertices)
                {
                    var p = skin.TransformPoint(vertex);
                    if ((p-foot.position).sqrMagnitude < (p-other.position).sqrMagnitude)
                        low = Mathf.Min(low,p.y);
                }
                float depth = foot.position.y-low;
                valid = depth > .002f && depth < (foot.position-other.position).magnitude;
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                foreach (var vertex in vertices)
                {
                    var p = skin.TransformPoint(vertex);
                    if (p.y > low+depth*.24f || (p-foot.position).sqrMagnitude >= (p-other.position).sqrMagnitude) continue;
                    float z = Vector3.Dot(p-foot.position,forward);
                    if (z < min) { min=z; back=p; }
                    if (z > max) { max=z; front=p; }
                }
                front.y = back.y = valid ? low : foot.position.y;
                heel = foot.InverseTransformPoint(back);
                toe = foot.InverseTransformPoint(front);
            }

            public void Stabilize(Transform foot, Quaternion facing, float movement)
            {
                if (!valid) return;
                // Clamp twist as well as tilt. Keep the shoe rigid while the ankle
                // follows the leg, allowing more bend for a moving foot.
                var neutral = facing * restFoot;
                foot.rotation = Quaternion.RotateTowards(neutral, foot.rotation, Mathf.Lerp(0f, 42f, movement));
                if (toeJoint != null)
                    toeJoint.localRotation = Quaternion.RotateTowards(restToe, toeJoint.localRotation, 5f * movement);
            }

            public Vector3 Contact(Transform foot)
            {
                if (!valid) return foot.position - Vector3.up*.10f;
                var a = foot.TransformPoint(heel);
                var b = foot.TransformPoint(toe);
                var p = (a+b)*.5f;
                p.y = Mathf.Min(a.y,b.y);
                return p;
            }
        }
        Transform bag;
        Vector3 release, catchPoint;
        bool released;
        internal bool Busy => action >= 0;
        internal bool Ready => graph.IsValid();
        internal Vector3 Center => floor + Vector3.up * .94f;

        // The saved prefab is mid-stride. Reconstruct the original skeleton only
        // on this preview instance before sampling the shoes, never on the player.
        static bool SetReferencePose(SkinnedMeshRenderer skin, Transform left, Transform right)
        {
            var bones = skin.bones;
            var bind = skin.sharedMesh.bindposes;
            if (bind.Length != bones.Length || System.Array.IndexOf(bones,left) < 0 ||
                System.Array.IndexOf(bones,right) < 0) return false;

            var meshWorld = skin.transform.localToWorldMatrix;
            for (int i = 0; i < bones.Length; i++)
            {
                var bone = bones[i];
                if (bone == null || bone.parent == null) continue;
                int parent = System.Array.IndexOf(bones, bone.parent);
                // bind[i] maps mesh coordinates into the i-th bone's local space.
                var meshToParent = parent >= 0 ? bind[parent] : bone.parent.worldToLocalMatrix * meshWorld;
                var local = meshToParent * bind[i].inverse;
                bone.SetLocalPositionAndRotation(local.GetColumn(3),local.rotation);
            }
            return true;
        }

        readonly Transform placement, hips, spine;
        readonly Quaternion facingAtRest;
        readonly bool showroom;
        readonly Transform[] legs;
        readonly Quaternion[] standingLegs;
        readonly Quaternion standingHips;
        bool calibrated;

        // Only constrain the stationary preview. Blend back to the authored pose for actions.
        void SettleIdle()
        {
            if(!showroom) return;
            actor.rotation=facingAtRest;
            float weight=Busy ? 1f-blend : 1f;
            if(weight<=0 || !calibrated) return;
            hips.rotation=Quaternion.Slerp(hips.rotation,actor.rotation*standingHips,.72f*weight);
            for(int i=0;i<legs.Length;i++)
                legs[i].localRotation=Quaternion.Slerp(legs[i].localRotation,standingLegs[i],weight*.76f);
            if(spine)
            {
                var axis=head.position-hips.position;
                var up=Quaternion.FromToRotation(axis,Vector3.up);
                spine.rotation=Quaternion.Slerp(Quaternion.identity,up,.66f*weight)*spine.rotation;
            }
        }
        internal MenuPerformer(GameObject model, Transform anchor = null)
        {
            actor = model.transform;
            showroom=anchor!=null;
            facingAtRest=actor.rotation;
            placement = anchor != null ? anchor : actor;
            floor = actor.position;
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            clips = Resources.LoadAll<AnimationClip>("Characters/ScoutMenu");
            idle = Index(Idle);
            if (idle < 0) return;
            hips=animator.GetBoneTransform(HumanBodyBones.Hips);
            spine=animator.GetBoneTransform(HumanBodyBones.Spine);
            legs=new[]{animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                animator.GetBoneTransform(HumanBodyBones.RightLowerLeg)};
            left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (left == null || right == null || head == null) return;
            float restHeight = 0f;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin != null && skin.sharedMesh != null && SetReferencePose(skin,left,right))
            {
                if(showroom && hips && System.Array.TrueForAll(legs,bone=>bone!=null))
                {
                    standingHips=Quaternion.Inverse(actor.rotation)*hips.rotation;
                    standingLegs=System.Array.ConvertAll(legs,bone=>bone.localRotation);
                    calibrated=true;
                }
                if (left.name == "LeftFoot")
                    restHeight = head.position.y - Mathf.Min(left.position.y,right.position.y);
                var snapshot = new Mesh();
                skin.BakeMesh(snapshot, false);
                var vertices = snapshot.vertices;
                var leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                var rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
                leftSole = new Sole(left,right,skin.transform,vertices,actor,
                    leftToe != null ? leftToe : left.Find("mixamorig:LeftToeBase"));
                rightSole = new Sole(right,left,skin.transform,vertices,actor,
                    rightToe != null ? rightToe : right.Find("mixamorig:RightToeBase"));
                Object.Destroy(snapshot);
            }
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Scout | Menu");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            motions = new AnimationClipPlayable[clips.Length];
            for (int i=0; i<clips.Length; ++i)
            {
                if (clips[i].legacy) continue;
                motions[i] = AnimationClipPlayable.Create(graph, clips[i]);
                motions[i].SetApplyFootIK(false);
                graph.Connect(motions[i],0,mixer,i);
            }
            AnimationPlayableOutput.Create(graph,"Scout",animator).SetSourcePlayable(mixer);
            mixer.SetInputWeight(idle,1f);
            graph.Play();
            graph.Evaluate(0f);
            float body = restHeight > .01f ? restHeight :
                head.position.y - Mathf.Min(left.position.y,right.position.y);
            if (body > .01f)
            {
                actor.localScale *= 1.47f/body;
            }
            Place(floor);
        }

        int Index(string key)
        {
            for (int i=0; i<clips.Length; i++)
                if (!clips[i].legacy && (clips[i].name == key || clips[i].name.EndsWith("|"+key))) return i;
            return -1;
        }

        internal void StandOn(Vector3 point, Quaternion facing)
        {
            onRoof = true;
            actor.rotation = facing;
            floor = point;
        }

        internal void Place(Vector3 point)
        {
            floor = point;
            if (!Ready) return;
            if (!showroom)
            {
                var feet = (left.position + right.position)*.5f;
                feet.y = Mathf.Min(left.position.y,right.position.y);
                placement.position += floor + Vector3.up*.13f - feet;
                return;
            }
            float movement = Busy ? blend : 0f;
            leftSole.Stabilize(left, actor.rotation, movement);
            rightSole.Stabilize(right, actor.rotation, movement);
            var a = leftSole.Contact(left);
            var b = rightSole.Contact(right);
            var support = (a+b)*.5f;
            support.y = Mathf.Min(a.y,b.y);
            var ankles = (left.position + right.position) * .5f;
            ankles.y = Mathf.Min(left.position.y,right.position.y);
            if ((support - ankles).sqrMagnitude > .35f * .35f)
                support = ankles - Vector3.up * .1f;
            placement.position += floor - support;
        }

        internal void AttachBag(Transform grip)
        {
            bag = grip;
            bag.gameObject.SetActive(false);
        }

        internal void Play(string key, float limit = 0f)
        {
            if (!Ready) return;
            int next = Index(key);
            if (next < 0 || next == idle) return;
            if (Busy) mixer.SetInputWeight(action,0f);
            action = next;
            elapsed = 0f;
            duration = clips[next].length;
            if (limit > 0) duration = Mathf.Min(duration,limit);
            motions[next].SetTime(0);
            mixer.SetInputWeight(idle,1f);
            released = false;
            if (bag != null) bag.gameObject.SetActive(key == Toss && hand != null);
        }

        internal void Tick(float dt)
        {
            if (!Ready || !actor.gameObject.activeInHierarchy) return;
            idleTime = Mathf.Repeat(idleTime + dt, Mathf.Max(.01f,clips[idle].length));
            motions[idle].SetTime(idleTime);
            if (Busy)
            {
                elapsed += dt;
                blend = Mathf.SmoothStep(0,1,Mathf.Min(elapsed,duration-elapsed)/.22f);
                mixer.SetInputWeight(idle,1f-blend);
                mixer.SetInputWeight(action,blend);
                motions[action].SetTime(Mathf.Min(duration,elapsed));
                if (elapsed >= duration)
                {
                    action = -1;
                    if (bag != null) bag.gameObject.SetActive(false);
                }
            }
            var facing=actor.rotation;
            graph.Evaluate(0f);
            if(showroom)
            {
                SettleIdle();
                if(onRoof) actor.rotation=facing;
            }
            Place(floor);
            if (Busy && bag != null && bag.gameObject.activeSelf) TossBag(elapsed/duration);
        }

        void TossBag(float phase)
        {
            // Hold by the knot. In flight use the sampled catch pose as the end of a parabola.
            const float launch = .33f, receive = .65f;
            float t = Mathf.InverseLerp(launch,receive,phase);
            Vector3 grip = hand.position;
            if (t > 0 && !released)
            {
                release = grip;
                motions[action].SetTime(duration*receive);
                graph.Evaluate(0f);
                Place(floor);
                catchPoint = hand.position;
                motions[action].SetTime(elapsed);
                graph.Evaluate(0f);
                Place(floor);
                released = true;
            }
            bag.position = t > 0 && t < 1
                ? Vector3.Lerp(release,catchPoint,t) + Vector3.up*(4f*t*(1f-t)*1.03f)
                : grip;
            bag.rotation = Quaternion.Euler(0,180,Mathf.Sin(t*Mathf.PI*2)*19f);
            bag.localScale = Vector3.one*blend;
        }

        internal void Dispose()
        {
            if (Ready) graph.Destroy();
        }
    }

    // Compact transparent portrait beside the score. Only allocated for a new best.
    internal sealed class RecordDancer
    {
        readonly GameObject room;
        readonly RenderTexture frame;
        readonly Camera camera;
        readonly MenuPerformer dancer;
        readonly RawImage image;

        internal RecordDancer(RawImage target, GameObject prefab)
        {
            image = target;
            room = new GameObject("Record | Stage");
            room.transform.position = Vector3.down*460;
            var actor = Object.Instantiate(prefab,room.transform,false);
            Gameplay.Player.RunnerLooks.Style(actor, Gameplay.Player.RunnerLooks.Selected);
            actor.transform.localRotation = Quaternion.Euler(0,165,0);
            foreach (var t in actor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 29;
            dancer = new MenuPerformer(actor);
            if (!dancer.Ready) return;
            dancer.Place(room.transform.position);
            frame = new RenderTexture(224,256,16,RenderTextureFormat.ARGB32);
            var view = new GameObject("Record portrait");
            view.transform.SetParent(room.transform,false);
            view.transform.localPosition = new Vector3(0,1,-5);
            camera = view.AddComponent<Camera>();
            camera.targetTexture = frame;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 1<<29;
            camera.farClipPlane = 10;
            camera.orthographic = true;
            camera.orthographicSize = 1.38f;
            camera.allowHDR = camera.allowMSAA = false;
            var light = view.AddComponent<Light>();
            light.type = LightType.Point;
            light.cullingMask = 1<<29;
            light.range = 9;
            light.intensity = 23;
            image.texture = frame;
            image.enabled = true;
            dancer.Play(MenuPerformer.Dance);
        }

        internal void Tick(float dt, bool visible)
        {
            if (camera == null) return;
            if (camera.enabled != visible) camera.enabled = visible;
            if (visible) dancer.Tick(dt);
        }
        internal void Dispose()
        {
            dancer.Dispose();
            if (image != null) { image.enabled = false; image.texture = null; }
            if (room) room.SetActive(false);
            if (camera != null) camera.targetTexture = null;
            if (frame != null) { frame.Release(); Object.Destroy(frame); }
            Object.Destroy(room);
        }
    }
}
