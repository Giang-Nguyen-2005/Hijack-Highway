namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    /// <summary>
    /// Abstract base class for all states in the Player FSM.
    /// Follows the State Pattern for clean state transitions and encapsulation.
    /// </summary>
    public abstract class PlayerBaseState
    {
        protected readonly PlayerController Controller;

        protected PlayerBaseState(PlayerController controller)
        {
            Controller = controller;
        }

        public virtual void Enter() { }
        public virtual void Update() { }
        public virtual void FixedUpdate() { }
        public virtual void Exit() { }
    }
}
