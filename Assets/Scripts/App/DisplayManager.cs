using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// Applies the saved display mode and resolution at startup, and handles the
/// display-mode / resolution dropdowns in the settings menu.
/// </summary>
public class DisplayManager : MonoBehaviour
{
    // MARK: Constants

    private const string DisplayModeKey = "display";
    private const string ResolutionWidthKey = "resolutionWidth";
    private const string ResolutionHeightKey = "resolutionHeight";
    private const string SettingsTable = "Settings";

    // MARK: Display Mode

    /// <summary>Option order of the display dropdown; the integer value is what gets saved.</summary>
    private enum DisplayMode
    {
        FullScreen = 0,
        Borderless = 1,
        Windowed = 2,
    }

    // MARK: References

    [Header("Dropdowns")]
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [SerializeField] private TMP_Dropdown displayDropdown;

    // The table/key pairs are filled in here so the component works in a scene that was saved
    // before these fields existed; the Inspector still shows (and can override) the values.
    // The enum order above must stay in step with this list.
    [Header("Localized Strings")]
    [SerializeField] private LocalizedString fullScreenString = new LocalizedString(SettingsTable, "settings.fullscreen");
    [SerializeField] private LocalizedString borderlessString = new LocalizedString(SettingsTable, "settings.borderless");
    [SerializeField] private LocalizedString windowedString = new LocalizedString(SettingsTable, "settings.windowed");

    // MARK: State

    private static DisplayManager currentInstance;
    private Resolution[] availableResolutions;

    // MARK: Lifecycle

    private void Awake()
    {
        // Keep a single instance alive across scenes.
        if (currentInstance == null)
        {
            currentInstance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        BuildDisplayDropdown();
        BuildResolutionDropdown();

        if (HasSavedDisplaySettings())
        {
            LoadSavedDisplaySettings();
        }
        else
        {
            ApplyDefaultDisplaySettings();
        }
    }

    // MARK: Startup Settings

    private static bool HasSavedDisplaySettings()
    {
        return PlayerPrefs.HasKey(DisplayModeKey)
            && PlayerPrefs.HasKey(ResolutionWidthKey)
            && PlayerPrefs.HasKey(ResolutionHeightKey);
    }

    /// <summary>Uses the desktop's current resolution in exclusive fullscreen the first time the game runs.</summary>
    private void ApplyDefaultDisplaySettings()
    {
        Resolution desktopResolution = Screen.currentResolution;

        Screen.fullScreenMode = FullScreenMode.ExclusiveFullScreen;
        Screen.SetResolution(desktopResolution.width, desktopResolution.height, Screen.fullScreenMode);

        PlayerPrefs.SetInt(DisplayModeKey, (int)DisplayMode.FullScreen);
        PlayerPrefs.SetInt(ResolutionWidthKey, desktopResolution.width);
        PlayerPrefs.SetInt(ResolutionHeightKey, desktopResolution.height);
        PlayerPrefs.Save();

        RefreshDropdownSelections(desktopResolution.width, desktopResolution.height);
    }

    /// <summary>Re-applies the saved display mode and resolution.</summary>
    private void LoadSavedDisplaySettings()
    {
        int width = PlayerPrefs.GetInt(ResolutionWidthKey);
        int height = PlayerPrefs.GetInt(ResolutionHeightKey);

        ApplyDisplayMode((DisplayMode)PlayerPrefs.GetInt(DisplayModeKey));
        Screen.SetResolution(width, height, Screen.fullScreenMode);

        RefreshDropdownSelections(width, height);
    }

    // MARK: Dropdown Setup

    /// <summary>
    /// Rebuilds the display-mode options from the string table. The labels are set here instead of
    /// being stored on the dropdown, because a dropdown's m_Options is plain text that no
    /// LocalizeStringEvent can reach.
    /// </summary>
    private void BuildDisplayDropdown()
    {
        displayDropdown.ClearOptions();
        displayDropdown.AddOptions(new List<string>
        {
            fullScreenString.GetLocalizedString(),
            borderlessString.GetLocalizedString(),
            windowedString.GetLocalizedString(),
        });

        displayDropdown.SetValueWithoutNotify(PlayerPrefs.GetInt(DisplayModeKey, (int)DisplayMode.FullScreen));
        displayDropdown.RefreshShownValue();
    }

    private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

    /// <summary>Rebuilds the labels in the new language and keeps the selected entry.</summary>
    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (displayDropdown == null)
        {
            return;
        }

        BuildDisplayDropdown();
    }

    /// <summary>Fills the resolution dropdown with every resolution reported by the display.</summary>
    private void BuildResolutionDropdown()
    {
        availableResolutions = Screen.resolutions;

        var options = new List<string>(availableResolutions.Length);
        foreach (Resolution resolution in availableResolutions)
        {
            options.Add(resolution.ToString());
        }

        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(options);
        resolutionDropdown.RefreshShownValue();
    }

    /// <summary>
    /// Selects the dropdown entries that match the saved preferences without firing their change events.
    /// </summary>
    private void RefreshDropdownSelections(int width, int height)
    {
        displayDropdown.SetValueWithoutNotify(PlayerPrefs.GetInt(DisplayModeKey, (int)DisplayMode.FullScreen));
        displayDropdown.RefreshShownValue();

        for (int i = 0; i < availableResolutions.Length; i++)
        {
            if (availableResolutions[i].width == width && availableResolutions[i].height == height)
            {
                resolutionDropdown.SetValueWithoutNotify(i);
                resolutionDropdown.RefreshShownValue();
                return;
            }
        }
    }

    // MARK: Dropdown Callbacks

    /// <summary>Changes the fullscreen mode. Bound to the display dropdown's onValueChanged.</summary>
    public void OnDisplayDropdownValueChange(int index)
    {
        ApplyDisplayMode((DisplayMode)index);
    }

    /// <summary>Applies the resolution picked in the dropdown. Bound to the resolution dropdown's onValueChanged.</summary>
    public void OnResolutionDropdownValueChange()
    {
        int resolutionIndex = resolutionDropdown.value;
        if (resolutionIndex < 0 || resolutionIndex >= availableResolutions.Length)
        {
            return;
        }

        Resolution resolution = availableResolutions[resolutionIndex];
        Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreenMode);

        PlayerPrefs.SetInt(ResolutionWidthKey, resolution.width);
        PlayerPrefs.SetInt(ResolutionHeightKey, resolution.height);
        PlayerPrefs.Save();
    }

    // MARK: Helpers

    /// <summary>Switches the window mode and remembers the choice.</summary>
    private void ApplyDisplayMode(DisplayMode mode)
    {
        Screen.fullScreenMode = mode switch
        {
            DisplayMode.Borderless => FullScreenMode.FullScreenWindow,
            DisplayMode.Windowed => FullScreenMode.Windowed,
            _ => FullScreenMode.ExclusiveFullScreen,
        };

        PlayerPrefs.SetInt(DisplayModeKey, (int)mode);
        PlayerPrefs.Save();
    }
}
