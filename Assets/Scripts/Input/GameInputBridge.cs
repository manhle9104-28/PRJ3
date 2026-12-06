using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PRJ3.Input
{
    /// <summary>
    /// Unified input bridge combining Unity New Input System (PC keyboard/mouse),
    /// mobile virtual HUD controls, and scripted override inputs for automated testing.
    /// Never uses legacy UnityEngine.Input.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameInputBridge : MonoBehaviour
    {
        private static GameInputBridge _instance;
        private static bool _isQuitting;

        public static GameInputBridge Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<GameInputBridge>();
                    if (_instance == null)
                    {
                        var go = new GameObject("GameInputBridge");
                        _instance = go.AddComponent<GameInputBridge>();
                    }
                }

                return _instance;
            }
        }

        [Header("Look Scaling")]
        [SerializeField] private float mouseLookMultiplier = 1.0f;
        [SerializeField] private float touchLookMultiplier = 1.25f;

        // Public frame-sampled input state
        public Vector2 MoveInput { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool SprintHeld { get; private set; }
        public float ThrottleInput { get; private set; }
        public float BrakeInput { get; private set; }
        public float SteerInput { get; private set; }

        private bool _isUiOverlayBlockingGameplay;

        /// <summary>
        /// When true (Laptop OS, Client Meeting modal, or Month-End screen open),
        /// all player locomotion, camera look, scooter controls, and world interact inputs zero out
        /// and the PC cursor unlocks cleanly.
        /// </summary>
        public bool IsUiOverlayBlockingGameplay
        {
            get => _isUiOverlayBlockingGameplay;
            set
            {
                _isUiOverlayBlockingGameplay = value;
                if (value)
                {
                    UnlockCursorForUi();
                    ClearAllGameplayInputs();
                }
            }
        }

        // Virtual mobile HUD state
        private Vector2 _virtualMove;
        private Vector2 _touchLookAccumulator;
        private bool _virtualGasHeld;
        private bool _virtualBrakeHeld;
        private bool _virtualSprintHeld;
        private bool _virtualInteractQueued;
        private bool _keyboardInteractQueued;
        private bool _keyboardJumpQueued;
        private bool _virtualJumpQueued;
        private bool _scriptedJumpQueued;

        // Scripted test override state
        private bool _scriptedOverrideActive;
        private Vector2 _scriptedMove;
        private float _scriptedThrottle;
        private float _scriptedBrake;
        private float _scriptedSteer;
        private bool _scriptedSprint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        private void Awake()
        {
            _isQuitting = false;
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (_isUiOverlayBlockingGameplay)
            {
                UnlockCursorForUi();
                ClearAllGameplayInputs();
                return;
            }

            bool typingInUi = IsTypingInInputField();
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            // PC cursor lock toggle on Tab (or Escape to release)
            if (!typingInUi && kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame)
                {
                    bool lockCursor = Cursor.lockState != CursorLockMode.Locked;
                    Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
                    Cursor.visible = !lockCursor;
                }
                else if (kb.escapeKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }

                if (kb.eKey.wasPressedThisFrame)
                {
                    _keyboardInteractQueued = true;
                }

                if (kb.spaceKey.wasPressedThisFrame)
                {
                    _keyboardJumpQueued = true;
                }
            }

            if (_scriptedOverrideActive)
            {
                MoveInput = Vector2.ClampMagnitude(_scriptedMove, 1f);
                ThrottleInput = Mathf.Clamp01(_scriptedThrottle);
                BrakeInput = Mathf.Clamp01(_scriptedBrake);
                SteerInput = Mathf.Clamp(_scriptedSteer, -1f, 1f);
                SprintHeld = _scriptedSprint;
                LookDelta = _touchLookAccumulator * touchLookMultiplier;
                return;
            }

            // Keyboard axes (suppressed while typing in a UI InputField)
            float kbX = 0f;
            float kbY = 0f;
            bool kbSprint = false;
            bool kbGas = false;
            bool kbBrake = false;

            if (!typingInUi && kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbX -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbX += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbY += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbY -= 1f;

                kbSprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                kbGas = kb.wKey.isPressed || kb.upArrowKey.isPressed;
                kbBrake = kb.sKey.isPressed || kb.downArrowKey.isPressed || kb.spaceKey.isPressed;
            }

            // Combine keyboard + virtual joystick
            Vector2 combinedMove = new Vector2(kbX + _virtualMove.x, kbY + _virtualMove.y);
            MoveInput = Vector2.ClampMagnitude(combinedMove, 1f);

            SprintHeld = _virtualSprintHeld || kbSprint;

            // Scooter driving controls
            float throttle = 0f;
            if (_virtualGasHeld || kbGas)
            {
                throttle = 1f;
            }
            else if (_virtualMove.y > 0.1f)
            {
                throttle = Mathf.Clamp01(_virtualMove.y);
            }
            ThrottleInput = throttle;

            float brake = 0f;
            if (_virtualBrakeHeld || kbBrake)
            {
                brake = 1f;
            }
            else if (_virtualMove.y < -0.25f)
            {
                brake = Mathf.InverseLerp(-0.25f, -1f, _virtualMove.y);
            }
            BrakeInput = brake;

            SteerInput = Mathf.Clamp(kbX + _virtualMove.x, -1f, 1f);

            // Look delta: Right-mouse-drag or cursor-locked mouse + mobile touch look pad
            Vector2 look = _touchLookAccumulator * touchLookMultiplier;
            if (mouse != null && (mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked))
            {
                look += mouse.delta.ReadValue() * mouseLookMultiplier;
            }

            LookDelta = look;
        }

        private void LateUpdate()
        {
            _touchLookAccumulator = Vector2.zero;
            _keyboardInteractQueued = false;
            _keyboardJumpQueued = false;
        }

        public bool ConsumeInteractPressed()
        {
            if (_isUiOverlayBlockingGameplay)
            {
                _virtualInteractQueued = false;
                _keyboardInteractQueued = false;
                return false;
            }

            if (_virtualInteractQueued || _keyboardInteractQueued)
            {
                _virtualInteractQueued = false;
                _keyboardInteractQueued = false;
                return true;
            }

            return false;
        }

        public bool ConsumeJumpPressed()
        {
            if (_isUiOverlayBlockingGameplay)
            {
                _keyboardJumpQueued = false;
                _virtualJumpQueued = false;
                _scriptedJumpQueued = false;
                return false;
            }

            if (_keyboardJumpQueued || _virtualJumpQueued || _scriptedJumpQueued)
            {
                _keyboardJumpQueued = false;
                _virtualJumpQueued = false;
                _scriptedJumpQueued = false;
                return true;
            }

            return false;
        }

        private static void UnlockCursorForUi()
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void ClearAllGameplayInputs()
        {
            MoveInput = Vector2.zero;
            LookDelta = Vector2.zero;
            SprintHeld = false;
            ThrottleInput = 0f;
            BrakeInput = 0f;
            SteerInput = 0f;
            _touchLookAccumulator = Vector2.zero;
            _keyboardInteractQueued = false;
            _virtualInteractQueued = false;
            _keyboardJumpQueued = false;
            _virtualJumpQueued = false;
            _scriptedJumpQueued = false;
        }

        public void SetVirtualMove(Vector2 value)
        {
            _virtualMove = Vector2.ClampMagnitude(value, 1f);
        }

        public void AddTouchLookDelta(Vector2 delta)
        {
            _touchLookAccumulator += delta;
        }

        public void SetVirtualGas(bool held)
        {
            _virtualGasHeld = held;
        }

        public void SetVirtualBrake(bool held)
        {
            _virtualBrakeHeld = held;
        }

        public void SetVirtualSprint(bool held)
        {
            _virtualSprintHeld = held;
        }

        public void TriggerVirtualInteract()
        {
            _virtualInteractQueued = true;
        }

        public void QueueVirtualJump()
        {
            _virtualJumpQueued = true;
        }

        public void TriggerScriptedJump()
        {
            _scriptedJumpQueued = true;
        }

        public void SetScriptedInput(Vector2 move, float throttle, float brake, float steer, bool sprint)
        {
            _scriptedOverrideActive = true;
            _scriptedMove = move;
            _scriptedThrottle = throttle;
            _scriptedBrake = brake;
            _scriptedSteer = steer;
            _scriptedSprint = sprint;
        }

        public void ClearScriptedInput()
        {
            _scriptedOverrideActive = false;
            _scriptedMove = Vector2.zero;
            _scriptedThrottle = 0f;
            _scriptedBrake = 0f;
            _scriptedSteer = 0f;
            _scriptedSprint = false;
            _scriptedJumpQueued = false;
        }

        private static bool IsTypingInInputField()
        {
            EventSystem current = EventSystem.current;
            if (current == null || current.currentSelectedGameObject == null)
            {
                return false;
            }

            return current.currentSelectedGameObject.GetComponent<InputField>() != null;
        }
    }
}
