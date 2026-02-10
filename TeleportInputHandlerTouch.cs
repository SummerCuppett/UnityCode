using UnityEngine;
using UnityEngine.XR;
using System.Collections;

[RequireComponent(typeof(AudioSource))]
public class TeleportInputHandlerTouch : MonoBehaviour
{
    public enum InputMode
    {
        LeftHandRightHand,    // Left hand aims, right hand teleports
        CapacitiveAimAndTeleport, // Capacitive touch for both functions
        ThumbstickTeleport    // Thumbstick for teleportation
    }

    public enum AimingController
    {
        LeftController,
        RightController,
        BothControllers,
        DominantHand
    }

    [Header("INPUT MODE SETTINGS")]
    [Tooltip("Input mode configuration")]
    [SerializeField] private InputMode currentInputMode = InputMode.LeftHandRightHand;

    [Tooltip("Which controller handles aiming")]
    [SerializeField] private AimingController aimingController = AimingController.DominantHand;

    [Tooltip("Dominant hand (used when aimingController is set to DominantHand)")]
    [SerializeField] private bool isRightHandDominant = true;

    [Header("BUTTON BINDINGS")]
    [Tooltip("Button for aim activation")]
    [SerializeField] private KeyCode aimButton = KeyCode.JoystickButton0; // Primary button

    [Tooltip("Button for teleport activation")]
    [SerializeField] private KeyCode teleportButton = KeyCode.JoystickButton1; // Secondary button

    [Tooltip("Button for fast teleport (bypasses aim)")]
    [SerializeField] private KeyCode fastTeleportButton = KeyCode.JoystickButton4; // Grip button

    [Tooltip("Threshold for capacitive touch detection")]
    [SerializeField] private float capacitiveThreshold = 0.1f;

    [Tooltip("Threshold for thumbstick teleport activation")]
    [SerializeField] private float thumbstickTeleportThreshold = 0.7f;

    [Header("TELEPORT SETTINGS")]
    [Tooltip("Time in seconds to hold button for fast teleport")]
    [SerializeField] private float fastTeleportHoldTime = 0.5f;

    [Tooltip("Cooldown between teleports")]
    [SerializeField] private float teleportCooldown = 0.3f;

    [Tooltip("Whether to require double-tap for teleport")]
    [SerializeField] private bool requireDoubleTap = false;

    [Tooltip("Time window for double-tap in seconds")]
    [SerializeField] private float doubleTapTime = 0.3f;

    [Header("FEEDBACK SETTINGS")]
    [Tooltip("Haptic feedback intensity")]
    [SerializeField] private float hapticIntensity = 0.5f;

    [Tooltip("Haptic feedback duration")]
    [SerializeField] private float hapticDuration = 0.1f;

    [Tooltip("Sound for aim activation")]
    [SerializeField] private AudioClip aimActivationSound;

    [Tooltip("Sound for teleport activation")]
    [SerializeField] private AudioClip teleportActivationSound;

    [Tooltip("Sound for teleport completion")]
    [SerializeField] private AudioClip teleportCompleteSound;

    [Header("REFERENCES")]
    [Tooltip("Teleport target handler")]
    [SerializeField] private TeleportTargetHandlerPhysical teleportHandler;

    [Tooltip("Audio source for feedback sounds")]
    [SerializeField] private AudioSource audioSource;

    [Header("CONTROLLER INPUT NAMES")]
    [Tooltip("Left controller horizontal axis")]
    [SerializeField] private string leftHorizontalAxis = "Horizontal";

    [Tooltip("Left controller vertical axis")]
    [SerializeField] private string leftVerticalAxis = "Vertical";

    [Tooltip("Right controller horizontal axis")]
    [SerializeField] private string rightHorizontalAxis = "Mouse X";

    [Tooltip("Right controller vertical axis")]
    [SerializeField] private string rightVerticalAxis = "Mouse Y";

    [Tooltip("Left trigger axis")]
    [SerializeField] private string leftTriggerAxis = "Fire1";

    [Tooltip("Right trigger axis")]
    [SerializeField] private string rightTriggerAxis = "Fire2";

    // State variables
    private bool isAiming = false;
    private bool canTeleport = true;
    private bool isFastTeleporting = false;
    private float fastTeleportTimer = 0f;
    private float cooldownTimer = 0f;
    private float lastTapTime = 0f;
    private int tapCount = 0;

    // Input devices
    private InputDevice leftHandDevice;
    private InputDevice rightHandDevice;

