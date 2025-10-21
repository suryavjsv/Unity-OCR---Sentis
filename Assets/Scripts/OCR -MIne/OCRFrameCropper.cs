using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class OCRFrameCropper : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private RawImage cameraPreview;
    [SerializeField] private RectTransform ocrFrameBorder;
    [SerializeField] private Button captureButton;
    [SerializeField] private Button runOCRButton;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("OCR & Data Logic")]
    [SerializeField] private OCRSentisReader ocrReader;
    [SerializeField] private UIManager uiManager;

    private WebCamTexture webcamTexture;
    private Texture2D lastCropped;
    private bool camSetupComplete = false;

    void Start()
    {
        cameraPreview.enabled = false;
        StartCoroutine(InitializeCamera());
    }

    private IEnumerator InitializeCamera()
    {
#if UNITY_IOS || UNITY_ANDROID
        yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            Log("❌ Camera permission denied by user.");
            yield break;
        }
#endif

        var devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Log("❌ No camera devices found.");
            yield break;
        }

#if UNITY_EDITOR
        webcamTexture = new WebCamTexture(1280, 720, 30);
#else
            webcamTexture = new WebCamTexture(devices[0].name, 1920, 1080, 30);
#endif

        cameraPreview.texture = webcamTexture;
        webcamTexture.Play();
        Log("📷 Starting camera...");

        yield return new WaitUntil(() => webcamTexture.isPlaying && webcamTexture.width > 100);

        Log($"📷 Camera running: {webcamTexture.width}x{webcamTexture.height}");

        ApplyCameraOrientation();

        cameraPreview.enabled = true;
        camSetupComplete = true;

        captureButton.onClick.AddListener(CaptureOCRWindow);
        runOCRButton.onClick.AddListener(RunOCRNow);
        runOCRButton.interactable = false;
    }

    private void ApplyCameraOrientation()
    {
        float cameraRatio = (float)webcamTexture.width / (float)webcamTexture.height;
        var fitter = cameraPreview.GetComponent<AspectRatioFitter>();
        if (fitter == null) fitter = cameraPreview.gameObject.AddComponent<AspectRatioFitter>();

#if UNITY_IOS || UNITY_ANDROID
        if (webcamTexture.videoRotationAngle == 90 || webcamTexture.videoRotationAngle == 270)
        {
            fitter.aspectRatio = 1f / cameraRatio;
        }
        else
        {
            fitter.aspectRatio = cameraRatio;
        }
#else
            fitter.aspectRatio = cameraRatio;
#endif

        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

#if UNITY_IOS || UNITY_ANDROID
        cameraPreview.transform.localScale = new Vector3(1f, webcamTexture.videoVerticallyMirrored ? -1f : 1f, 1f);
        cameraPreview.transform.localEulerAngles = new Vector3(0, 0, -webcamTexture.videoRotationAngle);
#else // UNITY_EDITOR
            cameraPreview.transform.localScale = new Vector3(webcamTexture.videoVerticallyMirrored ? -1f : 1f, 1f, 1f);
            cameraPreview.transform.localEulerAngles = Vector3.zero;
#endif
    }

    void OnDestroy()
    {
        if (webcamTexture != null && webcamTexture.isPlaying) webcamTexture.Stop();
        if (lastCropped != null) Destroy(lastCropped);
    }

    void Log(string msg)
    {
        if (statusText != null) statusText.text = msg;
        Debug.Log(msg);
    }

    void CaptureOCRWindow()
    {
        if (!camSetupComplete) { Log("⚠️ Camera not ready."); return; }
        if (uiManager != null) uiManager.ClearAllFields();
        if (lastCropped != null) { Destroy(lastCropped); }

        if (!TryCropFromPreview(out lastCropped))
        {
            Log("❌ Crop failed. Check console for details.");
            runOCRButton.interactable = false;
            return;
        }
        string path = Path.Combine(Application.persistentDataPath, "ocr_crop.png");
        File.WriteAllBytes(path, lastCropped.EncodeToPNG());
        Log($"📸 Cropped region saved ({lastCropped.width}x{lastCropped.height})");
        runOCRButton.interactable = true;
    }

    void RunOCRNow()
    {
        if (lastCropped == null) { Log("⚠️ No cropped image. Tap CAPTURE first."); return; }
        runOCRButton.interactable = false;
        string ocrResult = ocrReader.RunOCRAndGetString(lastCropped);
        if (uiManager != null)
        {
            uiManager.UpdateProductInfo(ocrResult);
        }
        else
        {
            Log($"Result (no UI Manager): {ocrResult}");
        }
        runOCRButton.interactable = true;
    }

    // **FINAL, UNIFIED CROPPING METHOD**
    bool TryCropFromPreview(out Texture2D result)
    {
        result = null;
        var previewRect = cameraPreview.rectTransform.rect;
        var frameRect = ocrFrameBorder.rect;
        var frameAnchors = ocrFrameBorder.anchoredPosition;

        // Calculate the frame's position and size relative to the preview's center
        float frameX = (previewRect.width / 2) + frameAnchors.x - (frameRect.width / 2);
        float frameY = (previewRect.height / 2) + frameAnchors.y - (frameRect.height / 2);

        // Normalize these coordinates (0-1 range)
        float normalizedX = frameX / previewRect.width;
        float normalizedY = frameY / previewRect.height;
        float normalizedW = frameRect.width / previewRect.width;
        float normalizedH = frameRect.height / previewRect.height;

        int texWidth = webcamTexture.width;
        int texHeight = webcamTexture.height;

        int x, y, w, h;

#if UNITY_IOS || UNITY_ANDROID
        // Handle iOS orientation and mirroring correctly
        switch (webcamTexture.videoRotationAngle)
        {
            case 90:
                x = (int)((1f - (normalizedY + normalizedH)) * texWidth);
                y = (int)(normalizedX * texHeight);
                w = (int)(normalizedH * texWidth);
                h = (int)(normalizedW * texHeight);
                break;

            case 270:
                x = (int)(normalizedY * texWidth);
                y = (int)((1f - (normalizedX + normalizedW)) * texHeight);
                w = (int)(normalizedH * texWidth);
                h = (int)(normalizedW * texHeight);
                break;

            case 180:
                x = (int)((1f - (normalizedX + normalizedW)) * texWidth);
                y = (int)((1f - (normalizedY + normalizedH)) * texHeight);
                w = (int)(normalizedW * texWidth);
                h = (int)(normalizedH * texHeight);
                break;

            default: // 0 degrees
                x = (int)(normalizedX * texWidth);
                y = (int)((1f - (normalizedY + normalizedH)) * texHeight);
                w = (int)(normalizedW * texWidth);
                h = (int)(normalizedH * texHeight);
                break;
        }
#else
    x = (int)(normalizedX * texWidth);
    y = (int)((1f - (normalizedY + normalizedH)) * texHeight);
    w = (int)(normalizedW * texWidth);
    h = (int)(normalizedH * texHeight);
#endif


        if (w <= 0 || h <= 0)
        {
            Debug.LogError($"Invalid crop dimensions: W={w}, H={h}");
            return false;
        }

        try
        {
            result = new Texture2D(w, h, TextureFormat.RGB24, false);
            Color[] pixels = webcamTexture.GetPixels(x, y, w, h);
            result.SetPixels(pixels);
            result.Apply();
        }
        catch (Exception e)
        {
            Debug.LogError($"❌ GetPixels failed: {e.Message} | Crop rect: x={x} y={y} w={w} h={h} on tex {texWidth}x{texHeight}");
            return false;
        }

        return true;
    }
}

