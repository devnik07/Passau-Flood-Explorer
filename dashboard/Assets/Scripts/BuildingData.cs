using UnityEngine;
using System;
using System.Collections.Generic;

public enum BuildingCategory
{
    Residential,
    Commercial,
    Public,
    Other
}

[Serializable]
public class BuildingPolygon
{
    public List<Vector2> outerRing =
        new List<Vector2>();

    public List<List<Vector2>> holes =
        new List<List<Vector2>>();
}

[Serializable]
public class BuildingData
{
    public string id;
    public string buildingName;
    public string buildingType;

    public BuildingCategory category;

    public List<BuildingPolygon> polygons =
        new List<BuildingPolygon>();

    public Vector2 center;
    public float area;

    public bool hasElevation = false;
    public float groundElevation;

    public bool hasFloodDepth = false;
    public float waterDepth;
    public bool isFlooded;

    public bool isHighlighted;
    public bool isVisible = true;
    public bool isCriticalFacility;
}