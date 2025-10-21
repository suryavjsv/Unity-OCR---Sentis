using System.Collections.Generic;
using UnityEngine;

// This class now defines the structure for a product.
public class ProductInfo
{
    public string PartNumber { get; set; }
    public string ProductName { get; set; }
    public string Dimensions { get; set; }
}

public class ProductCatalog : MonoBehaviour
{
    private Dictionary<string, ProductInfo> productDatabase = new Dictionary<string, ProductInfo>();

    void Awake()
    {
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
      // Product 1
        productDatabase.Add("A10132412A009", new ProductInfo
        {
            PartNumber = "A10132412A009",
            ProductName = "Assembly, FRP, 13\"X24\"X12\"",
            Dimensions = "13\"Width x 24\"Length x 12\"Height"
        });

        // Product 2
        productDatabase.Add("PG4872BA48BA", new ProductInfo
        {
            PartNumber = "PG4872BA48BA",
            ProductName = "BOX, POLYMER CONCRETE 48\"X72\"X48\"",
            Dimensions = "48\"Width x 72\"Length x 48\"Height"
        });

        // Product 3
        productDatabase.Add("PD1118BA12", new ProductInfo
        {
            PartNumber = "PD1118BA12",
            ProductName = "BOX, POLYMER CONCRETE 11\"X18\"X12\"",
            Dimensions = "11\"Width x 18\"Length x 12\"Height"
        });

        Debug.Log($"Product catalog initialized with {productDatabase.Count} items.");
    }

    /// <summary>
    /// Looks up a product. Name changed to match your original script.
    /// </summary>
    public ProductInfo GetProductInfo(string partNumber)
    {
        if (productDatabase.ContainsKey(partNumber))
        {
            return productDatabase[partNumber];
        }
        return null;
    }
}

