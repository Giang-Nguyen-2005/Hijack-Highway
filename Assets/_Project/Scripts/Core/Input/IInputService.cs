using System;
using HijackHighway.Core;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Core.Input
{
    /// <summary>
    /// Contract for Input Service handling touch/drag steering, release-to-jump actions,
    /// and direct vehicle tap/click selection.
    /// Decouples Input handling for cross-platform support and testing.
    /// </summary>
    public interface IInputService : IService
    {
        event Action<float> OnSteerInput;                     // Horizontal steer input delta
        event Action OnTouchStarted;                          // Triggered on valid gameplay touch press
        event Action OnJumpRequested;                         // Triggered on touch release
        event Action<BaseVehicle> OnVehicleClicked;           // Triggered when directly tapping/clicking a target vehicle

        bool IsHoldingTouch { get; }
        bool IsInputEnabled { get; set; }
        Vector2 TouchPosition { get; }
    }
}
