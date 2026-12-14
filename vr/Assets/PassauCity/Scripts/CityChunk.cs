using System;
using UnityEngine;

[Serializable]
public struct BuildingRange
{
    public int buildingIndex, firstVertex, vertexCount, firstTriangle, triangleCount;
}

public class CityChunk : MonoBehaviour
{
    public Mesh Mesh { get; private set; }
    public BuildingRange[] Ranges { get; private set; }
    public Color32[] Colors { get; private set; }

    public void Initialize(Mesh mesh, BuildingRange[] ranges, Color32[] colors)
    {
        this.Mesh = mesh;
        this.Ranges = ranges;
        this.Colors = colors;
    }
}
