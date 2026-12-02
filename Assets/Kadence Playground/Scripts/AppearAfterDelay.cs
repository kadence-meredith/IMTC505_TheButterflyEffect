using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class AppearAfterDelay : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Time in seconds to wait before starting the fade-in.")]
    [SerializeField] private float delayBeforeFade = 5f;
    
    [Tooltip("How long the fade-in animation takes.")]
    [SerializeField] private float fadeDuration = 2f;

    [Header("Settings")]
    [Tooltip("The final target alpha (1 = fully opaque).")]
    [Range(0f, 1f)]
    [SerializeField] private float targetAlpha = 1f;

    [Tooltip("Disable collider until the object finishes fading in.")]
    [SerializeField] private bool enableColliderAfterFade = true;

    private Material objectMaterial;
    private Renderer objectRenderer;
    private Collider objectCollider;

    private void Awake()
    {
        objectRenderer = GetComponent<Renderer>();
        objectCollider = GetComponent<Collider>();
        
        // Grab a unique instance of the material
        objectMaterial = objectRenderer.material;

        // Immediately hide the object on frame 0 so it doesn't flash on screen
        Color startColor = objectMaterial.color;
        objectMaterial.color = new Color(startColor.r, startColor.g, startColor.b, 0f);
        objectRenderer.enabled = false;

        if (enableColliderAfterFade && objectCollider != null)
        {
            objectCollider.enabled = false;
        }
    }

    private void Start()
    {
        StartCoroutine(WaitAndFadeIn());
    }

    private IEnumerator WaitAndFadeIn()
    {
        // 1. Wait for the initial delay
        yield return new WaitForSeconds(delayBeforeFade);

        // 2. Enable the renderer right as the fade begins
        objectRenderer.enabled = true;

        Color currentColor = objectMaterial.color;
        float elapsedTime = 0f;

        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float newAlpha = Mathf.Lerp(0f, targetAlpha, elapsedTime / fadeDuration);
            
            objectMaterial.color = new Color(currentColor.r, currentColor.g, currentColor.b, newAlpha);
            yield return null;
        }

        // Ensure it hits the exact target alpha at the end
        objectMaterial.color = new Color(currentColor.r, currentColor.g, currentColor.b, targetAlpha);

        // 3. Re-enable physical collisions once fully visible
        if (enableColliderAfterFade && objectCollider != null)
        {
            objectCollider.enabled = true;
        }
    }

    private void OnDestroy()
    {
        // Clean up the instantiated material to prevent memory leaks
        if (objectMaterial != null)
        {
            Destroy(objectMaterial);
        }
    }
}