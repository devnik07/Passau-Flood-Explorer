using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

public class VisualElementsController : MonoBehaviour
{
    public enum ElementType
    {
        Highlight,
        Marker,
        Barrier
    }

    [Serializable]
    public class VisualElement
    {
        public string id;
        public string title;
        public ElementType type;
        public string owner;
        public Vector2 mapPosition;
        public bool visible = true;
        public GameObject worldObject;
    }

    [Header("References")]
    public RectTransform content;
    public Camera mapCamera;

    [Header("Settings")]
    public float focusZoom = 350f;
    public bool useDemoData = true;

    [Header("Visual Elements")]
    public List<VisualElement> elements =
        new List<VisualElement>();

    private string selectedId;

    private Color textColor =
        new Color32(29, 43, 58, 255);

    private Color normalColor =
        new Color32(244, 245, 247, 255);

    private Color selectedColor =
        new Color32(220, 240, 240, 255);

    private Color analystColor =
        new Color32(219, 39, 119, 255);

    private Color vrColor =
        new Color32(13, 148, 136, 255);

    void Start()
    {
        if (useDemoData)
        {
            AddElement(
                "Old town riverfront",
                ElementType.Highlight,
                "Analyst",
                new Vector2(700, 0)
            );

            AddElement(
                "Check cellar entrances",
                ElementType.Marker,
                "Analyst",
                new Vector2(850, 100)
            );

            AddElement(
                "Underpass blocked",
                ElementType.Marker,
                "VR user",
                new Vector2(200, -300)
            );

            AddElement(
                "Barrier B1, 2.0 m",
                ElementType.Barrier,
                "VR user",
                new Vector2(500, -200)
            );
        }

        RefreshList();
    }

    public VisualElement AddElement(
        string title,
        ElementType type,
        string owner,
        Vector2 position,
        GameObject worldObject = null)
    {
        VisualElement element =
            new VisualElement();

        element.id =
            Guid.NewGuid().ToString();

        element.title = title;
        element.type = type;
        element.owner = owner;
        element.mapPosition = position;
        element.worldObject = worldObject;
        element.visible = true;

        elements.Add(element);

        RefreshList();

        return element;
    }

    public void RefreshList()
    {
        for (int i = content.childCount - 1;
             i >= 0; i--)
        {
            GameObject child =
                content.GetChild(i).gameObject;

            child.SetActive(false);

            Destroy(child);
        }

        foreach (VisualElement element in elements)
        {
            CreateRow(element);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(
            content);
    }

    void CreateRow(VisualElement element)
    {
        GameObject row = new GameObject(
            "Element_" + element.title,
            typeof(RectTransform),
            typeof(Image),
            typeof(LayoutElement)
        );

        row.transform.SetParent(content, false);

        LayoutElement layout =
            row.GetComponent<LayoutElement>();

        layout.minHeight = 58f;
        layout.preferredHeight = 58f;
        layout.flexibleHeight = 0f;

        Image background =
            row.GetComponent<Image>();

        background.color =
            selectedId == element.id
            ? selectedColor
            : normalColor;

        Color elementColor =
            element.owner == "Analyst"
            ? analystColor
            : vrColor;

        // Colored element indicator.

        GameObject indicator = new GameObject(
            "Indicator",
            typeof(RectTransform),
            typeof(Image)
        );

        indicator.transform.SetParent(
            row.transform, false);

        RectTransform indicatorRect =
            indicator.GetComponent<RectTransform>();

        indicatorRect.anchorMin =
            new Vector2(0f, 0.5f);

        indicatorRect.anchorMax =
            new Vector2(0f, 0.5f);

        indicatorRect.sizeDelta =
            new Vector2(12f, 34f);

        indicatorRect.anchoredPosition =
            new Vector2(14f, 0f);

        Image indicatorImage =
            indicator.GetComponent<Image>();

        indicatorImage.color = elementColor;
        indicatorImage.raycastTarget = false;

        // Selectable title.

        Button selectButton = CreateButton(
            row.transform,
            "SelectButton",
            element.title,
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(30f, 4f),
            new Vector2(-125f, -4f),
            Color.clear,
            23f
        );

        TMP_Text title =
            selectButton.GetComponentInChildren<TMP_Text>();

        title.alignment =
            TextAlignmentOptions.MidlineLeft;

        selectButton.onClick.AddListener(
            () => FocusElement(element));

        // Visibility button.

        Button visibilityButton = CreateButton(
            row.transform,
            "VisibilityButton",
            element.visible ? "ON" : "OFF",
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(-120f, 5f),
            new Vector2(-58f, -5f),
            element.visible
                ? new Color32(206, 237, 232, 255)
                : new Color32(220, 220, 220, 255),
            19f
        );

        visibilityButton.onClick.AddListener(
            () => ToggleVisibility(element));

        // Delete button.

        Button deleteButton = CreateButton(
            row.transform,
            "DeleteButton",
            "X",
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(-52f, 5f),
            new Vector2(-5f, -5f),
            new Color32(249, 226, 226, 255),
            22f
        );

        deleteButton.onClick.AddListener(
            () => DeleteElement(element));
    }

    Button CreateButton(
        Transform parent,
        string objectName,
        string label,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax,
        Color backgroundColor,
        float fontSize)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image),
            typeof(Button)
        );

        obj.transform.SetParent(parent, false);

        RectTransform rt =
            obj.GetComponent<RectTransform>();

        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;

        Image image = obj.GetComponent<Image>();
        image.color = backgroundColor;

        Button button = obj.GetComponent<Button>();
        button.targetGraphic = image;

        GameObject textObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );

        textObject.transform.SetParent(
            obj.transform, false);

        RectTransform textRect =
            textObject.GetComponent<RectTransform>();

        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(4, 0);
        textRect.offsetMax = new Vector2(-4, 0);

        TextMeshProUGUI text =
            textObject.GetComponent<TextMeshProUGUI>();

        text.text = label;
        text.fontSize = fontSize;
        text.color = textColor;

        text.alignment =
            TextAlignmentOptions.Center;

        text.textWrappingMode =
            TextWrappingModes.NoWrap;

        text.overflowMode =
            TextOverflowModes.Ellipsis;

        text.raycastTarget = false;

        return button;
    }

    public void FocusElement(VisualElement element)
    {
        selectedId = element.id;

        if (mapCamera != null)
        {
            Vector3 position =
                mapCamera.transform.position;

            position.x = element.mapPosition.x;
            position.y = element.mapPosition.y;

            mapCamera.transform.position =
                position;

            mapCamera.orthographicSize =
                focusZoom;
        }

        RefreshList();
    }

    public void ToggleVisibility(
        VisualElement element)
    {
        element.visible = !element.visible;

        if (element.worldObject != null)
        {
            element.worldObject.SetActive(
                element.visible);
        }

        RefreshList();
    }

    public void DeleteElement(
        VisualElement element)
    {
        if (element.worldObject != null)
        {
            Destroy(element.worldObject);
        }

        elements.Remove(element);

        if (selectedId == element.id)
        {
            selectedId = null;
        }

        RefreshList();
    }
}