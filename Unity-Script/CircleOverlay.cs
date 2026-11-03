using DataSaver;
using UnityEngine;
using UnityEngine.UI;

public class CircleOverlay : MonoBehaviour
{
    [Header("References")]
    public Canvas overlayCanvas;        // Screen Space - Overlay
    public UICircle circlePrefab;       // Prefab with the UICircle component

    void Reset()
    {
        // Auto-create a Canvas if missing
        if (!overlayCanvas)
        {
            var go = new GameObject("OverlayCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            overlayCanvas = go.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // get resolution from Game view
            scaler.referenceResolution =  new Vector2(Screen.width, Screen.height);
        }
    }

    /// <summary>
    /// Draw a circle at screen pixel coords (x,y).
    /// </summary>
    public UICircle DrawCircle(float x, float y, float radiusPx, float thicknessPx, Color color, int segments = 96)
    {
        if (!overlayCanvas || !circlePrefab)
        {
            Debug.LogError("CircleOverlay: Assign overlayCanvas and circlePrefab (with UICircle).");
            return null;
        }

        var circle = Instantiate(circlePrefab, overlayCanvas.transform);
        var rt = (RectTransform)circle.transform;

        // Screen Space – Overlay: anchoredPosition is in pixels from canvas center by default
        // Use pivot = (0.5, 0.5) and set position from bottom-left:
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);

        circle.radius = radiusPx;
        circle.thickness = thicknessPx;
        circle.segments = Mathf.Clamp(segments, 8, 256);
        circle.color = color;
        circle.Refresh();

        return circle;
    }

    /// <summary>
    /// Move an existing circle to new pixel coords.
    /// </summary>
    public void MoveCircle(UICircle circle, float x, float y)
    {
        if (!circle) return;
        var rt = (RectTransform)circle.transform;
        rt.anchoredPosition = new Vector2(x, y);
    }
}
