using System;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Gameplay.Player;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HijackHighway.Core.Input
{
    /// <summary>
    /// Production-ready cross-platform input service supporting Unity New Input System and Legacy Input.
    /// Features:
    /// - Fixed mobile touchscreen release detection (wasReleasedThisFrame)
    /// - Resolution-independent drag steering (normalized by Screen.width)
    /// - UI Raycast filtering so tapping HUD/Pause buttons never triggers accidental jumps
    /// - Gameplay input gating for Menu/Pause/Shop states
    /// </summary>
    public class MobileInputService : MonoBehaviour, IInputService
    {
        public event Action<float> OnSteerInput;
        public event Action OnTouchStarted;
        public event Action OnJumpRequested;
        public event Action<BaseVehicle> OnVehicleClicked;

        [Header("Sensitivity Settings")]
        [Tooltip("Full-screen swipe multiplier. Resolution-independent across 720p/1080p/1440p.")]
        [SerializeField] private float screenWidthDragMultiplier = 1.15f;
        [SerializeField] private float keyboardSteerSpeed = 1.35f;

        public bool IsHoldingTouch { get; private set; }
        private bool inputEnabled = true;
        private int reenabledFrame = -1;
        public bool IsInputEnabled
        {
            get => inputEnabled;
            set
            {
                if (value && !inputEnabled) reenabledFrame = Time.frameCount;
                inputEnabled = value;
                if (!value) CancelGesture();
            }
        }
        public Vector2 TouchPosition { get; private set; }

        private const float TapDuration = 0.2f;
        // A finger still down this long after a landing is driving the new car, not finishing the catch tap.
        private const float DriveHold = 0.45f;
        private PlayerController player;
        private Vector2 previousTouchPosition, pressPosition;
        private float pressTime;
        private bool dragged, beganRiding;
        private BaseVehicle pressedRide, target;
        private int rideVersion, targetVersion;
        private BaseVehicle landedRide;
        private float landedAt;
        private Vector2 landedTouch;
        private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>(8);
        private readonly RaycastHit[] vehicleHitBuffer = new RaycastHit[8];

        private void Awake()
        {
            ServiceLocator.Register<IInputService>(this);
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister<IInputService>();
        }

        private void OnDisable() => CancelGesture();

        private bool waitForAllTouchesUp;

        private void CancelGesture()
        {
            IsHoldingTouch = false;
            turnGesture = false;
            releasedInImpact = false;
            pressedRide = target = landedRide = null;
        }

        // The finger that caught a car, or swiped through a police turn, often stays down and steers on.
        // Once it does, lifting it jumps, like any other hold on that car.
        private void AdoptNewRide(Vector2 screenPos)
        {
            if (player == null || IsTurning || player.CurrentState != player.RidingState ||
                (!turnGesture && beganRiding && StillRiding(pressedRide, rideVersion))) { landedRide = null; return; }
            var car = player.CurrentVehicle;
            if (car == null) return;
            if (car != landedRide)
            {
                landedRide = car;
                landedAt = Time.unscaledTime;
                landedTouch = screenPos;
                return;
            }
            float radius = TapRadius;
            // Right after a turn the finger still moves from the swipe, so only the time counts there.
            if (Time.unscaledTime - landedAt < DriveHold &&
                (turnGesture || (screenPos - landedTouch).sqrMagnitude <= radius * radius)) return;
            turnGesture = false;
            beganRiding = dragged = true;
            pressedRide = car;
            rideVersion = car.SpawnVersion;
            target = landedRide = null;
        }

        private bool StillRiding(BaseVehicle car, int version) =>
            player != null && player.CurrentState == player.RidingState &&
            car != null && car == player.CurrentVehicle && car.SpawnVersion == version && car.IsOperational;

        private void Update()
        {
            // A Resume/Skip click must not also start a jump in this frame.
            // The instant freeze of a hard hit is not a pause: the finger keeps driving through it.
            if (!IsInputEnabled || Time.frameCount == reenabledFrame || (Time.timeScale <= 0f && !ImpactFrozen))
            {
                CancelGesture();
                return;
            }
            if (releasedInImpact && !ImpactFrozen)
            {
                releasedInImpact = false;
                pressTime += Time.unscaledTime - releaseTime;
                OnTouchEnded(TouchPosition);
            }

            ProcessInput();
        }

        // A finger lifted during that freeze is answered as soon as time moves again.
        private bool releasedInImpact;
        private float releaseTime;
        private static bool ImpactFrozen => Time.timeScale <= 0f &&
            GameSessionManager.Instance != null && GameSessionManager.Instance.IsImpactFrozen;

        private void ProcessInput()
        {
#if ENABLE_INPUT_SYSTEM
            ProcessNewInputSystem();
#else
            ProcessLegacyInputSystem();
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private void ProcessNewInputSystem()
        {
            var keyboard = Keyboard.current;
            var touch = Touchscreen.current;
            var mouse = Mouse.current;

            // 1. Keyboard Controls (A/D or Arrows to Steer, Space to Jump)
            if (keyboard != null)
            {
                float keyDelta = 0f;
                if (IsTurning && (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame))
                    OnSteerInput?.Invoke(-.1f);
                if (IsTurning && (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame))
                    OnSteerInput?.Invoke(.1f);
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) keyDelta -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) keyDelta += 1f;

                if (Mathf.Abs(keyDelta) > 0.01f)
                {
                    if(!IsTurning) OnSteerInput?.Invoke(keyDelta * Time.unscaledDeltaTime * keyboardSteerSpeed);
                }

                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    OnJumpRequested?.Invoke();
                }

            }

            // 2. Primary Mobile Touchscreen (Checked BEFORE mouse; handles press, hold, AND release!)
            bool handledByTouch = false;
            if (touch != null)
            {
                // primaryTouch can outlive the first finger. Never treat a handoff as a tap.
                int down = 0;
                bool canceled = false;
                foreach (var finger in touch.touches)
                {
                    if (finger.press.isPressed) down++;
                    if (finger.press.wasReleasedThisFrame &&
                        finger.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
                        canceled = true;
                }
                var primary = touch.primaryTouch;
                if (waitForAllTouchesUp || down > 1 || canceled)
                {
                    waitForAllTouchesUp = down > 0;
                    CancelGesture();
                    return;
                }
                bool pressed = primary.press.wasPressedThisFrame;
                bool held = primary.press.isPressed;
                bool released = primary.press.wasReleasedThisFrame;

                if (pressed || held || released)
                {
                    handledByTouch = true;
                    Vector2 touchPos = primary.position.ReadValue();

                    if (pressed)
                    {
                        OnTouchBegan(touchPos);
                    }
                    else if (held)
                    {
                        OnTouchMoved(touchPos);
                    }

                    if (released)
                    {
                        if (primary.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
                            CancelGesture();
                        else OnTouchEnded(touchPos);
                    }
                }
            }

            // 3. Mouse Drag & Click (Editor / Desktop testing)
            if (!handledByTouch && mouse != null)
            {
                Vector2 mousePos = mouse.position.ReadValue();

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    OnTouchBegan(mousePos);
                }
                else if (mouse.leftButton.isPressed)
                {
                    OnTouchMoved(mousePos);
                }

                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    OnTouchEnded(mousePos);
                }
            }
        }
