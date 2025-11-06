using UnityEngine;
using UnityEngine.UI;
using System.Collections;

[RequireComponent(typeof(RawImage), typeof(AspectRatioFitter))]
public class LiveCameraFeed : MonoBehaviour
{
    // Assign this in the Inspector
    [SerializeField] private SceneFlowManager sceneFlowManager; 
    
    // **NEW: Add the Zoom Slider**
    [Header("Zoom")]
    [SerializeField] private Slider zoomSlider;
    [SerializeField] [Range(1f, 8f)] private float maxZoom = 4f;

    private WebCamTexture webcamTexture;
    private RawImage cameraPreview;
    private AspectRatioFitter fitter;
    private bool camSetupComplete = false;
    private float _currentZoom = 1f; // Private variable to store the zoom level

    void Start()
    {
        cameraPreview = GetComponent<RawImage>();
        fitter = GetComponent<AspectRatioFitter>();
        StartCoroutine(InitializeCamera());
    }

    private IEnumerator InitializeCamera()
    {
        #if UNITY_IOS || UNITY_ANDROID
        yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            Debug.LogError("❌ Camera permission denied by user.");
            yield break;
        }
        #endif

        var devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Debug.LogError("❌ No camera devices found.");
            yield break;
        }
        
        #if UNITY_EDITOR
            webcamTexture = new WebCamTexture(1280, 720, 30);
        #else
            webcamTexture = new WebCamTexture(devices[0].name, 1920, 1080, 30);
        #endif
        
        cameraPreview.texture = webcamTexture;
        webcamTexture.Play();
        Debug.Log("📷 Starting camera...");

        yield return new WaitUntil(() => webcamTexture.isPlaying && webcamTexture.width > 100);
        Debug.Log($"📷 Camera running: {webcamTexture.width}x{webcamTexture.height}");
        
        // **NEW: Setup zoom AFTER camera is running**
        SetupZoomSlider();
        
        // Apply initial orientation and zoom
        ApplyCameraOrientation();
        camSetupComplete = true;
    }

    // **NEW: Method to setup the slider**
    private void SetupZoomSlider()
    {
        if (zoomSlider != null)
        {
            zoomSlider.minValue = 1f;
            zoomSlider.maxValue = maxZoom;
            zoomSlider.value = 1f;
            _currentZoom = 1f;
            
            // Add a listener that calls OnZoomChanged
            zoomSlider.onValueChanged.AddListener(OnZoomChanged);
        }
        else
        {
            Debug.LogWarning("Zoom Slider is not assigned in the Inspector for LiveCameraFeed.");
        }
    }

    // **NEW: This method is called by the slider**
    public void OnZoomChanged(float zoom)
    {
        _currentZoom = zoom;
        // Re-apply orientation and scale every time zoom changes
        ApplyCameraOrientation(); 
    }

    private void ApplyCameraOrientation()
    {
        float cameraRatio = (float)webcamTexture.width / (float)webcamTexture.height;
        
        #if UNITY_IOS || UNITY_ANDROID
            bool isPortrait = webcamTexture.videoRotationAngle == 90 || webcamTexture.videoRotationAngle == 270;
            fitter.aspectRatio = isPortrait ? (1f / cameraRatio) : cameraRatio;
        #else
            fitter.aspectRatio = cameraRatio;
        #endif
        
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        
        // **MODIFIED: This now includes the _currentZoom value**
        #if UNITY_IOS || UNITY_ANDROID
            // On mobile, scale *both* X and Y for zoom
            float mirrorFix = webcamTexture.videoVerticallyMirrored ? -1f : 1f;
            cameraPreview.transform.localScale = new Vector3(_currentZoom, _currentZoom * mirrorFix, 1f);
            cameraPreview.transform.localEulerAngles = new Vector3(0, 0, -webcamTexture.videoRotationAngle);
        #else // UNITY_EDITOR
            // In editor, scale X and Y, but also apply mirror fix
            float mirrorFix = webcamTexture.videoVerticallyMirrored ? -1f : 1f;
            cameraPreview.transform.localScale = new Vector3(_currentZoom * mirrorFix, _currentZoom, 1f);
            cameraPreview.transform.localEulerAngles = Vector3.zero;
        #endif
    }

    // This method is called by the "Capture" button in SceneFlowManager
    public Texture2D CaptureFullTexture()
    {
        if (!camSetupComplete) return null;
        
        // **IMPORTANT:** This grabs the FULL, UN-ZOOMED image.
        // The zoom is only visual, allowing the user to aim.
        Texture2D fullImage = new Texture2D(webcamTexture.width, webcamTexture.height, TextureFormat.RGB24, false);
        fullImage.SetPixels(webcamTexture.GetPixels());
        fullImage.Apply();

        #if UNITY_IOS || UNITY_ANDROID
        // Fix rotation *after* capture
        if (webcamTexture.videoRotationAngle != 0)
        {
            Texture2D rotatedImage = RotateTexture(fullImage, webcamTexture.videoRotationAngle);
            Destroy(fullImage); // Destroy original
            fullImage = rotatedImage; // Use the rotated one
        }
        #endif
        
        return fullImage;
    }

    // Helper function to rotate the texture
    Texture2D RotateTexture(Texture2D originalTexture, int angle)
    {
        bool clockwise = (angle == 90);
        
        int width = originalTexture.width;
        int height = originalTexture.height;
        
        Texture2D rotated = new Texture2D(height, width); // Swapped dimensions
        Color32[] originalPixels = originalTexture.GetPixels32();
        Color32[] rotatedPixels = new Color32[originalPixels.Length];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i_original = y * width + x;
                int i_rotated;

                if (clockwise) // 90 degrees
                    i_rotated = (width - 1 - x) * height + y;
                else // 270 degrees
                    i_rotated = x * height + (height - 1 - y);
                
                rotatedPixels[i_rotated] = originalPixels[i_original];
            }
        }
        rotated.SetPixels32(rotatedPixels);
        rotated.Apply();
        return rotated;
    }

    void OnDestroy()
    {
        if (webcamTexture != null && webcamTexture.isPlaying) webcamTexture.Stop();
    }
}