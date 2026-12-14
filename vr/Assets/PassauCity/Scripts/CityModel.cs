using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Creates the 3D buildings of Passau when the scene starts. The file layout is
/// documented in tools/prepare_city.py, write_chunks().
/// </summary>
public class CityModel : MonoBehaviour
{
    [SerializeField] private TextAsset meshData;      // buildings.bytes
    [SerializeField] private TextAsset buildingData;  // buildings.json
    [SerializeField] private Material material;

    public BuildingInfo[] Buildings { get; private set; }
    private CityChunk[] chunks;

    private void Awake()
    {
        if (meshData == null || buildingData == null || material == null)
        {
            Debug.LogError("CityModel: assign mesh data, building data and material in the Inspector.", this);
            return;
        }

        Buildings = JsonUtility.FromJson<BuildingList>(buildingData.text).buildings;

        using var reader = new BinaryReader(new MemoryStream(meshData.bytes));
        chunks = new CityChunk[reader.ReadInt32()];
        int buildingCount = 0;
        for (int i = 0; i < chunks.Length; i++)
        {
            chunks[i] = ReadChunk(reader, i);
            buildingCount += chunks[i].Ranges.Length;
        }

        // Both files have to come from the same run of the preparation script.
        if (buildingCount != Buildings.Length)
        {
            Debug.LogError($"CityModel: {buildingCount} building meshes, but {Buildings.Length} building records.", this);
        }
        Debug.Log($"CityModel: loaded {buildingCount} buildings in {chunks.Length} chunks.", this);
    }

    private CityChunk ReadChunk(BinaryReader reader, int number)
    {
        int buildingCount = reader.ReadInt32();
        int vertexCount = reader.ReadInt32();
        int indexCount = reader.ReadInt32();

        var ranges = new BuildingRange[buildingCount];
        for (int i = 0; i < buildingCount; i++)
        {
            ranges[i] = new BuildingRange
            {
                buildingIndex = reader.ReadInt32(),
                firstVertex = reader.ReadInt32(),
                vertexCount = reader.ReadInt32(),
                firstTriangle = reader.ReadInt32(),
                triangleCount = reader.ReadInt32()
            };
        }

        var vertices = new Vector3[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        var indices = new int[indexCount];
        for (int i = 0; i < indexCount; i++)
        {
            indices[i] = reader.ReadInt32();
        }

        // White means "no tint", single buildings can be recolored later.
        var colors = new Color32[vertexCount];
        System.Array.Fill(colors, new Color32(255, 255, 255, 255));

        var mesh = new Mesh { name = $"Chunk {number}", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.SetColors(colors);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        // The vertices are already in city coordinates, so every chunk stays at the parent's origin.
        var chunkObject = new GameObject($"Chunk {number}");
        chunkObject.transform.SetParent(transform, false);
        chunkObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        chunkObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        chunkObject.AddComponent<MeshCollider>().sharedMesh = mesh;

        var chunk = chunkObject.AddComponent<CityChunk>();
        chunk.Initialize(mesh, ranges, colors);
        return chunk;
    }
}
