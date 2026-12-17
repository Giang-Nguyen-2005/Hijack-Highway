using System;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // A single live jump owns the stunt. Pooled cars invalidate it on reuse.
    internal sealed class ExitCrash
    {
        internal static event Action<BaseVehicle,Vector3,bool> Blast;
        private readonly TrafficSpawner traffic;
        private readonly PlayerController player;
        private BaseVehicle source;
        private int generation, chain, chainLimit;
        private float elapsed, delay;
        private bool perfect, landed, paid, pending;
        private Vector3 centre;
        private Bounds previous;

        internal ExitCrash(TrafficSpawner owner, PlayerController controller)
        {
            traffic=owner;
            player=controller;
            PlayerController.OnPlayerJumpedGlobal+=Launch;
            PlayerController.OnCatchLanded+=Landed;
        }

        internal void Dispose()
        {
            PlayerController.OnPlayerJumpedGlobal-=Launch;
            PlayerController.OnCatchLanded-=Landed;
        }

        private void Launch()
        {
            if(player==null) return;
            chain=0;
            pending=landed=perfect=paid=false;
            elapsed=0;
            source=player.CurrentVehicle;
            if(source==null) return;
            generation=source.SpawnVersion;
            chainLimit = player.RidingState.Skill.HeavyExit ? 4 : 2;
            previous=source.GetApproximateWorldBounds();
        }

        private void Landed(CatchFeedback feedback)
        {
            landed=true;
            Award();
        }

        private void Award()
        {
            if(!landed || !perfect || paid || ScoreManager.Instance==null) return;
            paid=true;
            ScoreManager.Instance.RewardCloseEscape();
        }

        private bool Protected(BaseVehicle v)
        {
            return v==player.CurrentVehicle || v.IsPlayerHijacked ||
                (player.CurrentState==player.JumpingState && v==player.JumpingState.CurrentCatchCandidate);
        }

        internal void Tick()
        {
            if(player==null || Time.deltaTime<=0 || GameSessionManager.Instance==null) return;
            if(GameSessionManager.Instance.CurrentState!=SessionState.Playing ||
                (player.CurrentState!=player.RidingState && player.CurrentState!=player.JumpingState) ||
                HighwayActionDirector.Instance?.TurnInputActive==true)
            {
                source=null;
                pending=false;
                return;
            }
            if(pending)
            {
                delay-=Time.deltaTime;
                if(delay<=0) Spread();
                return;
            }
            if(source==null) return;
            elapsed+=Time.deltaTime;
            if(elapsed>.9f || !source.isActiveAndEnabled || source.SpawnVersion!=generation ||
                source.IsPlayerHijacked || !source.IsOperational)
            {
                source=null;
                return;
            }
            var now=source.GetApproximateWorldBounds();
            Bounds sweep=now;
            sweep.Encapsulate(previous);
            var cars=traffic.Vehicles;
            BaseVehicle hit=null;
            float nearest=float.MaxValue;
            for(int i=0;i<cars.Count;i++)
            {
                var other=cars[i];
                if(other==null || other==source || !other.IsOperational || !other.isActiveAndEnabled ||
                    other.IsPlayerHijacked) continue;
                var b=other.GetApproximateWorldBounds();
                if(b.center.z<previous.center.z || !sweep.Intersects(b) ||
                    Mathf.Abs(b.center.x-now.center.x)>.82f*(now.extents.x+b.extents.x)) continue;
                if(b.min.z<nearest) { nearest=b.min.z; hit=other; }
            }
            previous=now;
            if(hit==null) return;
            centre=now.center+Vector3.forward*now.extents.z*.68f;
            perfect=elapsed<=.32f;
            Award();
            Blast?.Invoke(source,centre,true);
            var otherBounds = hit.GetApproximateWorldBounds();
            bool glancing = Mathf.Abs(now.center.x - otherBounds.center.x) >
                .43f * (now.extents.x + otherBounds.extents.x);
            source.SmashOnExit(centre+Vector3.right*(now.center.x<hit.transform.position.x ? 1 : -1), glancing);
            source=null;
            if(!Protected(hit) && !LastLanding(hit)) hit.SmashAway(centre);
            pending=true;
            delay=.11f;
        }

        private bool LastLanding(BaseVehicle victim)
        {
            if(!victim.CanBeHijacked || player.CurrentState!=player.JumpingState) return false;
            var cars=traffic.Vehicles;
            for(int i=0;i<cars.Count;i++)
            {
                var v=cars[i];
                if(v==null || v==victim || v==player.CurrentVehicle || !v.isActiveAndEnabled || !v.CanBeHijacked) continue;
                Vector3 d=v.transform.position-player.transform.position;
                if(d.z>0 && d.z<24 && Mathf.Abs(d.x)<3.8f) return false;
            }
            return true;
        }

        // Find the next link at detonation time so a despawned object can never be hit later.
        private void Spread()
        {
            pending=false;
            var cars=traffic.Vehicles;
            BaseVehicle next=null;
            float best=5.2f*5.2f;
            for(int i=0;i<cars.Count;i++)
            {
                var v=cars[i];
                if(v==null || !v.isActiveAndEnabled || !v.IsOperational || Protected(v)) continue;
                float distance=(v.transform.position-centre).sqrMagnitude;
                if(distance>=best || LastLanding(v)) continue;
                if(player.CurrentState==player.JumpingState &&
                    (v.transform.position-player.JumpingState.LandingRingCenter).sqrMagnitude<36) continue;
                best=distance;
                next=v;
            }
            if(next==null) return;
            var origin=centre;
            centre=next.GetApproximateWorldBounds().center;
            Blast?.Invoke(next,centre,false);
            next.SmashAway(origin);
            pending=++chain<chainLimit;
            delay=.13f;
        }
    }
}