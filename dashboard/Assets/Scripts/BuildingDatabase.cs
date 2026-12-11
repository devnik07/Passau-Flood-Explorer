using UnityEngine;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

public class BuildingDatabase : MonoBehaviour
{
    [Header("Map Reference")]
    public PassauMapGenerator mapGenerator;

    [Header("Building Statistics")]
    public int totalBuildings;
    public int residentialBuildings;
    public int commercialBuildings;
    public int publicBuildings;
    public int otherBuildings;
    public int criticalFacilities;

    public float totalFootprintArea;

    [Header("Database Status")]
    public bool isLoaded = false;

    [NonSerialized]
    public List<BuildingData> buildings =
        new List<BuildingData>();

    private Dictionary<string, BuildingData> buildingById =
        new Dictionary<string, BuildingData>();

    void Start()
    {
        LoadBuildings();
    }

    public void LoadBuildings()
    {
        if (mapGenerator == null ||
            mapGenerator.mapData == null)
        {
            Debug.LogError(
                "BuildingDatabase: Map data is missing.");

            return;
        }

        buildings.Clear();
        buildingById.Clear();

        isLoaded = false;

        JObject root =
            JObject.Parse(mapGenerator.mapData.text);

        JArray features = root["features"] as JArray;

        if (features == null)
        {
            Debug.LogError("Invalid GeoJSON features.");
            return;
        }

        foreach (JToken feature in features)
        {
            JToken properties = feature["properties"];
            JToken geometry = feature["geometry"];

            if (properties == null || geometry == null)
                continue;

            string buildingType =
                GetTag(properties, "building");

            if (string.IsNullOrEmpty(buildingType) ||
                buildingType == "no")
                continue;

            string geometryType =
                (string)geometry["type"];

            JToken coordinates =
                geometry["coordinates"];

            if (coordinates == null)
                continue;

            BuildingData building =
                new BuildingData();

            building.id =
                (string)feature["id"] ??
                (string)properties["@id"] ??
                "";

            if (string.IsNullOrEmpty(building.id))
                continue;

            if (buildingById.ContainsKey(building.id))
                continue;

            building.buildingType = buildingType;

            building.buildingName =
                GetTag(properties, "name");

            if (string.IsNullOrEmpty(
                building.buildingName))
            {
                building.buildingName =
                    "Building " + building.id;
            }

            building.category =
                ClassifyBuilding(properties);

            building.isCriticalFacility =
                IsCriticalFacility(properties);

            if (geometryType == "Polygon")
            {
                AddPolygon(building, coordinates);
            }
            else if (geometryType == "MultiPolygon")
            {
                foreach (JToken polygon in coordinates)
                {
                    AddPolygon(building, polygon);
                }
            }

            if (building.polygons.Count == 0)
                continue;

            CalculateBuildingGeometry(building);

            if (building.area <= 0f)
                continue;

            buildings.Add(building);

            buildingById.Add(
                building.id,
                building
            );
        }

        CalculateStatistics();

        isLoaded = true;

        Debug.Log(
            "Building database loaded successfully. " +
            "Total buildings: " + totalBuildings);
    }

    string GetTag(JToken properties, string key)
    {
        JToken value = properties[key];

        if (value == null &&
            properties["tags"] != null)
        {
            value = properties["tags"][key];
        }

        return value == null
            ? ""
            : value.ToString();
    }

    void AddPolygon(
        BuildingData building,
        JToken coordinates)
    {
        JArray rings = coordinates as JArray;

        if (rings == null || rings.Count == 0)
            return;

        BuildingPolygon polygon =
            new BuildingPolygon();

        polygon.outerRing = ReadRing(rings[0]);

        if (polygon.outerRing.Count < 3)
            return;

        for (int i = 1; i < rings.Count; i++)
        {
            List<Vector2> hole =
                ReadRing(rings[i]);

            if (hole.Count >= 3)
                polygon.holes.Add(hole);
        }

        building.polygons.Add(polygon);
    }

    List<Vector2> ReadRing(JToken ring)
    {
        List<Vector2> points =
            new List<Vector2>();

        foreach (JToken coordinate in ring)
        {
            if (coordinate is JArray pair &&
                pair.Count >= 2)
            {
                Vector2 point =
                    GeoToUnity(coordinate);

                if (points.Count == 0 ||
                    (points[points.Count - 1] -
                    point).sqrMagnitude > 0.000001f)
                {
                    points.Add(point);
                }
            }
        }

        if (points.Count > 1 &&
            (points[0] -
            points[points.Count - 1])
            .sqrMagnitude < 0.000001f)
        {
            points.RemoveAt(points.Count - 1);
        }

        return points;
    }

