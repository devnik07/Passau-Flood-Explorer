using UnityEngine;
using TMPro;

public class AffectedBuildingsController : MonoBehaviour
{
    [Header("UI References")]
    public TMP_Text buildingCountValue;
    public TMP_Text footprintValue;
    public TMP_Text criticalFacilitiesValue;

    [Header("Statistics")]
    public int affectedBuildings;
    public float affectedFootprint;
    public int criticalFacilities;

    [Header("Testing")]
    public bool useDemoData = true;

    void Start()
    {
        if (useDemoData)
        {
            UpdateStatistics(1284, 310000f, 3);
        }
        else
        {
            ClearStatistics();
        }
    }

    public void UpdateStatistics(
        int buildings,
        float footprintSquareMeters,
        int critical)
    {
        affectedBuildings = Mathf.Max(0, buildings);

        affectedFootprint =
            Mathf.Max(0f, footprintSquareMeters);

        criticalFacilities =
            Mathf.Max(0, critical);

        RefreshDisplay();
    }

    public void RefreshDisplay()
    {
        buildingCountValue.text =
            affectedBuildings.ToString("N0");

        float hectares =
            affectedFootprint / 10000f;

        footprintValue.text =
            hectares.ToString("0.#") + " ha";

        criticalFacilitiesValue.text =
            criticalFacilities.ToString();
    }

    public void ClearStatistics()
    {
        affectedBuildings = 0;
        affectedFootprint = 0f;
        criticalFacilities = 0;

        buildingCountValue.text = "—";
        footprintValue.text = "—";
        criticalFacilitiesValue.text = "—";
    }
}