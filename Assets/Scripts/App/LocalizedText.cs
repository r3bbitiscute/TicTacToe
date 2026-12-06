using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>
/// Sets text from the localization tables without needing a <see cref="LocalizedString"/> asset.
/// </summary>
public static class LocalizedText
{
    // MARK: State

    private static bool isListeningForLocaleChanges;
    private static int localeVersion;

    // MARK: Public API

    /// <summary>
    /// Sets the text of a label. Nothing happens when the label or the text is missing.
    /// </summary>
    public static void Set(TMP_Text targetTMP, LocalizedString source, params object[] arguments)
    {
        if (targetTMP == null)
        {
            return;
        }

        Get(
            source,
            text =>
            {
                if (targetTMP != null)
                {
                    targetTMP.text = text;
                }
            },
            arguments
        );
    }

    /// <summary>
    /// Loads the text and passes it to <paramref name="onLoaded"/>.
    /// Text loaded after the language changed is dropped.
    /// </summary>
    public static void Get(
        LocalizedString source,
        Action<string> onLoaded,
        params object[] arguments
    )
    {
        if (onLoaded == null)
        {
            return;
        }

        if (source == null || source.IsEmpty)
        {
            onLoaded(string.Empty);
            return;
        }

        EnsureListeningForLocaleChanges();

        int versionAtRequest = localeVersion;

        AsyncOperationHandle<string> operation =
            arguments == null || arguments.Length == 0
                ? source.GetLocalizedStringAsync()
                : source.GetLocalizedStringAsync(arguments);

        operation.Completed += handle =>
        {
            // Drop text that was loaded for an older language.
            if (versionAtRequest != localeVersion)
            {
                return;
            }

            if (handle.Status != AsyncOperationStatus.Succeeded)
            {
                Debug.LogError(
                    $"[LocalizedText] Could not load {source.TableReference} / {source.TableEntryReference}."
                );
            }

            onLoaded(handle.Result);
        };
    }

    // MARK: Language Tracking

    /// <summary>
    /// Subscribes to language changes the first time it is needed.
    /// </summary>
    private static void EnsureListeningForLocaleChanges()
    {
        if (isListeningForLocaleChanges)
        {
            return;
        }

        isListeningForLocaleChanges = true;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    /// <summary>
    /// Counts language changes so older loads can be dropped.
    /// </summary>
    private static void HandleSelectedLocaleChanged(Locale locale) => localeVersion++;
}