    Vector2 GeoToUnity(JToken coordinate)
    {
        double longitude = (double)coordinate[0];
        double latitude = (double)coordinate[1];

        double metersPerDegree = 111320.0;

        double longitudeScale =
            Math.Cos(
                mapGenerator.originLatitude *
                Math.PI / 180.0
            );

        float x = (float)(
            (longitude -
            mapGenerator.originLongitude) *
            metersPerDegree *
            longitudeScale
        );

        float y = (float)(
            (latitude -
            mapGenerator.originLatitude) *
            metersPerDegree
        );

        return new Vector2(x, y);
    }

    void CalculateBuildingGeometry(
        BuildingData building)
    {
        float totalArea = 0f;

        Vector2 min = new Vector2(
            float.MaxValue,
            float.MaxValue
        );

        Vector2 max = new Vector2(
            float.MinValue,
            float.MinValue
        );

        foreach (BuildingPolygon polygon
                 in building.polygons)
        {
            float polygonArea =
                CalculateArea(polygon.outerRing);

            foreach (List<Vector2> hole
                     in polygon.holes)
            {
                polygonArea -= CalculateArea(hole);
            }

            totalArea += Mathf.Max(0f, polygonArea);

            foreach (Vector2 point
                     in polygon.outerRing)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        building.area = totalArea;

        building.center = (min + max) / 2f;
    }

    float CalculateArea(List<Vector2> points)
    {
        double area = 0;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i];

            Vector2 b =
                points[(i + 1) % points.Count];

            area +=
                (double)a.x * b.y -
                (double)b.x * a.y;
        }

        return (float)(Math.Abs(area) / 2.0);
    }

    BuildingCategory ClassifyBuilding(
        JToken properties)
    {
        string type =
            GetTag(properties, "building");

        string amenity =
            GetTag(properties, "amenity");

        string shop =
            GetTag(properties, "shop");

        if (type == "hospital" ||
            type == "school" ||
            type == "university" ||
            type == "kindergarten" ||
            type == "civic" ||
            type == "public" ||
            type == "government" ||
            amenity == "hospital" ||
            amenity == "school" ||
            amenity == "university" ||
            amenity == "fire_station" ||
            amenity == "police" ||
            amenity == "townhall")
        {
            return BuildingCategory.Public;
        }

        if (type == "commercial" ||
            type == "retail" ||
            type == "office" ||
            type == "hotel" ||
            type == "supermarket" ||
            type == "industrial" ||
            !string.IsNullOrEmpty(shop))
        {
            return BuildingCategory.Commercial;
        }

        if (type == "residential" ||
            type == "apartments" ||
            type == "house" ||
            type == "detached" ||
            type == "semidetached_house" ||
            type == "terrace" ||
            type == "dormitory" ||
            type == "bungalow")
        {
            return BuildingCategory.Residential;
        }

        return BuildingCategory.Other;
    }

    bool IsCriticalFacility(JToken properties)
    {
        string amenity =
            GetTag(properties, "amenity");

        string type =
            GetTag(properties, "building");

        string emergency =
            GetTag(properties, "emergency");

        return amenity == "hospital" ||
               amenity == "fire_station" ||
               amenity == "police" ||
               type == "hospital" ||
               type == "fire_station" ||
               emergency == "ambulance_station";
    }

    void CalculateStatistics()
    {
        totalBuildings = buildings.Count;

        residentialBuildings = 0;
        commercialBuildings = 0;
        publicBuildings = 0;
        otherBuildings = 0;
        criticalFacilities = 0;

        totalFootprintArea = 0f;

        foreach (BuildingData building in buildings)
        {
            totalFootprintArea += building.area;

            if (building.isCriticalFacility)
                criticalFacilities++;

            switch (building.category)
            {
                case BuildingCategory.Residential:
                    residentialBuildings++;
                    break;

                case BuildingCategory.Commercial:
                    commercialBuildings++;
                    break;

                case BuildingCategory.Public:
                    publicBuildings++;
                    break;

                case BuildingCategory.Other:
                    otherBuildings++;
                    break;
            }
        }
    }

    public BuildingData GetBuildingById(string id)
    {
        buildingById.TryGetValue(
            id,
            out BuildingData building
        );

        return building;
    }
}