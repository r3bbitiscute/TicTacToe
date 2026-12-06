using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// Fills the settings language dropdown from the locales Localization has loaded and applies
/// the player's choice.
///
/// This component lives on a root object in GameBoot, and GameBootstrap immediately hands over
/// to MainMenu with LoadSceneMode.Single. Populating the dropdown must wait for
/// LocalizationSettings.InitializationOperation, which needs several frames, so the object has
/// to survive that scene change: otherwise the coroutine is destroyed before it adds a single
/// option and the dropdown stays empty.
/// </summary>
public class LanguageControl : MonoBehaviour
{
    // MARK: Constants

    private const string LanguageKey = "LanguageKey";

    // MARK: References

    [SerializeField] private TMP_Dropdown languageDropdown;

    // MARK: State

    private static LanguageControl instance;

    // MARK: Lifecycle

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning("[LanguageControl] A duplicate instance was found; the newest one is kept.");
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        if (languageDropdown == null)
        {
            Debug.LogError("[LanguageControl] The language dropdown reference is missing.");
            return;
        }

        languageDropdown.onValueChanged.RemoveListener(OnLanguageDropdownValueChange);
        languageDropdown.onValueChanged.AddListener(OnLanguageDropdownValueChange);
    }

    private void Start()
    {
        StartCoroutine(InitializeDropdown());
    }

    private void OnDestroy()
    {
        if (instance != this)
        {
            return;
        }

        instance = null;
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

        if (languageDropdown != null)
        {
            languageDropdown.onValueChanged.RemoveListener(OnLanguageDropdownValueChange);
        }
    }

    // MARK: Initialization

    private IEnumerator InitializeDropdown()
    {
        yield return LocalizationSettings.InitializationOperation;

        var locales = LocalizationSettings.AvailableLocales.Locales;
        if (locales.Count == 0)
        {
            Debug.LogError("[LanguageControl] Localization reported no available locales; the dropdown stays empty.");
            yield break;
        }

        languageDropdown.ClearOptions();

        var options = new List<TMP_Dropdown.OptionData>(locales.Count);
        foreach (var locale in locales)
        {
            options.Add(new TMP_Dropdown.OptionData(GetDisplayName(locale)));
        }

        languageDropdown.AddOptions(options);

        // The startup selectors normally pick a locale; fall back to the first one so the
        // caption never stays blank.
        if (LocalizationSettings.SelectedLocale == null)
        {
            LocalizationSettings.SelectedLocale = locales[0];
        }

        ApplySavedLanguage(locales);
        RefreshCaption();

        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    /// <summary>Restores the locale used last session; an unknown value keeps the startup pick.</summary>
    private static void ApplySavedLanguage(List<Locale> locales)
    {
        string savedCode = PlayerPrefs.GetString(LanguageKey, string.Empty);
        if (string.IsNullOrEmpty(savedCode))
        {
            return;
        }

        Locale saved = locales.Find(locale => locale.Identifier.Code == savedCode);
        if (saved != null)
        {
            LocalizationSettings.SelectedLocale = saved;
        }
    }

    // MARK: Dropdown

    /// <summary>Shows the active locale in the box; also runs when something else changes it.</summary>
    private void RefreshCaption()
    {
        var locales = LocalizationSettings.AvailableLocales.Locales;
        int index = locales.IndexOf(LocalizationSettings.SelectedLocale);
        if (index < 0)
        {
            return;
        }

        languageDropdown.SetValueWithoutNotify(index);
        languageDropdown.RefreshShownValue();
    }

    private void HandleSelectedLocaleChanged(Locale locale) => RefreshCaption();

    /// <summary>Applies the picked language and remembers it by code.</summary>
    public void OnLanguageDropdownValueChange(int index)
    {
        var locales = LocalizationSettings.AvailableLocales.Locales;
        if (index < 0 || index >= locales.Count)
        {
            return;
        }

        Locale locale = locales[index];
        LocalizationSettings.SelectedLocale = locale;
        PlayerPrefs.SetString(LanguageKey, locale.Identifier.Code);
        PlayerPrefs.Save();
    }

    // MARK: Helper
    /// <summary>
    /// Returns the language name as that language writes it.
    /// </summary>
    private static string GetDisplayName(Locale locale)
    {
        var culture = locale.Identifier.CultureInfo;
        if (culture == null)
        {
            return locale.Identifier.Code;
        }

        return culture.NativeName.Split('(')[0].Trim();
    }
}