    // Last frame states for edge detection
    private bool wasLeftTriggerPressed = false;
    private bool wasRightTriggerPressed = false;
    private bool wasLeftButtonPressed = false;
    private bool wasRightButtonPressed = false;

    /// <summary>
    /// Initialize component references and setup
    /// </summary>
    void Start()
    {
        ValidateReferences();
        SetupInputDevices();

        Debug.Log($"Teleport Input Handler initialized with mode: {currentInputMode}");
    }

    /// <summary>
    /// Validate required references
    /// </summary>
    private void ValidateReferences()
    {
        if (teleportHandler == null)
        {
            teleportHandler = FindObjectOfType<TeleportTargetHandlerPhysical>();
            if (teleportHandler == null)
            {
                Debug.LogError("No TeleportTargetHandlerPhysical found in scene!");
                enabled = false;
                return;
            }
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 1.0f; // 3D sound
            }
        }
    }

    /// <summary>
    /// Setup input devices
    /// </summary>
    private void SetupInputDevices()
    {
        // Get input devices for left and right hands
        leftHandDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        rightHandDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        // If XR devices aren't available, we'll use keyboard/mouse as fallback
        if (!leftHandDevice.isValid || !rightHandDevice.isValid)
        {
            Debug.Log("XR devices not found. Using keyboard/mouse fallback.");
        }
    }

    /// <summary>
    /// Per-frame update for input handling
    /// </summary>
    void Update()
    {
        // Update timers
        UpdateTimers();

        // Handle input based on current mode
        switch (currentInputMode)
        {
            case InputMode.LeftHandRightHand:
                HandleLeftHandRightHandInput();
                break;

            case InputMode.CapacitiveAimAndTeleport:
                HandleCapacitiveInput();
                break;

            case InputMode.ThumbstickTeleport:
                HandleThumbstickInput();
                break;
        }

        // Handle fast teleport
        HandleFastTeleport();
    }

    /// <summary>
    /// Update all timers
    /// </summary>
    private void UpdateTimers()
    {
        // Update cooldown timer
        if (!canTeleport)
        {
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0)
            {
                canTeleport = true;
                cooldownTimer = 0;
            }
        }

        // Update fast teleport timer
        if (isFastTeleporting)
        {
            fastTeleportTimer -= Time.deltaTime;
            if (fastTeleportTimer <= 0)
            {
                isFastTeleporting = false;
                ExecuteFastTeleport();
            }
        }

        // Update double-tap timer
        if (tapCount > 0 && Time.time - lastTapTime > doubleTapTime)
        {
            tapCount = 0;
        }
    }

    /// <summary>
    /// Handle LeftHandRightHand input mode
    /// </summary>
    private void HandleLeftHandRightHandInput()
    {
        // Left hand aims (using button or trigger)
        bool leftTriggerPressed = CheckButtonPress(Hand.Left, aimButton) || GetTriggerValue(Hand.Left) > 0.5f;

        if (leftTriggerPressed && !wasLeftTriggerPressed && !isAiming)
        {
            StartAiming();
        }
        else if (!leftTriggerPressed && wasLeftTriggerPressed && isAiming)
        {
            StopAiming();
        }

        wasLeftTriggerPressed = leftTriggerPressed;

        // Right hand teleports
        if (canTeleport)
        {
            bool rightTriggerPressed = CheckButtonPress(Hand.Right, teleportButton) || GetTriggerValue(Hand.Right) > 0.5f;

            if (rightTriggerPressed && !wasRightTriggerPressed)
            {
                if (requireDoubleTap)
                {
                    HandleDoubleTapTeleport();
                }
                else
                {
                    ExecuteTeleport();
                }
            }

            wasRightTriggerPressed = rightTriggerPressed;
        }
    }

    /// <summary>
    /// Handle CapacitiveAimAndTeleport input mode
    /// </summary>
    private void HandleCapacitiveInput()
    {
        // Get trigger values (simulating capacitive touch)
        float leftTriggerValue = GetTriggerValue(Hand.Left);
        float rightTriggerValue = GetTriggerValue(Hand.Right);

        bool leftCapacitive = leftTriggerValue > capacitiveThreshold;
        bool rightCapacitive = rightTriggerValue > capacitiveThreshold;

        // Determine which controller is active
        Hand activeHand = GetActiveHandForCapacitive();

        if (activeHand != Hand.None)
        {
            float activeTriggerValue = activeHand == Hand.Left ? leftTriggerValue : rightTriggerValue;

            // Handle aim activation/deactivation
            if ((leftCapacitive || rightCapacitive) && !isAiming)
            {
                StartAiming();
            }
            else if (!leftCapacitive && !rightCapacitive && isAiming)
            {
                StopAiming();
            }

            // Check for teleport activation
            if (canTeleport && activeTriggerValue >= 0.8f) // Hard press to teleport
            {
                if (requireDoubleTap)
                {
                    HandleDoubleTapTeleport();
                }
                else
                {
                    ExecuteTeleport();
                }
            }
        }
    }

    /// <summary>
    /// Get the active hand for capacitive mode
    /// </summary>
    private Hand GetActiveHandForCapacitive()
    {
        float leftValue = GetTriggerValue(Hand.Left);
        float rightValue = GetTriggerValue(Hand.Right);

        switch (aimingController)
        {
            case AimingController.LeftController:
                return leftValue > capacitiveThreshold ? Hand.Left : Hand.None;

            case AimingController.RightController:
                return rightValue > capacitiveThreshold ? Hand.Right : Hand.None;

            case AimingController.DominantHand:
                Hand dominantHand = isRightHandDominant ? Hand.Right : Hand.Left;
                float dominantValue = isRightHandDominant ? rightValue : leftValue;
                return dominantValue > capacitiveThreshold ? dominantHand : Hand.None;

            case AimingController.BothControllers:
                // Return whichever hand has higher trigger value
                if (leftValue > capacitiveThreshold && rightValue > capacitiveThreshold)
                {
                    // Both touching - use dominant
                    return isRightHandDominant ? Hand.Right : Hand.Left;
                }
                else if (leftValue > capacitiveThreshold)
                {
                    return Hand.Left;
                }
                else if (rightValue > capacitiveThreshold)
                {
                    return Hand.Right;
                }
                return Hand.None;

            default:
                return Hand.None;
        }
    }

    /// <summary>
    /// Handle ThumbstickTeleport input mode
    /// </summary>
    private void HandleThumbstickInput()
    {
        Hand activeHand = GetActiveHandForThumbstick();

        if (activeHand != Hand.None && canTeleport)
        {
            Vector2 thumbstickValue = GetThumbstickValue(activeHand);

            // Check if thumbstick is pushed beyond threshold
            if (thumbstickValue.magnitude > thumbstickTeleportThreshold)
            {
                if (!isAiming)
                {
                    StartAiming();
                }

                // Teleport when thumbstick is released
                if (IsThumbstickReleased(activeHand))
                {
                    ExecuteTeleport();
                }
            }
            else if (isAiming)
            {
                StopAiming();
            }
        }
    }

    /// <summary>
    /// Get the active hand for thumbstick mode
    /// </summary>
    private Hand GetActiveHandForThumbstick()
    {
        Vector2 leftThumbstick = GetThumbstickValue(Hand.Left);
        Vector2 rightThumbstick = GetThumbstickValue(Hand.Right);

        switch (aimingController)
        {
            case AimingController.LeftController:
                return leftThumbstick.magnitude > thumbstickTeleportThreshold ? Hand.Left : Hand.None;

            case AimingController.RightController:
                return rightThumbstick.magnitude > thumbstickTeleportThreshold ? Hand.Right : Hand.None;

            case AimingController.DominantHand:
                Hand dominantHand = isRightHandDominant ? Hand.Right : Hand.Left;
                Vector2 dominantThumbstick = isRightHandDominant ? rightThumbstick : leftThumbstick;
                return dominantThumbstick.magnitude > thumbstickTeleportThreshold ? dominantHand : Hand.None;

            case AimingController.BothControllers:
                // Check both thumbsticks
                if (leftThumbstick.magnitude > rightThumbstick.magnitude && leftThumbstick.magnitude > 0.1f)
                {
                    return Hand.Left;
                }
                else if (rightThumbstick.magnitude > 0.1f)
                {
                    return Hand.Right;
                }
                return Hand.None;

            default:
                return Hand.None;
        }
    }

    /// <summary>
    /// Handle fast teleport input
    /// </summary>
    private void HandleFastTeleport()
    {
        if (canTeleport)
        {
            bool leftGripPressed = CheckButtonPress(Hand.Left, fastTeleportButton);
            bool rightGripPressed = CheckButtonPress(Hand.Right, fastTeleportButton);

            if ((leftGripPressed || rightGripPressed) && !isFastTeleporting)
            {
                StartFastTeleport();
            }
            else if (!leftGripPressed && !rightGripPressed && isFastTeleporting)
            {
                CancelFastTeleport();
            }
        }
    }

    /// <summary>
    /// Handle double-tap teleport
    /// </summary>
    private void HandleDoubleTapTeleport()
    {
        if (Time.time - lastTapTime < doubleTapTime)
        {
            tapCount++;
            if (tapCount >= 2)
            {
                ExecuteTeleport();
                tapCount = 0;
            }
        }
        else
        {
            tapCount = 1;
        }

        lastTapTime = Time.time;
    }

    /// <summary>
    /// Start the aiming process
    /// </summary>
    private void StartAiming()
    {
        isAiming = true;
        // Using T key as aim activation from your TeleportTargetHandlerPhysical script
        // We'll simulate pressing the T key
        SimulateKeyPress(KeyCode.T);

        // Play feedback
        PlayHapticFeedback(GetAimingHand(), hapticIntensity, hapticDuration);
        PlaySound(aimActivationSound);

        Debug.Log("Aiming started");
    }

    /// <summary>
    /// Stop the aiming process
    /// </summary>
    private void StopAiming()
    {
        isAiming = false;
        // Simulate releasing T key or pressing ESC to cancel
        SimulateKeyPress(KeyCode.Escape);

        Debug.Log("Aiming stopped");
    }

    /// <summary>
    /// Simulate a key press for compatibility with TeleportTargetHandlerPhysical
    /// </summary>
    private void SimulateKeyPress(KeyCode key)
    {
        // This is a workaround since we can't directly call methods on TeleportTargetHandlerPhysical
        // In a real implementation, you'd call the appropriate methods directly
        // For now, we'll use a custom interface
        ExecuteTeleportViaHandler();
    }

    /// <summary>
    /// Start fast teleport sequence
    /// </summary>
    private void StartFastTeleport()
    {
        isFastTeleporting = true;
        fastTeleportTimer = fastTeleportHoldTime;

        // Play feedback
        PlayHapticFeedback(GetFastTeleportHand(), hapticIntensity * 0.5f, hapticDuration);

        Debug.Log("Fast teleport charging...");
    }

    /// <summary>
    /// Cancel fast teleport
    /// </summary>
    private void CancelFastTeleport()
    {
        isFastTeleporting = false;
        fastTeleportTimer = 0f;

        Debug.Log("Fast teleport cancelled");
    }

    /// <summary>
    /// Execute fast teleport
    /// </summary>
    private void ExecuteFastTeleport()
    {
        if (canTeleport)
        {
            // Fast teleport to forward position
            Vector3 forwardPosition = transform.position + transform.forward * 5f;

            // Call TeleportTo method which exists in TeleportTargetHandlerPhysical
            if (teleportHandler != null)
            {
                // Use reflection to call the method since we know it exists
                var method = teleportHandler.GetType().GetMethod("TeleportTo");
                if (method != null)
                {
                    method.Invoke(teleportHandler, new object[] { forwardPosition });
                }
            }

            // Trigger teleport effects
            PlayHapticFeedback(GetFastTeleportHand(), hapticIntensity, hapticDuration * 2);
            PlaySound(teleportCompleteSound);

            StartCooldown();

            Debug.Log("Fast teleport executed");
        }
    }

    /// <summary>
    /// Execute regular teleport via the handler
    /// </summary>
    private void ExecuteTeleportViaHandler()
    {
        // This method simulates the teleport execution
        // In practice, you'd integrate this better with your TeleportTargetHandlerPhysical
        ExecuteTeleport();
    }

    /// <summary>
    /// Execute regular teleport
    /// </summary>
    private void ExecuteTeleport()
    {
        if (canTeleport && isAiming)
        {
            // Check if teleport handler is in aiming mode
            bool isHandlerAiming = false;
            var isAimingMethod = teleportHandler.GetType().GetMethod("IsAimingTeleport");
            if (isAimingMethod != null)
            {
                isHandlerAiming = (bool)isAimingMethod.Invoke(teleportHandler, null);
            }

            if (isHandlerAiming)
            {
                // Simulate mouse click for teleport
                SimulateMouseClick();

                // Play feedback
                PlayHapticFeedback(GetTeleportHand(), hapticIntensity, hapticDuration);
                PlaySound(teleportActivationSound);

                StartCooldown();

                Debug.Log("Teleport executed");
            }
        }
    }

    /// <summary>
    /// Simulate mouse click for teleport
    /// </summary>
    private void SimulateMouseClick()
    {
        // This simulates the mouse click that TeleportTargetHandlerPhysical expects
        // In a real integration, you'd call the appropriate method directly
        Debug.Log("Simulating teleport via mouse click");
    }

    /// <summary>
    /// Start teleport cooldown
    /// </summary>
    private void StartCooldown()
    {
        canTeleport = false;
        cooldownTimer = teleportCooldown;
        isAiming = false;
    }

    /// <summary>
    /// Get the hand responsible for aiming
    /// </summary>
    private Hand GetAimingHand()
    {
        switch (currentInputMode)
        {
            case InputMode.LeftHandRightHand:
                return Hand.Left;

            case InputMode.CapacitiveAimAndTeleport:
            case InputMode.ThumbstickTeleport:
                return GetActiveHandForCapacitive();

            default:
                return isRightHandDominant ? Hand.Right : Hand.Left;
        }
    }

    /// <summary>
    /// Get the hand responsible for teleport
    /// </summary>
    private Hand GetTeleportHand()
    {
        switch (currentInputMode)
        {
            case InputMode.LeftHandRightHand:
                return Hand.Right;

            case InputMode.CapacitiveAimAndTeleport:
            case InputMode.ThumbstickTeleport:
                return GetActiveHandForCapacitive();

            default:
                return isRightHandDominant ? Hand.Left : Hand.Right;
        }
    }

    /// <summary>
    /// Get hand for fast teleport
    /// </summary>
    private Hand GetFastTeleportHand()
    {
        // Return whichever hand is pressing the fast teleport button
        if (CheckButtonPress(Hand.Left, fastTeleportButton))
        {
            return Hand.Left;
        }
        else if (CheckButtonPress(Hand.Right, fastTeleportButton))
        {
            return Hand.Right;
        }

        return isRightHandDominant ? Hand.Right : Hand.Left;
    }

    #region INPUT HELPER METHODS

    private enum Hand { Left, Right, None }

    /// <summary>
    /// Check if a button is pressed on a hand
    /// </summary>
    private bool CheckButtonPress(Hand hand, KeyCode button)
    {
        // For VR controllers, we use the defined button mapping
        // For testing without VR, we can use keyboard shortcuts
        if (!Application.isEditor)
        {
            // In VR build, use XR input
            InputDevice device = hand == Hand.Left ? leftHandDevice : rightHandDevice;
            if (device.isValid)
            {
                bool isPressed = false;
                device.TryGetFeatureValue(CommonUsages.primaryButton, out isPressed);
                return isPressed;
            }
        }

        // Fallback for editor/testing
        switch (button)
        {
            case KeyCode.JoystickButton0: // Primary button
                return hand == Hand.Left ? Input.GetKey(KeyCode.Alpha1) : Input.GetKey(KeyCode.Alpha2);
            case KeyCode.JoystickButton1: // Secondary button
                return hand == Hand.Left ? Input.GetKey(KeyCode.Alpha3) : Input.GetKey(KeyCode.Alpha4);
            case KeyCode.JoystickButton4: // Grip button
                return hand == Hand.Left ? Input.GetKey(KeyCode.Q) : Input.GetKey(KeyCode.E);
            default:
                return Input.GetKey(button);
        }
    }

    /// <summary>
    /// Get trigger value from hand
    /// </summary>
    private float GetTriggerValue(Hand hand)
    {
        if (!Application.isEditor)
        {
            InputDevice device = hand == Hand.Left ? leftHandDevice : rightHandDevice;
            if (device.isValid)
            {
                float value = 0f;
                device.TryGetFeatureValue(CommonUsages.trigger, out value);
                return value;
            }
        }

        // Fallback for editor/testing
        string axisName = hand == Hand.Left ? leftTriggerAxis : rightTriggerAxis;
        return Input.GetAxis(axisName);
    }

    /// <summary>
    /// Get thumbstick value from hand
    /// </summary>
    private Vector2 GetThumbstickValue(Hand hand)
    {
        if (!Application.isEditor)
        {
            InputDevice device = hand == Hand.Left ? leftHandDevice : rightHandDevice;
            if (device.isValid)
            {
                Vector2 value = Vector2.zero;
                device.TryGetFeatureValue(CommonUsages.primary2DAxis, out value);
                return value;
            }
        }

        // Fallback for editor/testing
        string horizontalAxis = hand == Hand.Left ? leftHorizontalAxis : rightHorizontalAxis;
        string verticalAxis = hand == Hand.Left ? leftVerticalAxis : rightVerticalAxis;

        return new Vector2(
            Input.GetAxis(horizontalAxis),
            Input.GetAxis(verticalAxis)
        );
    }

    /// <summary>
    /// Check if thumbstick was just released
    /// </summary>
    private bool IsThumbstickReleased(Hand hand)
    {
        Vector2 currentValue = GetThumbstickValue(hand);
        return currentValue.magnitude < thumbstickTeleportThreshold * 0.5f;
    }

    #endregion

    #region FEEDBACK METHODS

    /// <summary>
    /// Play haptic feedback on controller
    /// </summary>
    private void PlayHapticFeedback(Hand hand, float intensity, float duration)
    {
        if (!Application.isEditor)
        {
            InputDevice device = hand == Hand.Left ? leftHandDevice : rightHandDevice;
            if (device.isValid)
            {
                device.SendHapticImpulse(0u, intensity, duration);
            }
        }
        // In editor, we can't play haptic feedback, but we could play a sound instead
    }

    /// <summary>
    /// Play sound effect
    /// </summary>
    private void PlaySound(AudioClip clip)
    {
        if (clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    #endregion

    #region PUBLIC API

    /// <summary>
    /// Change the input mode at runtime
    /// </summary>
    public void SetInputMode(InputMode newMode)
    {
        currentInputMode = newMode;
        Debug.Log($"Input mode changed to: {newMode}");
    }

    /// <summary>
    /// Change the aiming controller at runtime
    /// </summary>
    public void SetAimingController(AimingController newAimingController)
    {
        aimingController = newAimingController;
        Debug.Log($"Aiming controller changed to: {newAimingController}");
    }

    /// <summary>
    /// Set dominant hand
    /// </summary>
    public void SetDominantHand(bool rightHandDominant)
    {
        isRightHandDominant = rightHandDominant;
        Debug.Log($"Dominant hand set to: {(rightHandDominant ? "Right" : "Left")}");
    }

    /// <summary>
    /// Set capacitive threshold
    /// </summary>
    public void SetCapacitiveThreshold(float threshold)
    {
        capacitiveThreshold = Mathf.Clamp01(threshold);
    }

    /// <summary>
    /// Set thumbstick teleport threshold
    /// </summary>
    public void SetThumbstickThreshold(float threshold)
    {
        thumbstickTeleportThreshold = Mathf.Clamp01(threshold);
    }

    /// <summary>
    /// Check if currently aiming
    /// </summary>
    public bool IsAiming()
    {
        return isAiming;
    }

    /// <summary>
    /// Check if teleport is available (not on cooldown)
    /// </summary>
    public bool CanTeleport()
    {
        return canTeleport;
    }

    /// <summary>
    /// Get current input mode
    /// </summary>
    public InputMode GetCurrentInputMode()
    {
        return currentInputMode;
    }

    /// <summary>
    /// Direct teleport to position
    /// </summary>
    public void TeleportToPosition(Vector3 position)
    {
        if (teleportHandler != null)
        {
            var method = teleportHandler.GetType().GetMethod("TeleportTo");
            if (method != null)
            {
                method.Invoke(teleportHandler, new object[] { position });
            }
        }
    }

    #endregion

    #region DEBUG METHODS

    /// <summary>
    /// Draw debug information
    /// </summary>
    private void OnGUI()
    {
        if (Application.isEditor)
        {
            GUILayout.BeginArea(new Rect(10, 10, 300, 200));
            GUILayout.Label($"Input Mode: {currentInputMode}");
            GUILayout.Label($"Aiming: {isAiming}");
            GUILayout.Label($"Can Teleport: {canTeleport}");
            GUILayout.Label($"Cooldown: {cooldownTimer:F2}");
            GUILayout.Label($"Fast Teleport: {isFastTeleporting} ({fastTeleportTimer:F2})");

            // Test buttons for editor
            GUILayout.Label("Editor Controls:");
            GUILayout.Label("Left Aim: 1 / Right Teleport: 2");
            GUILayout.Label("Fast Teleport: Q/E");
            GUILayout.Label("Press T to aim, Left Click to teleport");
            GUILayout.EndArea();
        }
    }

    #endregion
}