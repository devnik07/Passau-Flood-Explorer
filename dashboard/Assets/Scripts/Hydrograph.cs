using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Hydrograph : MaskableGraphic
{
    [Header("Simulation Time")]
    [Range(0f, 1f)]
    public float currentTime = 0.58f;

    [Header("Graph Colors")]
    public Color danubeColor =
        new Color32(37, 55, 71, 255);

    public Color innColor =
        new Color32(44, 130, 156, 255);

    public Color ilzColor =
        new Color32(142, 197, 214, 255);

    public Color gridColor =
        new Color32(217, 221, 227, 255);

    public Color axisColor =
        new Color32(101, 117, 130, 255);

    [Header("Graph Settings")]
    public float maxWaterLevel = 14f;
    public float lineThickness = 4f;

    // Illustrative data for initial testing.
    // Replace with real historical measurements later.

    private float[] danube =
    {
        5.2f, 5.5f, 5.8f, 7.3f,
        12.8f, 8.1f, 5.4f
    };

    private float[] inn =
    {
        4.3f, 4.7f, 5.5f, 7.8f,
        10.8f, 5.9f, 4.3f
    };

    private float[] ilz =
    {
        3.6f, 3.8f, 4.1f, 5.2f,
        6.4f, 4.1f, 3.6f
    };

    private float previousTime = -1f;

    protected override void Start()
    {
        base.Start();

        raycastTarget = false;

        CreateLabels();

        SetVerticesDirty();
    }

    void Update()
    {
        if (previousTime != currentTime)
        {
            previousTime = currentTime;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(
        VertexHelper vh)
    {
        vh.Clear();

        Rect r = rectTransform.rect;

        float left = r.xMin + r.width * 0.12f;
        float right = r.xMin + r.width * 0.96f;

        float bottom = r.yMin + r.height * 0.14f;
        float top = r.yMin + r.height * 0.80f;

        float width = right - left;
        float height = top - bottom;

        // Draw horizontal grid lines.

        for (int level = 0; level <= 14; level += 2)
        {
            float y = bottom +
                (level / maxWaterLevel) * height;

            DrawLine(
                vh,
                new Vector2(left, y),
                new Vector2(right, y),
                1.5f,
                gridColor
            );
        }

        // Draw graph axes.

        DrawLine(
            vh,
            new Vector2(left, bottom),
            new Vector2(left, top),
            2f,
            axisColor
        );

        DrawLine(
            vh,
            new Vector2(left, bottom),
            new Vector2(right, bottom),
            2f,
            axisColor
        );

        // Draw the three river curves.

        DrawCurve(
            vh, danube, danubeColor,
            left, bottom, width, height
        );

        DrawCurve(
            vh, inn, innColor,
            left, bottom, width, height
        );

        DrawCurve(
            vh, ilz, ilzColor,
            left, bottom, width, height
        );

        // Draw current simulation time.

        float timeX = left + currentTime * width;

        DrawLine(
            vh,
            new Vector2(timeX, bottom),
            new Vector2(timeX, top),
            2.5f,
            danubeColor
        );

        // Draw water level indicators.

        DrawIndicator(
            vh, danube, danubeColor,
            left, bottom, width, height
        );

        DrawIndicator(
            vh, inn, innColor,
            left, bottom, width, height
        );

        DrawIndicator(
            vh, ilz, ilzColor,
            left, bottom, width, height
        );
    }

    void DrawCurve(
        VertexHelper vh,
        float[] values,
        Color curveColor,
        float left,
        float bottom,
        float width,
        float height)
    {
        for (int i = 0; i < values.Length - 1; i++)
        {
            float x1 = left +
                (float)i / (values.Length - 1) * width;

            float x2 = left +
                (float)(i + 1) /
                (values.Length - 1) * width;

            float y1 = bottom +
                values[i] / maxWaterLevel * height;

            float y2 = bottom +
                values[i + 1] / maxWaterLevel * height;

            DrawLine(
                vh,
                new Vector2(x1, y1),
                new Vector2(x2, y2),
                lineThickness,
                curveColor
            );
        }
    }

    void DrawIndicator(
        VertexHelper vh,
        float[] values,
        Color indicatorColor,
        float left,
        float bottom,
        float width,
        float height)
    {
        float index =
            currentTime * (values.Length - 1);

        int first = Mathf.FloorToInt(index);

        int second = Mathf.Min(
            first + 1,
            values.Length - 1
        );

        float waterLevel = Mathf.Lerp(
            values[first],
            values[second],
            index - first
        );

        Vector2 position = new Vector2(
            left + currentTime * width,
            bottom + waterLevel /
            maxWaterLevel * height
        );

        DrawCircle(vh, position, 8f, Color.white);

        DrawCircle(
            vh,
            position,
            5.5f,
            indicatorColor
        );
    }

    void DrawLine(
        VertexHelper vh,
        Vector2 start,
        Vector2 end,
        float thickness,
        Color lineColor)
    {
        Vector2 direction =
            (end - start).normalized;

        Vector2 normal = new Vector2(
            -direction.y,
            direction.x
        ) * thickness / 2f;

        int index = vh.currentVertCount;

        vh.AddVert(start - normal,
            lineColor, Vector2.zero);

        vh.AddVert(start + normal,
            lineColor, Vector2.zero);

        vh.AddVert(end + normal,
            lineColor, Vector2.zero);

        vh.AddVert(end - normal,
            lineColor, Vector2.zero);

        vh.AddTriangle(
            index, index + 1, index + 2);

        vh.AddTriangle(
            index, index + 2, index + 3);
    }

    void DrawCircle(
        VertexHelper vh,
        Vector2 center,
        float radius,
        Color circleColor)
    {
        int segments = 20;
        int centerIndex = vh.currentVertCount;

        vh.AddVert(
            center,
            circleColor,
            Vector2.zero
        );

        for (int i = 0; i <= segments; i++)
        {
            float angle =
                i * Mathf.PI * 2f / segments;

            Vector2 point = center +
                new Vector2(
                    Mathf.Cos(angle),
                    Mathf.Sin(angle)
                ) * radius;

            vh.AddVert(
                point,
                circleColor,
                Vector2.zero
            );
        }

        for (int i = 0; i < segments; i++)
        {
            vh.AddTriangle(
                centerIndex,
                centerIndex + i + 2,
                centerIndex + i + 1
            );
        }
    }

    void CreateLabels()
    {
        // Water level labels.

        for (int level = 0; level <= 14; level += 2)
        {
            float y = 0.14f +
                level / maxWaterLevel * 0.66f;

            CreateText(
                "Level_" + level,
                level.ToString(),
                new Vector2(0.055f, y),
                20,
                axisColor,
                50
            );
        }

        // Date labels.

        for (int day = 0; day < 7; day++)
        {
            float x = 0.12f +
                day / 6f * 0.84f;

            CreateText(
                "Day_" + day,
                (day + 1) + " Jun",
                new Vector2(x, 0.07f),
                17,
                axisColor,
                65
            );
        }

        // River legend.

        CreateText(
            "DanubeLegend",
            "Danube",
            new Vector2(0.20f, 0.93f),
            24,
            danubeColor,
            140
        );

        CreateText(
            "InnLegend",
            "Inn",
            new Vector2(0.50f, 0.93f),
            24,
            innColor,
            100
        );

        CreateText(
            "IlzLegend",
            "Ilz",
            new Vector2(0.80f, 0.93f),
            24,
            ilzColor,
            100
        );

        CreateText(
            "UnitLabel",
            "m",
            new Vector2(0.05f, 0.87f),
            18,
            axisColor,
            40
        );

        CreateText(
            "DataNotice",
            "Illustrative data",
            new Vector2(0.53f, 0.85f),
            17,
            axisColor,
            240
        );
    }

    void CreateText(
        string objectName,
        string content,
        Vector2 anchor,
        float fontSize,
        Color textColor,
        float width)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );

        obj.transform.SetParent(transform, false);

        RectTransform rt =
            obj.GetComponent<RectTransform>();

        rt.anchorMin = anchor;
        rt.anchorMax = anchor;

        rt.pivot = new Vector2(0.5f, 0.5f);

        rt.anchoredPosition = Vector2.zero;

        rt.sizeDelta = new Vector2(width, 32);

        TextMeshProUGUI label =
            obj.GetComponent<TextMeshProUGUI>();

        label.text = content;
        label.fontSize = fontSize;
        label.color = textColor;

        label.alignment =
            TextAlignmentOptions.Center;

        label.raycastTarget = false;
    }

    public void SetSimulationTime(float time)
    {
        currentTime = Mathf.Clamp01(time);

        SetVerticesDirty();
    }
}