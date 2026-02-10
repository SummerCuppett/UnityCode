using UnityEngine;

public class TeleportAimVisualLaser : MonoBehaviour
{
    [Header("LASER VISUAL SETTINGS")]
    [Tooltip("Maximum laser range")]
    [SerializeField] private float maxLaserRange = 50f;

    [Tooltip("Laser width at start")]
    [SerializeField] private float laserStartWidth = 0.02f;

    [Tooltip("Laser width at end")]
    [SerializeField] private float laserEndWidth = 0.01f;

    [Tooltip("Curve for laser width along its length")]
    [SerializeField] private AnimationCurve widthCurve = AnimationCurve.Linear(0, 1, 1, 0.5f);

    [Header("COLOR SETTINGS")]
    [Tooltip("Color when aiming at valid teleport location")]
    [SerializeField] private Color validColor = Color.green;

    [Tooltip("Color when aiming at invalid teleport location")]
    [SerializeField] private Color invalidColor = Color.red;

    [Tooltip("Color when not aiming")]
    [SerializeField] private Color disabledColor = Color.gray;

    [Tooltip("How fast the laser pulses (cycles per second)")]
    [SerializeField] private float pulseSpeed = 2f;

    [Tooltip("Pulse intensity (0 = no pulse, 1 = full pulse)")]
    [SerializeField] private float pulseIntensity = 0.3f;

    [Header("END POINT VISUAL")]
    [Tooltip("Prefab for the laser endpoint (e.g., reticle/circle)")]
    [SerializeField] private GameObject endPointPrefab;

    [Tooltip("Size of the endpoint")]
    [SerializeField] private float endPointSize = 0.5f;

    [Tooltip("Should the endpoint face the surface normal?")]
    [SerializeField] private bool alignEndPointToSurface = true;

    [Header("COLLISION SETTINGS")]
    [Tooltip("Layers the laser can collide with")]
    [SerializeField] private LayerMask collisionLayers = ~0;

