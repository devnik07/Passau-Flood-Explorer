using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class ScenarioController : MonoBehaviour
{
    public enum ScenarioMode
    {
        Historical,
        Custom,
        WarningLevel
    }

    [Header("Scenario Controls")]
    public Toggle historicalToggle;
    public Toggle customToggle;
    public Toggle warningToggle;

    [Header("Dropdown")]
    public TMP_Dropdown scenarioDropdown;

    [Header("Simulation Speed")]
    public Slider speedSlider;
    public TMP_Text speedLabel;

    [Header("Current Simulation Settings")]
    public ScenarioMode currentMode;
    public string selectedScenario;
    public float simulationSpeed = 1f;

    void Start()
    {
        historicalToggle.onValueChanged.AddListener(
            OnHistoricalSelected);

        customToggle.onValueChanged.AddListener(
            OnCustomSelected);

        warningToggle.onValueChanged.AddListener(
            OnWarningSelected);

        scenarioDropdown.onValueChanged.AddListener(
            OnScenarioChanged);

        speedSlider.onValueChanged.AddListener(
            OnSpeedChanged);

        historicalToggle.isOn = true;

        SetMode(ScenarioMode.Historical);

        OnSpeedChanged(speedSlider.value);
    }

    void OnHistoricalSelected(bool selected)
    {
        if (selected)
            SetMode(ScenarioMode.Historical);
    }

    void OnCustomSelected(bool selected)
    {
        if (selected)
            SetMode(ScenarioMode.Custom);
    }

    void OnWarningSelected(bool selected)
    {
        if (selected)
            SetMode(ScenarioMode.WarningLevel);
    }

    void SetMode(ScenarioMode mode)
    {
        currentMode = mode;

        scenarioDropdown.ClearOptions();

        List<string> options = new List<string>();

        switch (mode)
        {
            case ScenarioMode.Historical:

                options.Add("June 2013 flood");
                options.Add("July 1954 flood");

                break;

            case ScenarioMode.Custom:

                options.Add("Custom water levels");

                break;

            case ScenarioMode.WarningLevel:

                options.Add("Warning level 1");
                options.Add("Warning level 2");
                options.Add("Warning level 3");
                options.Add("Warning level 4");

                break;
        }

        scenarioDropdown.AddOptions(options);

        scenarioDropdown.SetValueWithoutNotify(0);

        scenarioDropdown.RefreshShownValue();

        OnScenarioChanged(0);
    }

    void OnScenarioChanged(int index)
    {
        selectedScenario =
            scenarioDropdown.options[index].text;

        Debug.Log("Selected scenario: " +
                  selectedScenario);
    }

    void OnSpeedChanged(float value)
    {
        simulationSpeed = Mathf.Pow(2, value);

        speedLabel.text =
            "Simulation speed: " +
            simulationSpeed.ToString("0") + "x";

        Debug.Log("Simulation speed: " +
                  simulationSpeed + "x");
    }
}