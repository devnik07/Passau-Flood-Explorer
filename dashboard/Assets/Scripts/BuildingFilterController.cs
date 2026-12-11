using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class BuildingFilterController : MonoBehaviour
{
    [Header("Map References")]
    public BuildingDatabase database;
    public PassauMapGenerator mapGenerator;
    public BuildingSelection buildingSelection;

    [Header("Category Filters")]
    public Toggle residentialToggle;
    public Toggle commercialToggle;
    public Toggle publicToggle;
    public Toggle otherToggle;

    [Header("Area Filter")]
    public Slider areaSlider;
    public TMP_Text areaLabel;

    [Header("Filter Results")]
    public int visibleBuildings;
    public int hiddenBuildings;
    public float minimumArea;

    private Coroutine pendingFilter;

    IEnumerator Start()
    {
        // Wait until the map and database are ready.

        while (!database.isLoaded ||
               mapGenerator.transform.Find(
                   "Buildings") == null)
        {
            yield return null;
        }

        residentialToggle.onValueChanged.AddListener(
            OnCategoryChanged);

        commercialToggle.onValueChanged.AddListener(
            OnCategoryChanged);

        publicToggle.onValueChanged.AddListener(
            OnCategoryChanged);

        otherToggle.onValueChanged.AddListener(
            OnCategoryChanged);

        areaSlider.onValueChanged.AddListener(
            OnAreaChanged);

        ApplyFilters();
    }

    void OnCategoryChanged(bool value)
    {
        ScheduleFilter();
    }

    void OnAreaChanged(float value)
    {
        minimumArea = value;

        UpdateAreaLabel();

        ScheduleFilter();
    }

    void ScheduleFilter()
    {
        if (pendingFilter != null)
        {
            StopCoroutine(pendingFilter);
        }

        pendingFilter =
            StartCoroutine(DelayedFilter());
    }

    IEnumerator DelayedFilter()
    {
        yield return new WaitForSecondsRealtime(
            0.15f);

        pendingFilter = null;

        ApplyFilters();
    }

    public void ApplyFilters()
    {
        if (!database.isLoaded)
            return;

        minimumArea = areaSlider.value;

        visibleBuildings = 0;
        hiddenBuildings = 0;

        foreach (BuildingData building
                 in database.buildings)
        {
            bool categoryAllowed = false;

            switch (building.category)
            {
                case BuildingCategory.Residential:

                    categoryAllowed =
                        residentialToggle.isOn;
                    break;

                case BuildingCategory.Commercial:

                    categoryAllowed =
                        commercialToggle.isOn;
                    break;

                case BuildingCategory.Public:

                    categoryAllowed =
                        publicToggle.isOn;
                    break;

                case BuildingCategory.Other:

                    categoryAllowed =
                        otherToggle.isOn;
                    break;
            }

            bool areaAllowed =
                building.area >= minimumArea;

            building.isVisible =
                categoryAllowed && areaAllowed;

            if (building.isVisible)
                visibleBuildings++;
            else
                hiddenBuildings++;
        }

        // Clear selection if its building
        // is no longer visible.

        if (buildingSelection != null &&
            !string.IsNullOrEmpty(
                buildingSelection.selectedBuildingId))
        {
            BuildingData selected =
                database.GetBuildingById(
                    buildingSelection.selectedBuildingId);

            if (selected == null ||
                !selected.isVisible)
            {
                buildingSelection.ClearSelection();
            }
        }

        mapGenerator.RefreshBuildingMesh(
            database.buildings);

        UpdateAreaLabel();

        Debug.Log(
            "Visible buildings: " +
            visibleBuildings +
            " | Hidden buildings: " +
            hiddenBuildings
        );
    }

    void UpdateAreaLabel()
    {
        areaLabel.text =
            "Min. area: " +
            minimumArea.ToString("0") +
            " m²";
    }

    public void ResetFilters()
    {
        residentialToggle.SetIsOnWithoutNotify(true);
        commercialToggle.SetIsOnWithoutNotify(true);
        publicToggle.SetIsOnWithoutNotify(true);
        otherToggle.SetIsOnWithoutNotify(true);

        areaSlider.SetValueWithoutNotify(0f);

        if (pendingFilter != null)
        {
            StopCoroutine(pendingFilter);
            pendingFilter = null;
        }

        ApplyFilters();
    }
}