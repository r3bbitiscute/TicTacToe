using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

/// <summary>
/// The sign that slides into the main menu to explain why the last session ended.
/// The reason is read once from <see cref="SessionEndInfo"/>; with no reason the sign stays away.
/// The message itself comes from the "Game" string table.
/// </summary>
public class ErrorSign : MonoBehaviour
{
    // MARK: Constants

    private const float SlideSeconds = 0.5f;
    private const float HoldSeconds = 2f;
    private const string GameTable = "Game";

    // MARK: References

    [Header("Error")]
    [SerializeField]
    private TextMeshProUGUI errorText;

    [SerializeField]
    private GameObject errorSign;

    [SerializeField]
    private Vector2 errorSignStartPosition;

    [SerializeField]
    private Vector2 errorSignTargetPosition;

    // The table/key pairs are filled in here so the component works in a scene that was saved
    // before these fields existed; the Inspector still shows (and can override) the values.
    [Header("Localized Strings")]
    [SerializeField]
    private LocalizedString hostLeftString = new LocalizedString(GameTable, "game.host_left");

    [SerializeField]
    private LocalizedString opponentLeftString = new LocalizedString(
        GameTable,
        "game.opponent_left"
    );

    [SerializeField]
    private LocalizedString connectionLostString = new LocalizedString(
        GameTable,
        "game.connection_lost"
    );

    [SerializeField]
    private LocalizedString youLeftString = new LocalizedString(GameTable, "game.you_left");

    // MARK: State

    private RectTransform errorSignRectTransform;

    // MARK: Lifecycle

    private void Awake()
    {
        errorSignRectTransform = errorSign.GetComponent<RectTransform>();
        errorSignRectTransform.anchoredPosition = errorSignStartPosition;
    }

    private IEnumerator Start()
    {
        SessionEndReason reason = SessionEndInfo.TakeReason();
        errorText.gameObject.SetActive(reason != SessionEndReason.None);

        if (reason == SessionEndReason.None)
        {
            yield break;
        }

        LocalizedText.Set(errorText, GetMessageSource(reason));
        yield return SlideTo(errorSignTargetPosition, SlideSeconds);
        yield return new WaitForSecondsRealtime(HoldSeconds);
        yield return SlideTo(errorSignStartPosition, SlideSeconds);
    }

    // MARK: Presentation

    private LocalizedString GetMessageSource(SessionEndReason reason) =>
        reason switch
        {
            SessionEndReason.HostLeft => hostLeftString,
            SessionEndReason.OpponentLeft => opponentLeftString,
            SessionEndReason.ConnectionLost => connectionLostString,
            SessionEndReason.YouLeft => youLeftString,
            _ => null,
        };

    /// <summary>Animates the sign to <paramref name="target"/> using unscaled time, so it also plays while paused.</summary>
    private IEnumerator SlideTo(Vector2 target, float duration)
    {
        Vector2 start = errorSignRectTransform.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            errorSignRectTransform.anchoredPosition = Vector2.Lerp(
                start,
                target,
                elapsed / duration
            );
            yield return null;
        }

        errorSignRectTransform.anchoredPosition = target;
    }
}
