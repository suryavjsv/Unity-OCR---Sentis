using System;
using System.Linq;
using UnityEngine;
using Unity.Sentis;
using TMPro;
using System.Collections.Generic; // Added for List

// No longer needs direct UI access
// using UnityEngine.UI; 

public class OCRSentisReader : MonoBehaviour
{
    [Header("Model")]
    public ModelAsset ocrModelAsset;

    [Header("Settings")]
    public int targetH = 48;
    public int targetWMax = 320;

    [Header("Preprocessing")]
    public bool useBGR = true;
    public bool normalize01 = false; // **IMPORTANT: We found this worked best**
    public bool grayscale = false;

    private Model model;
    private Worker worker;
    private string[] charDict;

    void Start()
    {
        LoadDictionary();
        
        try
        {
            model = ModelLoader.Load(ocrModelAsset);
            worker = new Worker(model, BackendType.GPUCompute);
            Debug.Log($"✅ Sentis worker ready ({worker.backendType})");
        }
        catch (Exception e)
        {
            Debug.LogError("❌ Model load failed: " + e.Message);
            return;
        }

        ProbeOnceForShapes();
    }

    // **MODIFIED: This method now returns the recognized string.**
    public string RunOCRAndGetString(Texture2D source)
    {
        if (worker == null || source == null)
        {
            Debug.LogError("❌ Worker or source image missing");
            return "[ERROR]";
        }

        int targetW = Mathf.Clamp(Mathf.RoundToInt(source.width * (targetH / (float)source.height)), 8, targetWMax);
        var rt = RenderTexture.GetTemporary(targetW, targetH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(source, rt);

        Texture2D resized = new Texture2D(targetW, targetH, TextureFormat.RGB24, false, true);
        RenderTexture.active = rt;
        resized.ReadPixels(new Rect(0, 0, targetW, targetH), 0, 0);
        resized.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);

        using var input = BuildInput(resized, useBGR, normalize01, grayscale);
        Destroy(resized);
        
        if (input == null) return "[INPUT TENSOR FAILED]";
        
        worker.Schedule(input);
        // **CORRECTED: Removed boolean argument from PeekOutput**
        using var outAny = worker.PeekOutput();
        using var outCpu = (Tensor<float>)outAny.ReadbackAndClone();

        string bestText = DecodeCTCWithBlank(outCpu, out float bestConf);
        string note = $"BGR:{(useBGR ? "T" : "F")} Norm01:{(normalize01 ? "T" : "F")} Gray:{(grayscale ? "T" : "F")}";
        
        string cleanResult = bestText.Replace("\n", "").Replace("\r", "").Trim();
        Debug.Log($"🔤 OCR: {cleanResult} ({bestConf * 100f:F1}%) 🔧[{note}]");

        // **Return the final, cleaned string**
        return cleanResult;
    }
    
    // Your existing LoadDictionary, BuildInput, DecodeCTCWithBlank, ProbeOnceForShapes, and OnDestroy methods remain unchanged.
    // ... Paste them here ...
    void LoadDictionary()
    {
        TextAsset dictFile = Resources.Load<TextAsset>("en_dict");
        if (dictFile == null)
        {
            Debug.LogError("❌ Missing dictionary at Resources/en_dict.txt");
            return;
        }
        charDict = dictFile.text.Split('\n')
                                .Select(l => l.TrimEnd('\r'))
                                .Where(l => !string.IsNullOrEmpty(l))
                                .ToArray();
        Debug.Log($"✅ Dictionary loaded. Actual character count: {charDict.Length}");
    }