#endif

        private void ProcessLegacyInputSystem()
        {
            float keyDelta = 0f;
            if (IsTurning && (UnityEngine.Input.GetKeyDown(KeyCode.A) || UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow)))
                OnSteerInput?.Invoke(-.1f);
            if (IsTurning && (UnityEngine.Input.GetKeyDown(KeyCode.D) || UnityEngine.Input.GetKeyDown(KeyCode.RightArrow)))
                OnSteerInput?.Invoke(.1f);
            if (UnityEngine.Input.GetKey(KeyCode.A) || UnityEngine.Input.GetKey(KeyCode.LeftArrow)) keyDelta -= 1f;
            if (UnityEngine.Input.GetKey(KeyCode.D) || UnityEngine.Input.GetKey(KeyCode.RightArrow)) keyDelta += 1f;

            if (Mathf.Abs(keyDelta) > 0.01f)
            {
                if(!IsTurning) OnSteerInput?.Invoke(keyDelta * Time.unscaledDeltaTime * keyboardSteerSpeed);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Space))
            {
                OnJumpRequested?.Invoke();
            }

            if (waitForAllTouchesUp || UnityEngine.Input.touchCount > 1)
            {
                waitForAllTouchesUp = UnityEngine.Input.touchCount > 0;
                CancelGesture();
                return;
            }
            if (UnityEngine.Input.touchCount > 0)
            {
                UnityEngine.Touch t = UnityEngine.Input.GetTouch(0);
                if (t.phase == UnityEngine.TouchPhase.Began) OnTouchBegan(t.position);
                else if (t.phase == UnityEngine.TouchPhase.Moved || t.phase == UnityEngine.TouchPhase.Stationary) OnTouchMoved(t.position);
                else if (t.phase == UnityEngine.TouchPhase.Canceled) CancelGesture();
                else if (t.phase == UnityEngine.TouchPhase.Ended) OnTouchEnded(t.position);
                return;
            }

            if (UnityEngine.Input.GetMouseButtonDown(0))
            {
                OnTouchBegan(UnityEngine.Input.mousePosition);
            }
            else if (UnityEngine.Input.GetMouseButton(0))
            {
                OnTouchMoved(UnityEngine.Input.mousePosition);
            }
            else if (UnityEngine.Input.GetMouseButtonUp(0))
            {
                OnTouchEnded(UnityEngine.Input.mousePosition);
            }
        }

        private bool turnGesture;
        private static bool IsTurning =>
            HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.TurnInputActive == true;

        private void OnTouchBegan(Vector2 screenPos)
        {
            if (IsPointerOverInteractiveUI(screenPos))
            {
                CancelGesture();
                return;
            }

            if (player == null) player = FindFirstObjectByType<PlayerController>();
            IsHoldingTouch = true;
            TouchPosition = previousTouchPosition = pressPosition = screenPos;
            pressTime = Time.unscaledTime;
            dragged = releasedInImpact = false;
            turnGesture = IsTurning;
            beganRiding = player != null && player.CurrentState == player.RidingState;
            pressedRide = beganRiding ? player.CurrentVehicle : null;
            rideVersion = pressedRide != null ? pressedRide.SpawnVersion : 0;
            target = landedRide = null;
            if (turnGesture) return;

            // Snapshot the car under the finger before it moves. Only a tap can select it.
            if (pressedRide != null)
            {
                target = VehicleAt(screenPos);
                if (target != null) targetVersion = target.SpawnVersion;
            }
            OnTouchStarted?.Invoke();
        }

        private static float TapRadius => Mathf.Max(10f, Screen.width * 0.02f);

        private bool OutsideTapRadius(Vector2 position)
        {
            float radius = TapRadius;
            return (position - pressPosition).sqrMagnitude > radius * radius;
        }

        private void OnTouchMoved(Vector2 screenPos)
        {
            if (!IsHoldingTouch || releasedInImpact) return;

            TouchPosition = screenPos;
            dragged |= OutsideTapRadius(screenPos);
            turnGesture |= IsTurning;
            if (ImpactFrozen) return;                       // the drag made meanwhile counts when time moves again
            AdoptNewRide(screenPos);
            float safeScreenWidth = Mathf.Max(Screen.width, 360f);
            float normalizedDeltaX = ((screenPos.x - previousTouchPosition.x) / safeScreenWidth) * screenWidthDragMultiplier;
            previousTouchPosition = screenPos;

            if (Mathf.Abs(normalizedDeltaX) > 0.0001f)
            {
                OnSteerInput?.Invoke(normalizedDeltaX);
            }
        }

        private void OnTouchEnded(Vector2 endPosition)
        {
            if (!IsHoldingTouch) return;
            if (ImpactFrozen)
            {
                if (!releasedInImpact) releaseTime = Time.unscaledTime;
                releasedInImpact = true;
                TouchPosition = endPosition;
                return;
            }
            // Fast flicks may deliver their last movement only on the release frame.
            if(IsTurning) OnTouchMoved(endPosition);
            IsHoldingTouch = false;
            TouchPosition = endPosition;
            if (turnGesture || IsTurning)
            {
                return;
            }

            // A catch on press may already have landed. The release of that tap never jumps off the new ride
            // (AdoptNewRide takes over once the same finger drives it).
            if (!beganRiding)
            {
                if (player != null && player.CurrentState == player.JumpingState)
                    OnJumpRequested?.Invoke();
                return;
            }
            if (!StillRiding(pressedRide, rideVersion)) return;
            bool tap = !dragged && !OutsideTapRadius(endPosition) && Time.unscaledTime - pressTime <= TapDuration;
            if (tap && target != null && target.SpawnVersion == targetVersion && target.CanBeHijacked)
            {
                OnVehicleClicked?.Invoke(target);
                if (!StillRiding(pressedRide, rideVersion)) return;
            }
            OnJumpRequested?.Invoke();
        }

        /// <summary>
        /// Checks whether the screen tap hit an interactive UI Selectable (Button, Toggle, Slider)
        /// so HUD controls don't trigger accidental jumps.
        /// </summary>
        private bool IsPointerOverInteractiveUI(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;

            var eventData = new PointerEventData(EventSystem.current)
            {
                position = screenPos
            };

            uiRaycastResults.Clear();
            EventSystem.current.RaycastAll(eventData, uiRaycastResults);

            for (int i = 0; i < uiRaycastResults.Count; i++)
            {
                var go = uiRaycastResults[i].gameObject;
                if (go != null && go.GetComponentInParent<UnityEngine.UI.Selectable>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Non-allocating raycast from camera to check if the tap was directly on a vehicle.
        /// </summary>
        private BaseVehicle VehicleAt(Vector2 screenPos)
        {
            Camera cam = Camera.main;
            if (cam == null) return null;

            Ray ray = cam.ScreenPointToRay(screenPos);
            BaseVehicle nearest = null;
            float distance = float.PositiveInfinity;
            int hitCount = Physics.RaycastNonAlloc(ray, vehicleHitBuffer, 150f);

            for (int i = 0; i < hitCount; i++)
            {
                var col = vehicleHitBuffer[i].collider;
                if (col == null) continue;

                var vehicle = col.GetComponentInParent<BaseVehicle>();
                if (vehicle != null && vehicle != pressedRide && vehicle.CanBeHijacked &&
                    vehicleHitBuffer[i].distance < distance)
                {
                    nearest = vehicle;
                    distance = vehicleHitBuffer[i].distance;
                }
            }
            return nearest;
        }
    }
}
