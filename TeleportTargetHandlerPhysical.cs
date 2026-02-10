using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class TeleportTargetHandlerPhysical : MonoBehaviour
{
    [Header("TELEPORT SETTINGS")]
    [Tooltip("Layers that the teleport aim can collide with")]
    [SerializeField] private LayerMask aimCollisionLayerMask = -1; // Default to "Everything"

    [Tooltip("Maximum teleport distance")]
    [SerializeField] private float teleportRange = 15f;

    [Tooltip("Height above ground when teleporting")]
    [SerializeField] private float teleportHeightOffset = 0.5f;

    [Tooltip("Minimum surface angle for valid teleport (0=flat, 90=vertical)")]
    [SerializeField] private float maxSurfaceAngle = 45f;

    [Header("VISUAL FEEDBACK")]
    [Tooltip("Prefab to show where you'll teleport (e.g., circle/ring)")]
    [SerializeField] private GameObject teleportIndicatorPrefab;

    [Tooltip("Material for valid teleport location")]
    [SerializeField] private Material validLocationMaterial;

    [Tooltip("Material for invalid teleport location")]
    [SerializeField] private Material invalidLocationMaterial;

    [Header("MOVEMENT SETTINGS")]
    [Tooltip("Movement speed (forward/backward)")]
    [SerializeField] private float moveSpeed = 5f;

    [Tooltip("Rotation speed (left/right)")]
    [SerializeField] private float rotationSpeed = 100f;

    [Header("INPUT SETTINGS")]
    [Tooltip("Key to start aiming teleport")]
    [SerializeField] private KeyCode teleportAimKey = KeyCode.T;

    [Tooltip("Mouse button to confirm teleport")]
    [SerializeField] private int teleportConfirmButton = 0; // 0=Left Click, 1=Right Click

    [Tooltip("Key to cancel teleport aim")]
    [SerializeField] private KeyCode teleportCancelKey = KeyCode.Escape;

    [Header("DEBUG")]
    [SerializeField] private bool showDebugRay = true;
    [SerializeField] private Color debugRayColor = Color.green;

    // Component references
    private Rigidbody rb;
    private Camera playerCamera;

    // Teleport state
    private bool isAimingTeleport = false;
    private Vector3? currentTeleportPosition = null;
    private bool isCurrentPositionValid = false;

    // Visual indicator
    private GameObject teleportIndicator;
    private Renderer indicatorRenderer;

    /// <summary>
    /// Initialize component references and setup
    /// </summary>
    void Start()
    {
        // Get required components
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogError("TeleportTargetHandlerPhysical requires a Rigidbody component!");
            enabled = false;
            return;
        }

        // Find camera (assumes main camera)
        playerCamera = Camera.main;
        if (playerCamera == null)
        {
            Debug.LogError("No main camera found in scene!");
            enabled = false;
            return;
        }

        // Create teleport indicator if prefab is provided
        InitializeTeleportIndicator();

        Debug.Log($"Teleport initialized. Layer Mask: {aimCollisionLayerMask.value}");
    }

    /// <summary>
    /// Creates and sets up the teleport visual indicator
    /// </summary>
    private void InitializeTeleportIndicator()
    {
        if (teleportIndicatorPrefab != null)
        {
            teleportIndicator = Instantiate(teleportIndicatorPrefab);
            teleportIndicator.name = "TeleportIndicator";
            teleportIndicator.SetActive(false);

            indicatorRenderer = teleportIndicator.GetComponent<Renderer>();
            if (indicatorRenderer == null)
            {
                indicatorRenderer = teleportIndicator.GetComponentInChildren<Renderer>();
            }
        }
        else
        {
            Debug.LogWarning("No teleport indicator prefab assigned. Visual feedback disabled.");
        }
    }

    /// <summary>
    /// Per-frame update for input handling and teleport aiming
    /// </summary>
    void Update()
    {
        HandleTeleportInput();

        if (isAimingTeleport)
        {
            UpdateTeleportAim();
        }
    }

    /// <summary>
    /// Physics update for movement and rotation (when not aiming)
    /// </summary>
    void FixedUpdate()
    {
        // Only process movement if we're NOT aiming teleport
        if (!isAimingTeleport)
        {
            HandleMovement();
            HandleRotation();
        }
    }

    /// <summary>
    /// Handles all teleport-related input
    /// </summary>
    private void HandleTeleportInput()
    {
        // Start aiming teleport
        if (Input.GetKeyDown(teleportAimKey) && !isAimingTeleport)
        {
            StartTeleportAim();
        }

        // Confirm teleport with mouse click
        if (isAimingTeleport && Input.GetMouseButtonDown(teleportConfirmButton))
        {
            if (isCurrentPositionValid && currentTeleportPosition.HasValue)
            {
                ExecuteTeleport(currentTeleportPosition.Value);
            }
            else
            {
                Debug.Log("Cannot teleport - invalid location!");
            }
            StopTeleportAim();
        }

        // Cancel teleport aim
        if (isAimingTeleport && Input.GetKeyDown(teleportCancelKey))
        {
            StopTeleportAim();
        }
    }

    /// <summary>
    /// Starts the teleport aiming mode
    /// </summary>
    private void StartTeleportAim()
    {
        isAimingTeleport = true;

        // Show indicator
        if (teleportIndicator != null)
        {
            teleportIndicator.SetActive(true);
        }

        Debug.Log("Teleport aim started. Click to teleport, ESC to cancel.");
    }

    /// <summary>
    /// Stops the teleport aiming mode
    /// </summary>
    private void StopTeleportAim()
    {
        isAimingTeleport = false;
        currentTeleportPosition = null;
        isCurrentPositionValid = false;

        // Hide indicator
        if (teleportIndicator != null)
        {
            teleportIndicator.SetActive(false);
        }
    }

    /// <summary>
    /// Updates the teleport aim based on mouse position
    /// </summary>
    private void UpdateTeleportAim()
    {
        // Create ray from camera through mouse position
        Ray ray = playerCamera.ScreenPointToRay(Input.mousePosition);

        // Debug visualization
        if (showDebugRay)
        {
            Debug.DrawRay(ray.origin, ray.direction * teleportRange, debugRayColor);
        }

        RaycastHit hit;

        // Perform raycast using the specified layer mask
        if (Physics.Raycast(ray, out hit, teleportRange, aimCollisionLayerMask))
        {
            // Check if this is a valid teleport location
            isCurrentPositionValid = IsValidTeleportLocation(hit);
            currentTeleportPosition = hit.point + Vector3.up * teleportHeightOffset;

            // Update visual indicator
            UpdateTeleportIndicator(currentTeleportPosition.Value, isCurrentPositionValid);

            // Optional: Show debug info
            if (showDebugRay)
            {
                Debug.Log($"Hit: {hit.collider.name}, Position: {hit.point}, Valid: {isCurrentPositionValid}, Layer: {LayerMask.LayerToName(hit.collider.gameObject.layer)}");
            }
        }
        else
        {
            // No valid hit - show indicator at max range
            isCurrentPositionValid = false;
            currentTeleportPosition = ray.origin + ray.direction * teleportRange;

            if (teleportIndicator != null)
            {
                teleportIndicator.transform.position = currentTeleportPosition.Value;

                if (indicatorRenderer != null && invalidLocationMaterial != null)
                {
                    indicatorRenderer.material = invalidLocationMaterial;
                }
            }
        }
    }

    /// <summary>
    /// Checks if a hit location is valid for teleportation
    /// </summary>
    private bool IsValidTeleportLocation(RaycastHit hit)
    {
        // Check surface angle (don't allow teleporting to walls)
        float surfaceAngle = Vector3.Angle(hit.normal, Vector3.up);
        if (surfaceAngle > maxSurfaceAngle)
        {
            return false;
        }

        // Check if the surface is marked as non-walkable (optional)
        // You could add tags or layers for non-teleportable surfaces

        // Check for obstacles at the teleport location
        float characterHeight = 2f;
        float characterRadius = 0.5f;

        Vector3 capsuleBottom = hit.point + Vector3.up * characterRadius;
        Vector3 capsuleTop = hit.point + Vector3.up * (characterHeight - characterRadius);

        // Check if there's enough space for the character
        bool hasClearance = !Physics.CheckCapsule(capsuleBottom, capsuleTop, characterRadius);

        return hasClearance;
    }

    /// <summary>
    /// Updates the visual teleport indicator
    /// </summary>
    private void UpdateTeleportIndicator(Vector3 position, bool isValid)
    {
        if (teleportIndicator == null) return;

        // Position the indicator
        teleportIndicator.transform.position = position;

        // Update material based on validity
        if (indicatorRenderer != null)
        {
            if (isValid && validLocationMaterial != null)
            {
                indicatorRenderer.material = validLocationMaterial;
            }
            else if (!isValid && invalidLocationMaterial != null)
            {
                indicatorRenderer.material = invalidLocationMaterial;
            }
        }

        // Optional: Rotate to match surface normal (for slanted surfaces)
        Ray ray = playerCamera.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, teleportRange, aimCollisionLayerMask))
        {
            teleportIndicator.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
        }
    }

    /// <summary>
    /// Executes the teleport to the specified position
    /// </summary>
    private void ExecuteTeleport(Vector3 targetPosition)
    {
        // Preserve current velocity (optional)
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 currentAngularVelocity = rb.angularVelocity;

        // Move the Rigidbody
        rb.MovePosition(targetPosition);

        // Reset velocity to prevent sliding (optional)
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        Debug.Log($"Teleported to: {targetPosition}");

        // Optional: Add teleport effects
        OnTeleportCompleted(targetPosition);
    }

    /// <summary>
    /// Callback when teleport completes (for effects or sounds)
    /// </summary>
    private void OnTeleportCompleted(Vector3 position)
    {
        // You can add particle effects, sounds, or screen effects here
        // Example: Instantiate(teleportEffectPrefab, position, Quaternion.identity);
    }

    /// <summary>
    /// Processes forward/backward movement
    /// </summary>
    private void HandleMovement()
    {
        float moveInput = Input.GetAxis("Vertical");
        Vector3 movement = transform.forward * moveInput * moveSpeed * Time.fixedDeltaTime;
        rb.MovePosition(rb.position + movement);
    }

    /// <summary>
    /// Processes left/right rotation
    /// </summary>
    private void HandleRotation()
    {
        float rotationInput = Input.GetAxis("Horizontal");
        float rotationAmount = rotationInput * rotationSpeed * Time.fixedDeltaTime;
        Quaternion rotationDelta = Quaternion.Euler(0f, rotationAmount, 0f);
        rb.MoveRotation(rb.rotation * rotationDelta);
    }

    /// <summary>
    /// Clean up when object is destroyed
    /// </summary>
    private void OnDestroy()
    {
        if (teleportIndicator != null)
        {
            Destroy(teleportIndicator);
        }
    }

    #region PUBLIC API

    /// <summary>
    /// Manually set the aim collision layer mask
    /// </summary>
    public void SetAimCollisionLayerMask(LayerMask newMask)
    {
        aimCollisionLayerMask = newMask;
        Debug.Log($"Layer mask updated to: {newMask.value}");
    }

    /// <summary>
    /// Teleport to a specific position immediately
    /// </summary>
    public void TeleportTo(Vector3 position)
    {
        rb.MovePosition(position);
    }

    /// <summary>
    /// Check if currently aiming teleport
    /// </summary>
    public bool IsAimingTeleport()
    {
        return isAimingTeleport;
    }

    /// <summary>
    /// Get the current aim collision layer mask
    /// </summary>
    public LayerMask GetCurrentLayerMask()
    {
        return aimCollisionLayerMask;
    }

    #endregion

    #region EDITOR UTILITIES

    /// <summary>
    /// Draw debug gizmos in the scene view
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;

        if (isAimingTeleport && currentTeleportPosition.HasValue)
        {
            Gizmos.color = isCurrentPositionValid ? Color.green : Color.red;
            Gizmos.DrawWireSphere(currentTeleportPosition.Value, 0.5f);
            Gizmos.DrawLine(transform.position, currentTeleportPosition.Value);
        }
    }

    #endregion
}