    Tensor<float> BuildInput(Texture2D tex, bool useBGR, bool normalize01, bool grayscale)
    {
        if (tex == null) return null;
        int H = tex.height;
        int W = tex.width;
        Color32[] pixels;
        try { pixels = tex.GetPixels32(); }
        catch (UnityException e) { Debug.LogError($"Error getting pixels: {e.Message}"); return null; }
        if (pixels == null || pixels.Length != W * H) { Debug.LogError($"Error getting pixels: Array is null or wrong size."); return null; }

        var t = new Tensor<float>(new TensorShape(1, 3, H, W));
        float mean = 0.5f;
        float std = 0.5f;

        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                int pixelIndex = y * W + x;
                Color32 c32 = pixels[pixelIndex];
                float r = c32.r, g = c32.g, b = c32.b;
                if (grayscale) { float gray = (0.299f * r + 0.587f * g + 0.114f * b); r = g = b = gray; }
                if (normalize01) { r /= 255f; g /= 255f; b /= 255f; }
                else { r = (r / 255f - mean) / std; g = (g / 255f - mean) / std; b = (b / 255f - mean) / std; }

                int tensorY = H - 1 - y;
                if (useBGR) { t[0, 0, tensorY, x] = b; t[0, 1, tensorY, x] = g; t[0, 2, tensorY, x] = r; }
                else { t[0, 0, tensorY, x] = r; t[0, 1, tensorY, x] = g; t[0, 2, tensorY, x] = b; }
            }
        }
        return t;
    }
    
    string DecodeCTCWithBlank(Tensor<float> outCpu, out float avgConf)
    {
        const int blankIndex = 0;
        if (outCpu.shape[2] != charDict.Length + 1)
        {
            Debug.LogError($"❌ Dict mismatch: Model classes ({outCpu.shape[2]}) vs Dict size ({charDict.Length}) + 1.");
            avgConf = 0f;
            return "DICT_ERROR";
        }
        
        float[] data;
        try { data = outCpu.DownloadToArray(); }
        catch (Exception e) { Debug.LogError($"Error downloading tensor data: {e.Message}"); avgConf = 0f; return "TENSOR_READ_ERROR"; }
        
        int T = outCpu.shape[1];
        int C = outCpu.shape[2];
        var picks = new List<int>();
        var confs = new List<float>();
        int prev = -1;

        for (int t = 0; t < T; t++)
        {
            int baseIdx = t * C;
            float maxLogit = float.MinValue;
            int bestClassIndex = 0;
            for (int c = 0; c < C; c++) { if (data[baseIdx + c] > maxLogit) { maxLogit = data[baseIdx + c]; bestClassIndex = c; } }
            
            float sumExp = 0f;
            for (int c = 0; c < C; c++) { sumExp += Mathf.Exp(data[baseIdx + c] - maxLogit); }
            float bestProb = Mathf.Exp(data[baseIdx + bestClassIndex] - maxLogit) / sumExp;
            
            if (bestClassIndex != blankIndex && bestClassIndex != prev)
            {
                int dictIdx = bestClassIndex - 1;
                if (dictIdx >= 0 && dictIdx < charDict.Length) { picks.Add(dictIdx); confs.Add(bestProb); }
            }
            prev = bestClassIndex;
        }

        avgConf = confs.Count > 0 ? confs.Average() : 0f;
        var builder = new System.Text.StringBuilder();
        foreach (int pick in picks) { if (pick >= 0 && pick < charDict.Length) builder.Append(charDict[pick]); }
        return builder.ToString();
    }

    void ProbeOnceForShapes()
    {
        if (model == null || worker == null || charDict == null || charDict.Length == 0) return;
        try
        {
            using var dummy = new Tensor<float>(new TensorShape(1, 3, targetH, targetWMax));
            worker.Schedule(dummy);
            // **CORRECTED: Removed boolean argument from PeekOutput**
            using var outAny = worker.PeekOutput();
            using var outCpu = (Tensor<float>)outAny.ReadbackAndClone();
            int C = outCpu.shape[2];
            if (C == charDict.Length + 1) Debug.Log($"✅ Dict aligned (Model Classes={C}, Dict Size={charDict.Length} + 1 Blank)");
            else Debug.LogError($"❌ Dict mismatch: Model Classes={C}, expected Dict Size ({charDict.Length}) + 1.");
        }
        catch (Exception e) { Debug.LogWarning($"Probe failed: {e.Message}"); }
    }

    void OnDestroy() { worker?.Dispose(); }
}

