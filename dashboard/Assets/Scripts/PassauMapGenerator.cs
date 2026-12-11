using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public class PassauMapGenerator : MonoBehaviour
{
    [Header("Map Data")]
    public TextAsset mapData;

    [Header("Geographical Origin")]
    public double originLatitude = 48.573;
    public double originLongitude = 13.455;

    [Header("Map Colors")]
    public Color buildingColor =
        new Color32(155, 151, 145, 255);

    public Color roadColor =
        new Color32(245, 242, 235, 255);

    public Color waterColor =
        new Color32(100, 175, 215, 255);

    public Color backgroundColor =
        new Color32(220, 229, 211, 255);

    [Header("Road Settings")]
    public float roadWidth = 5f;
    public float waterwayWidth = 3f;

    private class MeshData
    {
        public List<Vector3> vertices = new List<Vector3>();
        public List<int> triangles = new List<int>();
    }

    private MeshData buildings = new MeshData();
    private MeshData roads = new MeshData();
    private MeshData water = new MeshData();

    void Start()
    {
        if (mapData == null)
        {
            Debug.LogError("Please assign PassauMap.json.");
            return;
        }

        GenerateMap();
    }

    void GenerateMap()
    {
        JObject root = JObject.Parse(mapData.text);

        foreach (JToken feature in root["features"])
        {
            JToken geometry = feature["geometry"];
            JToken properties = feature["properties"];

            if (geometry == null || properties == null)
                continue;

            string type = (string)geometry["type"];
            JToken coordinates = geometry["coordinates"];

            if (coordinates == null)
                continue;

            bool isBuilding = properties["building"] != null;
            bool isRoad = properties["highway"] != null;

            bool isWater =
                (string)properties["natural"] == "water";

            bool isWaterway = properties["waterway"] != null;

            if (type == "Polygon")
            {
                if (isBuilding)
                    AddPolygon(coordinates[0], buildings);
                else if (isWater)
                    AddPolygon(coordinates[0], water);
            }
            else if (type == "MultiPolygon")
            {
                foreach (JToken polygon in coordinates)
                {
                    if (isBuilding)
                        AddPolygon(polygon[0], buildings);
                    else if (isWater)
                        AddPolygon(polygon[0], water);
                }
            }
            else if (type == "LineString")
            {
                if (isRoad)
                    AddLine(coordinates, roads, roadWidth);
                else if (isWaterway)
                    AddLine(coordinates, water, waterwayWidth);
            }
        }

        CreateLayer("Water", water, waterColor, 0);
        CreateLayer("Roads", roads, roadColor, 1);
        CreateLayer("Buildings", buildings, buildingColor, 2);

        if (Camera.main != null)
        {
            Camera.main.backgroundColor = backgroundColor;
            Camera.main.orthographicSize = 2200f;
        }

        Debug.Log("Passau map generated successfully!");
    }

    Vector2 GeoToUnity(JToken coordinate)
    {
        double longitude = (double)coordinate[0];
        double latitude = (double)coordinate[1];

        double metersPerDegree = 111320.0;
        double longitudeScale =
            Math.Cos(originLatitude * Math.PI / 180.0);

        float x = (float)(
            (longitude - originLongitude) *
            metersPerDegree * longitudeScale);

        float y = (float)(
            (latitude - originLatitude) *
            metersPerDegree);

        return new Vector2(x, y);
    }

    void AddPolygon(JToken ring, MeshData target)
    {
        List<Vector2> points = new List<Vector2>();

        foreach (JToken coordinate in ring)
        {
            Vector2 point = GeoToUnity(coordinate);

            if (points.Count == 0 ||
                (points[points.Count - 1] - point).sqrMagnitude > 0.000001f)
            {
                points.Add(point);
            }
        }

        if (points.Count > 1 &&
            (points[0] - points[points.Count - 1]).sqrMagnitude < 0.000001f)
        {
            points.RemoveAt(points.Count - 1);
        }

        if (points.Count < 3)
            return;

        List<int> indices = Triangulate(points);

        if (indices.Count == 0)
            return;

        int offset = target.vertices.Count;

        foreach (Vector2 point in points)
            target.vertices.Add(new Vector3(point.x, point.y, 0));

        foreach (int index in indices)
            target.triangles.Add(offset + index);
    }

    void AddLine(JToken coordinates, MeshData target, float width)
    {
        for (int i = 0; i < coordinates.Count() - 1; i++)
        {
            Vector2 a = GeoToUnity(coordinates[i]);
            Vector2 b = GeoToUnity(coordinates[i + 1]);

            Vector2 direction = b - a;

            if (direction.sqrMagnitude < 0.000001f)
                continue;

            direction.Normalize();

            Vector2 normal =
                new Vector2(-direction.y, direction.x) * width * 0.5f;

            int offset = target.vertices.Count;

            target.vertices.Add(a - normal);
            target.vertices.Add(a + normal);
            target.vertices.Add(b + normal);
            target.vertices.Add(b - normal);

            target.triangles.AddRange(new int[]
            {
                offset, offset + 1, offset + 2,
                offset, offset + 2, offset + 3
            });
        }
    }

    void CreateLayer(string layerName, MeshData data,
                     Color color, int order)
    {
        if (data.vertices.Count == 0)
            return;

        GameObject layer = new GameObject(layerName);
        layer.transform.SetParent(transform, false);

        Mesh mesh = new Mesh();
        mesh.name = layerName + " Mesh";
        mesh.indexFormat = IndexFormat.UInt32;

        mesh.SetVertices(data.vertices);
        mesh.SetTriangles(data.triangles, 0);

        List<Vector2> uv = new List<Vector2>();
        List<Color> colors = new List<Color>();

        foreach (Vector3 vertex in data.vertices)
        {
            uv.Add(Vector2.zero);
            colors.Add(Color.white);
        }

        mesh.SetUVs(0, uv);
        mesh.SetColors(colors);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        MeshFilter filter = layer.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = layer.AddComponent<MeshRenderer>();

        Material material = new Material(
            Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
        );

        material.SetColor("_Color", color);

        renderer.material = material;
        renderer.sortingOrder = order;
    }

    List<int> Triangulate(List<Vector2> points)
    {
        List<int> result = new List<int>();
        List<int> remaining = new List<int>();

        double area = 0;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Count];

            area += (double)a.x * b.y - (double)b.x * a.y;
        }

        if (area > 0)
        {
            for (int i = 0; i < points.Count; i++)
                remaining.Add(i);
        }
        else
        {
            for (int i = points.Count - 1; i >= 0; i--)
                remaining.Add(i);
        }

        while (remaining.Count > 2)
        {
            bool earFound = false;

            for (int i = 0; i < remaining.Count; i++)
            {
                int ia = remaining[
                    (i + remaining.Count - 1) % remaining.Count];

                int ib = remaining[i];

                int ic = remaining[
                    (i + 1) % remaining.Count];

                Vector2 a = points[ia];
                Vector2 b = points[ib];
                Vector2 c = points[ic];

                if (Cross(b - a, c - a) <= 0.000001f)
                    continue;

                bool containsPoint = false;

                foreach (int index in remaining)
                {
                    if (index == ia || index == ib || index == ic)
                        continue;

                    if (InsideTriangle(points[index], a, b, c))
                    {
                        containsPoint = true;
                        break;
                    }
                }

                if (containsPoint)
                    continue;

                result.Add(ic);
                result.Add(ib);
                result.Add(ia);

                remaining.RemoveAt(i);

                earFound = true;
                break;
            }

            if (!earFound)
                break;
        }

        return result;
    }

    float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    bool InsideTriangle(Vector2 p, Vector2 a,
                        Vector2 b, Vector2 c)
    {
        float c1 = Cross(b - a, p - a);
        float c2 = Cross(c - b, p - b);
        float c3 = Cross(a - c, p - c);

        return c1 > 0 && c2 > 0 && c3 > 0;
    }

    public void RefreshBuildingMesh(
    List<BuildingData> buildingList)
    {
        Transform buildingLayer =
            transform.Find("Buildings");

        if (buildingLayer == null)
        {
            Debug.LogWarning(
                "Buildings layer was not found.");
            return;
        }

        MeshFilter filter =
            buildingLayer.GetComponent<MeshFilter>();

        if (filter == null ||
            filter.sharedMesh == null)
            return;

        MeshData filteredMesh = new MeshData();

        foreach (BuildingData building in buildingList)
        {
            if (!building.isVisible)
                continue;

            foreach (BuildingPolygon polygon
                     in building.polygons)
            {
                List<Vector2> points =
                    polygon.outerRing;

                if (points.Count < 3)
                    continue;

                List<int> indices =
                    Triangulate(points);

                if (indices.Count == 0)
                    continue;

                int offset =
                    filteredMesh.vertices.Count;

                foreach (Vector2 point in points)
                {
                    filteredMesh.vertices.Add(
                        new Vector3(
                            point.x,
                            point.y,
                            0f
                        )
                    );
                }

                foreach (int index in indices)
                {
                    filteredMesh.triangles.Add(
                        offset + index);
                }
            }
        }

        Mesh mesh = filter.sharedMesh;

        mesh.Clear();

        mesh.indexFormat =
            IndexFormat.UInt32;

        mesh.SetVertices(
            filteredMesh.vertices);

        mesh.SetTriangles(
            filteredMesh.triangles, 0);

        List<Vector2> uv =
            new List<Vector2>();

        List<Color> colors =
            new List<Color>();

        foreach (Vector3 vertex
                 in filteredMesh.vertices)
        {
            uv.Add(Vector2.zero);
            colors.Add(Color.white);
        }

        mesh.SetUVs(0, uv);
        mesh.SetColors(colors);

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}