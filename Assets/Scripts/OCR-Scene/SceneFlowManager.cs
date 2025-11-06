using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SceneFlowManager : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject cameraPanel;
    [SerializeField] private GameObject cropPanel;
    [SerializeField] private GameObject resultPanel;

    [Header("Core Components")]
    [SerializeField] private LiveCameraFeed cameraFeed;
    [SerializeField] private ImageCropper imageCropper;
    [SerializeField] private OCRSentisReader ocrReader; // Your existing OCR script

    [Header("Buttons")]
    [SerializeField] private Button captureButton;
    [SerializeField] private Button submitCropButton;
    [SerializeField] private Button runOcrButton;
    [SerializeField] private Button startOverButton;

    [Header("Result UI")]
    [SerializeField] private TextMeshProUGUI ocrResultText;
    [SerializeField] private RawImage finalCroppedImagePreview;

    private Texture2D _fullCapturedImage;
    private Texture2D _finalCroppedImage;

    // This enum defines the different UI states
    private enum AppState { Camera, Crop, Result }

    void Start()
    {
        // Add listeners for all workflow buttons
        captureButton.onClick.AddListener(OnCapturePressed);
        submitCropButton.onClick.AddListener(OnSubmitCropPressed);
        runOcrButton.onClick.AddListener(OnRunOCRPressed);
        startOverButton.onClick.AddListener(OnStartOverPressed);

        // Start in the camera state
        GoToState(AppState.Camera);
    }

    private void GoToState(AppState state)
    {
        cameraPanel.SetActive(state == AppState.Camera);
        cropPanel.SetActive(state == AppState.Crop);
        resultPanel.SetActive(state == AppState.Result);
    }

    // 1. Called by the "Capture" button
    private void OnCapturePressed()
    {
        _fullCapturedImage = cameraFeed.CaptureFullTexture();
        if (_fullCapturedImage != null)
        {
            imageCropper.SetImageToCrop(_fullCapturedImage);
            GoToState(AppState.Crop);
        }
    }

    // 2. Called by the "Submit Crop" button
    public void OnSubmitCropPressed()
    {
        if (_fullCapturedImage == null) return;
        
        // Get the manually cropped texture from the cropper
        _finalCroppedImage = imageCropper.GetCroppedTexture();
        if (_finalCroppedImage == null)
        {
            Debug.LogError("Cropping returned null.");
            return;
        }
        
        // **--- THIS IS THE FIX ---**
        
        // 1. Assign the texture
        finalCroppedImagePreview.texture = _finalCroppedImage;
        
        // 2. Get the AspectRatioFitter on the preview image
        AspectRatioFitter fitter = finalCroppedImagePreview.GetComponent<AspectRatioFitter>();
        if (fitter == null)
        {
            // Add one if it doesn't exist
            fitter = finalCroppedImagePreview.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        }
        
        // 3. Set the aspect ratio to match the new texture's resolution
        fitter.aspectRatio = (float)_finalCroppedImage.width / (float)_finalCroppedImage.height;
        
        // **--- END OF FIX ---**

        ocrResultText.text = "Ready to Scan.";
        GoToState(AppState.Result);
    }

    // 3. Called by the "Run OCR" button
    public void OnRunOCRPressed()
    {
        if (_finalCroppedImage == null)
        {
            ocrResultText.text = "Error: No cropped image.";
            return;
        }
        
        ocrResultText.text = "Scanning...";
        
        // Run the OCR on the final, user-cropped image
        string ocrResult = ocrReader.RunOCRAndGetString(_finalCroppedImage);
        
        ocrResultText.text = $"Scanned: {ocrResult}";
    }

    // 4. Called by the "Start Over" button
    public void OnStartOverPressed()
    {
        // Clean up textures
        if (_fullCapturedImage != null) Destroy(_fullCapturedImage);
        if (_finalCroppedImage != null) Destroy(_finalCroppedImage);
        
        _fullCapturedImage = null;
        _finalCroppedImage = null;
        
        ocrResultText.text = "";
        imageCropper.ResetCropBox(); // Reset crop box for next time
        GoToState(AppState.Camera);
    }
}