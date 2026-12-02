using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class DisappearAfterDelay : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Total time in seconds before the object completely disappears.")]
    [SerializeField] private float totalDelayInSeconds = 5f;
    
    [Tooltip("How long the fade-out animation takes at the end.")]
    [SerializeField] private float fadeDuration = 2f;

    [Header("Behavior")]
    [Tooltip("If true, permanently destroys the object. If false, just deactivates it.")]
    [SerializeField] private bool destroyObject = false;

    private Material objectMaterial;

    private void Start()
    {
        // Grab a unique instance of the material so we don't fade other objects sharing it
        objectMaterial = GetComponent<Renderer>().material;
        StartCoroutine(FadeAndDisappear());
    }

    private IEnumerator FadeAndDisappear()
    {
        // 1. Wait until it's time to start fading (e.g., 20s - 2s = 18s wait)
        float waitTime = Mathf.Max(0f, totalDelayInSeconds - fadeDuration);
        yield return new WaitForSeconds(waitTime);

        // 2. Smoothly fade out the alpha over fadeDuration
        Color startColor = objectMaterial.color;
        float elapsedTime = 0f;

        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float newAlpha = Mathf.Lerp(startColor.a, 0f, elapsedTime / fadeDuration);
            
            objectMaterial.color = new Color(startColor.r, startColor.g, startColor.b, newAlpha);
            yield return null; // Wait for the next frame
        }

        // Ensure alpha is strictly 0 at the end
        objectMaterial.color = new Color(startColor.r, startColor.g, startColor.b, 0f);

        // 3. Deactivate or destroy the object
        if (destroyObject)
        {
            Destroy(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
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