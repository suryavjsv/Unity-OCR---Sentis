using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class ImageCropper : MonoBehaviour, IDragHandler
{
    [SerializeField] private RawImage imageToCrop; // The large image you captured
    [SerializeField] private RectTransform cropBox; // The draggable/resizable box
    [SerializeField] private RectTransform[] cornerHandles; // 4 handles (TL, TR, BL, BR)

    private RectTransform _panelRect;
    private Vector2 _minSize = new Vector2(100, 50); // Min crop size in pixels
    private int _currentHandleIndex = -1;
    
    // Store the opposite corner's position during resize
    private Vector2 _oppositeCorner;

    void Start()
    {
        // **FIX:** The _panelRect should be the CROPBOX'S parent (FullCapturedImage)
        _panelRect = transform.parent.GetComponent<RectTransform>();
        if (_panelRect == null)
        {
            Debug.LogError("ImageCropper's parent must have a RectTransform (e.g., FullCapturedImage).");
        }

        // Add event listeners to the handles
        for (int i = 0; i < cornerHandles.Length; i++)
        {
            int index = i; // Local copy for the listener
            var trigger = cornerHandles[i].gameObject.AddComponent<EventTrigger>();

            // Start Drag (Resize)
            var entryBeginDrag = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            entryBeginDrag.callback.AddListener((data) => OnHandleBeginDrag(index, (PointerEventData)data));
            trigger.triggers.Add(entryBeginDrag);

            // Dragging (Resize)
            var entryDrag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            entryDrag.callback.AddListener((data) => OnHandleDrag((PointerEventData)data));
            trigger.triggers.Add(entryDrag);
            
            // End Drag (Resize)
            var entryEndDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            entryEndDrag.callback.AddListener((data) => OnHandleEndDrag());
            trigger.triggers.Add(entryEndDrag);
        }
    }

    public void SetImageToCrop(Texture2D texture)
    {
        imageToCrop.texture = texture;
        var fitter = imageToCrop.GetComponent<AspectRatioFitter>();
        if (fitter)
        {
            fitter.aspectRatio = (float)texture.width / texture.height;
        }
        ResetCropBox();
    }

    // Called when user starts dragging a corner handle
    private void OnHandleBeginDrag(int index, PointerEventData eventData)
    {
        _currentHandleIndex = index;

        // Get the world position of the opposite corner
        // 0=TL, 1=TR, 2=BL, 3=BR
        int oppositeIndex = -1;
        if (index == 0) oppositeIndex = 3;
        else if (index == 1) oppositeIndex = 2;
        else if (index == 2) oppositeIndex = 1;
        else if (index == 3) oppositeIndex = 0;

        // Convert opposite corner's world position to local position within the panel
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _panelRect, 
            RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, cornerHandles[oppositeIndex].position), 
            eventData.pressEventCamera, 
            out _oppositeCorner
        );
    }
    
    // Called when user ends dragging a handle
    private void OnHandleEndDrag()
    {
        _currentHandleIndex = -1;
    }

    // Called when user drags the main crop box
    public void OnDrag(PointerEventData eventData)
    {
        if (_currentHandleIndex != -1) return; // Don't drag box if resizing
        
        cropBox.anchoredPosition += eventData.delta / _panelRect.lossyScale.x;
        ClampBoxToParent(cropBox, _panelRect.rect);
    }

    // Called when user drags a corner handle
    private void OnHandleDrag(PointerEventData eventData)
    {
        if (_currentHandleIndex == -1) return;

        Vector2 mousePos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_panelRect, eventData.position, eventData.pressEventCamera, out mousePos);

        Rect parentRect = _panelRect.rect;
        // Clamp mouse position to be inside the parent image
        mousePos.x = Mathf.Clamp(mousePos.x, parentRect.xMin, parentRect.xMax);
        mousePos.y = Mathf.Clamp(mousePos.y, parentRect.yMin, parentRect.yMax);

        float newWidth = Mathf.Abs(mousePos.x - _oppositeCorner.x);
        float newHeight = Mathf.Abs(mousePos.y - _oppositeCorner.y);

        // Enforce minimum size
        if (newWidth < _minSize.x) newWidth = _minSize.x;
        if (newHeight < _minSize.y) newHeight = _minSize.y;

        // Calculate new center position
        float newX = (mousePos.x + _oppositeCorner.x) / 2;
        float newY = (mousePos.y + _oppositeCorner.y) / 2;

        cropBox.anchoredPosition = new Vector2(newX, newY);
        cropBox.sizeDelta = new Vector2(newWidth, newHeight);
    }

    private void ClampBoxToParent(RectTransform box, Rect parentRect)
    {
        Vector2 pos = box.anchoredPosition;
        Vector2 halfSize = box.sizeDelta / 2;

        pos.x = Mathf.Clamp(pos.x, parentRect.xMin + halfSize.x, parentRect.xMax - halfSize.x);
        pos.y = Mathf.Clamp(pos.y, parentRect.yMin + halfSize.y, parentRect.yMax - halfSize.y);
        
        box.anchoredPosition = pos;
    }

    public Texture2D GetCroppedTexture()
    {
        Rect cropRect = GetNormalizedCropRect(imageToCrop, cropBox);
        Texture2D fullTexture = (Texture2D)imageToCrop.texture;

        int x = Mathf.FloorToInt(cropRect.x * fullTexture.width);
        int y = Mathf.FloorToInt(cropRect.y * fullTexture.height);
        int w = Mathf.FloorToInt(cropRect.width * fullTexture.width);
        int h = Mathf.FloorToInt(cropRect.height * fullTexture.height);

        if (w <= 0 || h <= 0)
        {
            Debug.LogError("Crop has zero width or height!");
            return null;
        }

        Color[] pixels = fullTexture.GetPixels(x, y, w, h);
        Texture2D croppedTexture = new Texture2D(w, h, TextureFormat.RGB24, false);
        croppedTexture.SetPixels(pixels);
        croppedTexture.Apply();

        return croppedTexture;
    }
    
    private Rect GetNormalizedCropRect(RawImage image, RectTransform cropBox)
    {
        Rect imageRect = image.rectTransform.rect;
        Vector2 cropPos = cropBox.anchoredPosition;
        Vector2 cropSize = cropBox.sizeDelta;
        
        float x = (cropPos.x - cropSize.x / 2 + imageRect.width / 2) / imageRect.width;
        float y = (cropPos.y - cropSize.y / 2 + imageRect.height / 2) / imageRect.height;
        float w = cropSize.x / imageRect.width;
        float h = cropSize.y / imageRect.height;

        return new Rect(x, y, w, h);
    }
    
    public void ResetCropBox()
    {
        cropBox.anchoredPosition = Vector2.zero;
        cropBox.sizeDelta = new Vector2(400, 100);
    }
}