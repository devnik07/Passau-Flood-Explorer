using System;

[Serializable]
public class BuildingInfo
{
    public int index;
    public string id, osmId, name, address;
    public string category, functionCode, functionName;
    public float height, groundHeight, area, x, z;
    public int storeys;   // 0 = unknown
}

[Serializable]
public class BuildingList
{
    public BuildingInfo[] buildings;
}