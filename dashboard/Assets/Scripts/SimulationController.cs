using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class SimulationController : MonoBehaviour
{
    [Header("Existing Controllers")]
    public ScenarioController scenarioController;
    public Hydrograph hydrograph;

    [Header("Simulation Buttons")]
    public Button playButton;
    public Button pauseButton;
    public Button resetButton;

    [Header("Timeline")]
    public Slider timelineSlider;

    [Header("Display Texts")]
    public TMP_Text simulationDateText;
    public TMP_Text simulationStatusText;
    public TMP_Text playbackSpeedText;

    [Header("Simulation Settings")]
    public float durationInSeconds = 120f;

    [Range(0f, 1f)]
    public float currentTime = 0f;

    public bool isPlaying = false;

    private DateTime demoStartDate =
        new DateTime(2013, 6, 1, 0, 0, 0);

    private float demoDurationHours = 144f;

    void Start()
    {
        playButton.onClick.AddListener(PlaySimulation);
        pauseButton.onClick.AddListener(PauseSimulation);
        resetButton.onClick.AddListener(ResetSimulation);

        timelineSlider.onValueChanged.AddListener(
            OnTimelineChanged);

        ResetSimulation();
    }

    void Update()
    {
        float speed = scenarioController.simulationSpeed;

        if (isPlaying)
        {
            currentTime +=
                Time.unscaledDeltaTime * speed /
                Mathf.Max(1f, durationInSeconds);

            if (currentTime >= 1f)
            {
                currentTime = 1f;
                isPlaying = false;
            }
        }

        UpdateSimulationDisplay();
    }

    public void PlaySimulation()
    {
        if (currentTime >= 1f)
        {
            currentTime = 0f;
        }

        isPlaying = true;
    }

    public void PauseSimulation()
    {
        isPlaying = false;
    }

    public void ResetSimulation()
    {
        isPlaying = false;
        currentTime = 0f;

        UpdateSimulationDisplay();
    }

    public void OnTimelineChanged(float value)
    {
        isPlaying = false;

        currentTime = Mathf.Clamp01(value);

        UpdateSimulationDisplay();
    }

    void UpdateSimulationDisplay()
    {
        // Synchronize timeline and hydrograph.

        timelineSlider.SetValueWithoutNotify(
            currentTime);

        if (hydrograph.currentTime != currentTime)
        {
            hydrograph.SetSimulationTime(
                currentTime);
        }

        // Calculate the demonstration date.

        DateTime currentDate =
            demoStartDate.AddHours(
                currentTime * demoDurationHours);

        simulationDateText.text =
            currentDate.ToString("dd MMM yyyy, HH:mm");

        // Update playback speed.

        playbackSpeedText.text =
            scenarioController.simulationSpeed
            .ToString("0") + "x";

        // Update simulation status.

        string status;

        if (currentTime >= 1f)
        {
            status = "Completed";
        }
        else
        {
            status = isPlaying ? "Playing" : "Paused";
        }

        simulationStatusText.text =
            status + " | Demo data";
    }
}