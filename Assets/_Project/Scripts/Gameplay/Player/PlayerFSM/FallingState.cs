using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    /// <summary>
    /// Player state when missing a jump and falling down to the highway surface.
    /// Handles gravity descent before triggering DeadState.
    /// </summary>
    public class FallingState : PlayerBaseState
    {
        private float fallTimer;
        private bool immediateEndRequested;
        private const float FALL_DURATION = .94f;

        public FallingState(PlayerController controller) : base(controller) { }

        public void RequestImmediateEnd()
        {
            immediateEndRequested = true;
        }

        public override void Enter()
        {
            fallTimer = 0.0f;
            immediateEndRequested = false;
            var session=HijackHighway.Core.GameSessionManager.Instance;
            if(session!=null) session.BeginImpact(.38f,.36f);
        }

        public override void Update()
        {
            fallTimer += Time.deltaTime;

            // Apply downwards gravity movement
            var p=Controller.transform.position;
            p.y=Mathf.Max(.12f,p.y-9.81f*Time.deltaTime);
            Controller.transform.position=p;

            if (fallTimer >= FALL_DURATION || immediateEndRequested)
            {
                Controller.TransitionToState(Controller.DeadState);
            }
        }
    }
}