    [Tooltip("Should the laser ignore triggers?")]
    [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;

    [Header("VISUAL EFFECTS")]
    [Tooltip("Particle system for laser impact")]
    [SerializeField] private ParticleSystem impactParticles;

    [Tooltip("Light at laser origin")]
    [SerializeField] private Light originLight;

    [Tooltip("Light at laser endpoint")]
    [SerializeField] private Light endPointLight;

    [Header("ANIMATION SETTINGS")]
    [Tooltip("Should the laser have a trail effect?")]
    [SerializeField] private bool useTrailEffect = true;

    [Tooltip("Trail renderer reference")]
    [SerializeField] private TrailRenderer laserTrail;

    [Tooltip("How fast the laser extends/retracts")]
    [SerializeField] private float extensionSpeed = 10f;

    [Header("AUDIO")]
    [Tooltip("Sound played when laser activates")]
    [SerializeField] private AudioClip activationSound;

    [Tooltip("Sound played when laser hits a surface")]
    [SerializeField] private AudioClip hitSound;

    [Tooltip("Looping sound while laser is active")]
    [SerializeField] private AudioClip loopSound;

    // Component references
    private LineRenderer lineRenderer;
    private AudioSource audioSource;
    private GameObject currentEndPoint;

    // Laser state
    private bool isActive = false;
    private bool isValidTarget = false;
    private Vector3 currentHitPoint;
    private Vector3 currentHitNormal;
    private float currentLaserLength = 0f;
    private float targetLaserLength = 0f;
    private float pulseTimer = 0f;

    // Cache for performance
    private RaycastHit raycastHit;
    private Color currentColor;
    private Color targetColor;

    /// <summary>
    /// Initialize component references
    /// </summary>
    void Start()
    {
        InitializeComponents();
        CreateEndPointVisual();
        SetLaserActive(false);

        Debug.Log("Teleport Aim Visual Laser initialized");
    }

    /// <summary>
    /// Get or create required components
    /// </summary>
    private void InitializeComponents()
    {
        // Get or add LineRenderer
        lineRenderer = GetComponent<LineRenderer>();
        if (lineRenderer == null)
        {
            lineRenderer = gameObject.AddComponent<LineRenderer>();
            SetupDefaultLineRenderer();
        }

        // Get or add AudioSource
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1f;
            audioSource.playOnAwake = false;
        }

        // Setup line renderer properties
        lineRenderer.useWorldSpace = true;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;
        lineRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        lineRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    /// <summary>
    /// Setup default LineRenderer properties
    /// </summary>
    private void SetupDefaultLineRenderer()
    {
        lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        lineRenderer.textureMode = LineTextureMode.Stretch;
        lineRenderer.numCornerVertices = 5;
        lineRenderer.numCapVertices = 5;
        lineRenderer.alignment = LineAlignment.View;

        // Create gradient for laser
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.5f, 1.0f) }
        );
        lineRenderer.colorGradient = gradient;
    }

    /// <summary>
    /// Create the endpoint visual if prefab is provided
    /// </summary>
    private void CreateEndPointVisual()
    {
        if (endPointPrefab != null)
        {
            currentEndPoint = Instantiate(endPointPrefab);
            currentEndPoint.transform.SetParent(transform);
            currentEndPoint.SetActive(false);

            // Scale the endpoint
            currentEndPoint.transform.localScale = Vector3.one * endPointSize;
        }
    }

    /// <summary>
    /// Update is called once per frame
    /// </summary>
    void Update()
    {
        if (isActive)
        {
            UpdateLaser();
            UpdateVisualEffects();
            UpdateAudio();
        }
        else if (currentLaserLength > 0.01f)
        {
            // Smoothly retract laser when deactivated
            targetLaserLength = 0f;
            currentLaserLength = Mathf.MoveTowards(currentLaserLength, targetLaserLength, extensionSpeed * Time.deltaTime);
            UpdateLaserVisual();
        }
    }

    /// <summary>
    /// Update laser position and collision detection
    /// </summary>
    private void UpdateLaser()
    {
        // Perform raycast
        Ray ray = new Ray(transform.position, transform.forward);
        bool hasHit = Physics.Raycast(ray, out raycastHit, maxLaserRange, collisionLayers, triggerInteraction);

        // Update laser length
        if (hasHit)
        {
            currentHitPoint = raycastHit.point;
            currentHitNormal = raycastHit.normal;
            targetLaserLength = raycastHit.distance;
            isValidTarget = IsValidTeleportSurface(raycastHit);
        }
        else
        {
            currentHitPoint = transform.position + transform.forward * maxLaserRange;
            currentHitNormal = -transform.forward;
            targetLaserLength = maxLaserRange;
            isValidTarget = false;
        }

        // Smoothly extend/retract laser
        currentLaserLength = Mathf.MoveTowards(currentLaserLength, targetLaserLength, extensionSpeed * Time.deltaTime);

        // Update visual state
        UpdateLaserVisual();

        // Update endpoint visual
        UpdateEndPointVisual(hasHit);
    }

    /// <summary>
    /// Check if the hit surface is valid for teleportation
    /// </summary>
    private bool IsValidTeleportSurface(RaycastHit hit)
    {
        // Check surface angle
        float surfaceAngle = Vector3.Angle(hit.normal, Vector3.up);
        if (surfaceAngle > 45f) // Adjust this threshold as needed
            return false;

        // Check if surface has specific tag (optional)
        // if (hit.collider.CompareTag("NonWalkable")) return false;

        // Check for obstacles at the teleport location
        float checkRadius = 0.5f;
        float checkHeight = 2f;

        Vector3 checkStart = hit.point + Vector3.up * checkRadius;
        Vector3 checkEnd = hit.point + Vector3.up * (checkHeight - checkRadius);

        bool hasClearance = !Physics.CheckCapsule(checkStart, checkEnd, checkRadius);

        return hasClearance;
    }

    /// <summary>
    /// Update the laser visual appearance
    /// </summary>
    private void UpdateLaserVisual()
    {
        if (lineRenderer == null) return;

        // Update pulse effect
        pulseTimer += Time.deltaTime * pulseSpeed;
        float pulseValue = 1f + Mathf.Sin(pulseTimer * Mathf.PI * 2f) * pulseIntensity;

        // Set color based on validity
        targetColor = isValidTarget ? validColor : invalidColor;
        currentColor = Color.Lerp(currentColor, targetColor, Time.deltaTime * 10f);

        // Apply pulse to color
        Color pulsedColor = currentColor * pulseValue;

        // Update line renderer
        lineRenderer.startColor = pulsedColor;
        lineRenderer.endColor = new Color(pulsedColor.r, pulsedColor.g, pulsedColor.b, pulsedColor.a * 0.5f);

        lineRenderer.startWidth = laserStartWidth * widthCurve.Evaluate(0);
        lineRenderer.endWidth = laserEndWidth * widthCurve.Evaluate(1);

        // Set positions
        Vector3 startPos = transform.position;
        Vector3 endPos = transform.position + transform.forward * currentLaserLength;

        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, startPos);
        lineRenderer.SetPosition(1, endPos);

        // Update trail if enabled
        if (useTrailEffect && laserTrail != null)
        {
            laserTrail.startColor = pulsedColor;
            laserTrail.endColor = new Color(pulsedColor.r, pulsedColor.g, pulsedColor.b, 0);
            laserTrail.transform.position = endPos;
        }

        // Update lights
        UpdateLights(pulsedColor);
    }

    /// <summary>
    /// Update endpoint visual
    /// </summary>
    private void UpdateEndPointVisual(bool hasHit)
    {
        if (currentEndPoint == null) return;

        if (hasHit && currentLaserLength > 0.1f)
        {
            currentEndPoint.SetActive(true);
            currentEndPoint.transform.position = currentHitPoint;

            if (alignEndPointToSurface)
            {
                currentEndPoint.transform.rotation = Quaternion.LookRotation(currentHitNormal);
            }
            else
            {
                currentEndPoint.transform.rotation = Quaternion.identity;
            }

            // Update endpoint color based on validity
            Renderer endpointRenderer = currentEndPoint.GetComponent<Renderer>();
            if (endpointRenderer != null)
            {
                Material mat = endpointRenderer.material;
                if (mat != null)
                {
                    mat.color = isValidTarget ? validColor : invalidColor;
                }
            }
        }
        else
        {
            currentEndPoint.SetActive(false);
        }
    }

    /// <summary>
    /// Update light effects
    /// </summary>
    private void UpdateLights(Color laserColor)
    {
        if (originLight != null)
        {
            originLight.color = laserColor;
            originLight.intensity = Mathf.Lerp(0.5f, 2f, currentLaserLength / maxLaserRange);
        }

        if (endPointLight != null && isValidTarget)
        {
            endPointLight.color = laserColor;
            endPointLight.transform.position = currentHitPoint;
            endPointLight.intensity = 3f;
            endPointLight.enabled = true;
        }
        else if (endPointLight != null)
        {
            endPointLight.enabled = false;
        }
    }

    /// <summary>
    /// Update visual effects like particles
    /// </summary>
    private void UpdateVisualEffects()
    {
        // Update impact particles
        if (impactParticles != null && isValidTarget)
        {
            if (!impactParticles.isPlaying)
                impactParticles.Play();

            impactParticles.transform.position = currentHitPoint;

            // Set particle color based on validity
            var mainModule = impactParticles.main;
            mainModule.startColor = isValidTarget ? validColor : invalidColor;
        }
        else if (impactParticles != null && impactParticles.isPlaying)
        {
            impactParticles.Stop();
        }
    }

    /// <summary>
    /// Update audio effects
    /// </summary>
    private void UpdateAudio()
    {
        if (audioSource == null) return;

        // Play loop sound
        if (loopSound != null && !audioSource.isPlaying)
        {
            audioSource.clip = loopSound;
            audioSource.loop = true;
            audioSource.Play();
        }

        // Adjust volume based on laser length
        if (audioSource.isPlaying)
        {
            audioSource.volume = Mathf.Lerp(0.1f, 0.5f, currentLaserLength / maxLaserRange);
        }
    }

    /// <summary>
    /// Activate or deactivate the laser
    /// </summary>
    public void SetLaserActive(bool active)
    {
        if (isActive == active) return;

        isActive = active;

        if (lineRenderer != null)
        {
            lineRenderer.enabled = active;
        }

        if (active)
        {
            // Reset laser length for smooth extension
            currentLaserLength = 0f;
            targetLaserLength = 0f;

            // Play activation sound
            if (activationSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(activationSound);
            }

            Debug.Log("Laser activated");
        }
        else
        {
            // Play hit sound if we had a valid target
            if (hitSound != null && audioSource != null && isValidTarget)
            {
                audioSource.PlayOneShot(hitSound);
            }

            // Stop loop sound
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }

            Debug.Log("Laser deactivated");
        }

        // Disable endpoint when laser is off
        if (currentEndPoint != null)
        {
            currentEndPoint.SetActive(active && isValidTarget);
        }
    }

    /// <summary>
    /// Set the laser color directly
    /// </summary>
    public void SetLaserColor(Color color, bool isValid)
    {
        targetColor = color;
        isValidTarget = isValid;
    }

    /// <summary>
    /// Get the current hit point (where laser hits a surface)
    /// </summary>
    public Vector3 GetHitPoint()
    {
        return currentHitPoint;
    }

    /// <summary>
    /// Get the current hit normal
    /// </summary>
    public Vector3 GetHitNormal()
    {
        return currentHitNormal;
    }

    /// <summary>
    /// Check if laser is hitting a valid teleport surface
    /// </summary>
    public bool IsValidTeleportTarget()
    {
        return isValidTarget && currentLaserLength > 0.1f;
    }

    /// <summary>
    /// Get the current laser length
    /// </summary>
    public float GetLaserLength()
    {
        return currentLaserLength;
    }

    /// <summary>
    /// Check if laser is active
    /// </summary>
    public bool IsLaserActive()
    {
        return isActive;
    }

    /// <summary>
    /// Set the maximum laser range
    /// </summary>
    public void SetMaxRange(float range)
    {
        maxLaserRange = Mathf.Max(0.1f, range);
    }

    /// <summary>
    /// Set the collision layers
    /// </summary>
    public void SetCollisionLayers(LayerMask layers)
    {
        collisionLayers = layers;
    }

    /// <summary>
    /// Clean up instantiated objects
    /// </summary>
    private void OnDestroy()
    {
        if (currentEndPoint != null)
        {
            Destroy(currentEndPoint);
        }
    }

    #region EDITOR DEBUG

    /// <summary>
    /// Draw debug gizmos in scene view
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;

        if (isActive)
        {
            Gizmos.color = isValidTarget ? Color.green : Color.red;
            Gizmos.DrawLine(transform.position, currentHitPoint);
            Gizmos.DrawWireSphere(currentHitPoint, 0.1f);

            // Draw surface normal
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(currentHitPoint, currentHitPoint + currentHitNormal * 0.5f);
        }
    }

    #endregion
}