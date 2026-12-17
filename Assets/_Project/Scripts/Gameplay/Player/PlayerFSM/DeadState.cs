using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    /// <summary>
    /// Player state when Game Over occurs.
    /// Emits events to trigger Game Over UI and sound effects.
    /// </summary>
    public class DeadState : PlayerBaseState
    {
        public DeadState(PlayerController controller) : base(controller) { }

        public override void Enter()
        {
            Debug.Log("[PlayerFSM] Player Dead. Game Over!");
            Controller.NotifyPlayerDied();
        }
    }
}
