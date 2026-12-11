using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

using Touch =
    UnityEngine.InputSystem.EnhancedTouch.Touch;

public class BuildingSelection : MonoBehaviour
{
    [Header("References")]
    public BuildingDatabase database;
    public Camera mapCamera;

    [Header("Building Information UI")]
    public GameObject buildingInfoPanel;
    public TMP_Text buildingInfoText;

    [Header("Selection Settings")]
    public Color selectedColor =
        new Color32(219, 39, 119, 255);

    public float tapTolerance = 15f;

    [Header("Selected Building")]
    public string selectedBuildingId;

    private BuildingData selectedBuilding;

    private GameObject highlightObject;
    private Mesh highlightMesh;
    private Material highlightMaterial;

    private Vector2 pressPosition;
    private bool pointerPressed;
    private bool gestureMoved;

    private List<RaycastResult> uiResults =
        new List<RaycastResult>();

    void Start()
    {
        buildingInfoPanel.SetActive(false);

        CreateHighlightObject();
    }

    void Update()
    {
        if (database == null || !database.isLoaded)
            return;

        if (Touch.activeTouches.Count > 0)
        {
            HandleTouch();
        }
        else
        {
            HandleMouse();
        }
    }

    void HandleMouse()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null)
            return;

        Vector2 position =
            mouse.position.ReadValue();

        if (mouse.leftButton.wasPressedThisFrame)
        {
            BeginPress(position);
        }

        if (pointerPressed &&
            mouse.leftButton.isPressed)
        {
            CheckMovement(position);
        }

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            EndPress(position);
        }
    }

    void HandleTouch()
    {
        var touches = Touch.activeTouches;

        if (touches.Count > 1)
        {
            pointerPressed = false;
            gestureMoved = true;
            return;
        }

        Touch touch = touches[0];

        switch (touch.phase)
        {
            case UnityEngine.InputSystem.TouchPhase.Began:

                BeginPress(touch.screenPosition);
                break;

            case UnityEngine.InputSystem.TouchPhase.Moved:

                CheckMovement(touch.screenPosition);
                break;

            case UnityEngine.InputSystem.TouchPhase.Ended:

                EndPress(touch.screenPosition);
                break;

            case UnityEngine.InputSystem.TouchPhase.Canceled:

                pointerPressed = false;
                break;
        }
    }

    void BeginPress(Vector2 position)
    {
        pointerPressed = !IsOverUI(position);
        gestureMoved = false;

        pressPosition = position;
    }

    void CheckMovement(Vector2 position)
    {
        if (!pointerPressed)
            return;

        if (Vector2.Distance(
            pressPosition, position) > tapTolerance)
        {
            gestureMoved = true;
        }
    }

    void EndPress(Vector2 position)
    {
        bool validTap =
            pointerPressed &&
            !gestureMoved &&
            Vector2.Distance(
                pressPosition, position) <= tapTolerance;

        pointerPressed = false;

        if (!validTap || IsOverUI(position))
            return;

        SelectAtScreenPosition(position);
    }

    bool IsOverUI(Vector2 position)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData pointer =
            new PointerEventData(EventSystem.current);

        pointer.position = position;

        uiResults.Clear();

        EventSystem.current.RaycastAll(
            pointer, uiResults);

        foreach (RaycastResult result in uiResults)
        {
            if (result.module is GraphicRaycaster)
                return true;
        }

        return false;
    }

    void SelectAtScreenPosition(Vector2 screenPosition)
    {
        Vector3 worldPosition =
            mapCamera.ScreenToWorldPoint(
                new Vector3(
                    screenPosition.x,
                    screenPosition.y,
                    -mapCamera.transform.position.z
                )
            );

        Vector2 point = new Vector2(
            worldPosition.x,
            worldPosition.y
        );

        BuildingData building = FindBuilding(point);

        if (building != null)
        {
            SelectBuilding(building);
        }
        else
        {
            ClearSelection();
        }
    }

    BuildingData FindBuilding(Vector2 point)
    {
        BuildingData bestMatch = null;

        foreach (BuildingData building
                 in database.buildings)
        {

            if (!building.isVisible)
                continue;

            foreach (BuildingPolygon polygon
                     in building.polygons)
            {
                if (!PointInPolygon(
                    point, polygon.outerRing))
                {
                    continue;
                }

                bool insideHole = false;

                foreach (List<Vector2> hole
                         in polygon.holes)
                {
                    if (PointInPolygon(point, hole))
                    {
                        insideHole = true;
                        break;
                    }
                }

                if (insideHole)
                    continue;

                // Prefer the smaller footprint if
                // multiple building polygons overlap.

                if (bestMatch == null ||
                    building.area < bestMatch.area)
                {
                    bestMatch = building;
                }

                break;
            }
        }

        return bestMatch;
    }

    bool PointInPolygon(
        Vector2 point,
        List<Vector2> polygon)
    {
        bool inside = false;

        for (int i = 0, j = polygon.Count - 1;
             i < polygon.Count;
             j = i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[j];

            bool intersects =
                ((a.y > point.y) != (b.y > point.y))
                &&
                (point.x <
                (b.x - a.x) *
                (point.y - a.y) /
                (b.y - a.y) + a.x);

            if (intersects)
                inside = !inside;
        }

        return inside;
    }

    public void SelectBuilding(BuildingData building)
    {
        selectedBuilding = building;

        selectedBuildingId = building.id;

        ShowHighlight(building);

        ShowBuildingInformation(building);
    }

    void ShowBuildingInformation(BuildingData building)
    {
        string elevation = building.hasElevation
            ? building.groundElevation.ToString("0.0") + " m"
            : "Not available";

        string depth = building.hasFloodDepth
            ? building.waterDepth.ToString("0.00") + " m"
            : "Not available";

        buildingInfoText.text =
            "<b>ID:</b> " + building.id + "\n" +
            "<b>Name:</b> " + building.buildingName + "\n" +
            "<b>Category:</b> " + building.category + "\n" +
            "<b>Footprint:</b> " +
            building.area.ToString("0.0") + " m²\n" +
            "<b>Elevation:</b> " + elevation + "\n" +
            "<b>Water depth:</b> " + depth;

        buildingInfoPanel.SetActive(true);
    }

    void CreateHighlightObject()
    {
        highlightObject =
            new GameObject("SelectedBuildingHighlight");

        highlightMesh = new Mesh();

        MeshFilter filter =
            highlightObject.AddComponent<MeshFilter>();

        filter.sharedMesh = highlightMesh;

        MeshRenderer renderer =
            highlightObject.AddComponent<MeshRenderer>();

        Shader shader = Shader.Find(
            "Universal Render Pipeline/2D/Sprite-Unlit-Default"
        );

        highlightMaterial = new Material(shader);

        highlightMaterial.SetColor(
            "_Color", selectedColor);

        renderer.sharedMaterial = highlightMaterial;

        renderer.sortingOrder = 20;

        highlightObject.SetActive(false);
    }

    void ShowHighlight(BuildingData building)
    {
        List<Vector3> vertices =
            new List<Vector3>();

        List<int> triangles =
            new List<int>();

        foreach (BuildingPolygon polygon
                 in building.polygons)
        {
            AddOutline(
                polygon.outerRing,
                vertices,
                triangles
            );

            foreach (List<Vector2> hole
                     in polygon.holes)
            {
                AddOutline(
                    hole,
                    vertices,
                    triangles
                );
            }
        }

        highlightMesh.Clear();

        highlightMesh.SetVertices(vertices);
        highlightMesh.SetTriangles(triangles, 0);

        List<Vector2> uv = new List<Vector2>();
        List<Color> colors = new List<Color>();

        foreach (Vector3 vertex in vertices)
        {
            uv.Add(Vector2.zero);
            colors.Add(Color.white);
        }

        highlightMesh.SetUVs(0, uv);
        highlightMesh.SetColors(colors);

        highlightMesh.RecalculateNormals();
        highlightMesh.RecalculateBounds();

        highlightObject.SetActive(true);
    }

    void AddOutline(
        List<Vector2> points,
        List<Vector3> vertices,
        List<int> triangles)
    {
        // Keep the outline readable at different
        // map zoom levels.

        float width = Mathf.Max(
            0.6f,
            mapCamera.orthographicSize * 0.004f
        );

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i];

            Vector2 b =
                points[(i + 1) % points.Count];

            Vector2 direction = b - a;

            if (direction.sqrMagnitude < 0.000001f)
                continue;

            direction.Normalize();

            Vector2 normal = new Vector2(
                -direction.y,
                direction.x
            ) * width * 0.5f;

            int offset = vertices.Count;

            vertices.Add(a - normal);
            vertices.Add(a + normal);
            vertices.Add(b + normal);
            vertices.Add(b - normal);

            triangles.AddRange(new int[]
            {
                offset, offset + 1, offset + 2,
                offset, offset + 2, offset + 3
            });
        }
    }

    public void ClearSelection()
    {
        selectedBuilding = null;
        selectedBuildingId = "";

        if (highlightObject != null)
            highlightObject.SetActive(false);

        buildingInfoPanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (highlightObject != null)
            Destroy(highlightObject);

        if (highlightMesh != null)
            Destroy(highlightMesh);

        if (highlightMaterial != null)
            Destroy(highlightMaterial);
    }
}