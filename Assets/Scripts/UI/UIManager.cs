using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI scannedPartNumberText;
    [SerializeField] private TextMeshProUGUI productNameText;
    [SerializeField] private TextMeshProUGUI dimensionsText;
    [SerializeField] private GameObject productInfoPanel;

    [Header("Data Source")]
    [SerializeField] private ProductCatalog catalog;

    void Start()
    {
        if (productInfoPanel != null)
        {
            productInfoPanel.SetActive(true); // Panel is now always active
        }
        ClearAllFields();
    }

    /// <summary>
    /// This method now correctly updates all fields as requested.
    /// </summary>
    public void UpdateProductInfo(string rawOcrResult)
    {
        // 1. Clean the result for lookup
        string cleanedPartNumber = rawOcrResult.Replace("unk", "").Trim();

        // 2. Always display the cleaned text that was scanned
        scannedPartNumberText.text = $"Scanned: {cleanedPartNumber}";

        // 3. Try to find the product in the catalog
        ProductInfo product = catalog.GetProductInfo(cleanedPartNumber);

        if (product != null)
        {
            // --- Product was found ---
            productNameText.text = $"Product: {product.ProductName}";
            dimensionsText.text = $"Dimensions: {product.Dimensions}";
        }
        else
        {
            // --- Product was NOT found ---
            productNameText.text = "Product: Not Found in Catalog";
            dimensionsText.text = "Dimensions: ---";
        }
    }

    /// <summary>
    /// Clears all the text fields, now renamed to match your script.
    /// </summary>
    public void ClearAllFields()
    {
        scannedPartNumberText.text = "Capture a part number to begin.";
        productNameText.text = "";
        dimensionsText.text = "";
    }
}

