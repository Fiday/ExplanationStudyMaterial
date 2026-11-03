using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class UICircle : Graphic
{
    [Range(3, 256)] public int segments = 96;
    [Min(0f)] public float radius = 40f;          // in pixels
    [Min(0f)] public float thickness = 4f;        // ring thickness in pixels

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float outer = radius + thickness * 0.5f;
        float inner = Mathf.Max(0.01f, radius - thickness * 0.5f);

        // Ensure rect is big enough (helps with hit testing & culling)
        float size = (outer + 2f) * 2f;
        rectTransform.sizeDelta = new Vector2(size, size);

        // Build a triangle strip ring
        Vector2 center = Vector2.zero;
        float angleStep = 360f / segments;
        UIVertex vert = UIVertex.simpleVert;
        vert.color = color;

        for (int i = 0; i <= segments; i++)
        {
            float ang = Mathf.Deg2Rad * (i * angleStep);
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);

            Vector2 dir = new Vector2(cos, sin);
            Vector2 pOuter = center + dir * outer;
            Vector2 pInner = center + dir * inner;

            vert.position = pInner;
            vh.AddVert(vert);

            vert.position = pOuter;
            vh.AddVert(vert);

            if (i > 0)
            {
                int idx = i * 2;
                // previous segment: (idx-2, idx-1), current: (idx, idx+1)
                vh.AddTriangle(idx - 2, idx - 1, idx);
                vh.AddTriangle(idx + 1, idx, idx - 1);
            }
        }
    }

    // Call after changing radius/thickness/color/segments
    public void Refresh()
    {
        SetVerticesDirty();
        SetMaterialDirty();
    }
}