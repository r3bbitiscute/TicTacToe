using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// The sign that slides into the main menu to explain why the last session ended.
/// The reason is read once from <see cref="SessionEndInfo"/>; with no reason the sign stays away.
/// </summary>
public class ErrorSign : MonoBehaviour
{
    // MARK: Constants

    private const float SlideSeconds = 0.5f;
    private const float HoldSeconds = 2f;

    // MARK: References

    [Header("Error")]
    [SerializeField] private TextMeshProUGUI errorText;
    [SerializeField] private GameObject errorSign;
    [SerializeField] private Vector2 errorSignStartPosition;
    [SerializeField] private Vector2 errorSignTargetPosition;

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

        errorText.text = GetMessage(reason);
        yield return SlideTo(errorSignTargetPosition, SlideSeconds);
        yield return new WaitForSecondsRealtime(HoldSeconds);
        yield return SlideTo(errorSignStartPosition, SlideSeconds);
    }

    // MARK: Presentation

    private static string GetMessage(SessionEndReason reason) => reason switch
    {
        SessionEndReason.HostLeft => "Host Left",
        SessionEndReason.OpponentLeft => "Opponent left the match",
        SessionEndReason.ConnectionLost => "Connection Lost",
        SessionEndReason.YouLeft => "You left the match",
        _ => string.Empty,
    };

    /// <summary>Animates the sign to <paramref name="target"/> using unscaled time, so it also plays while paused.</summary>
    private IEnumerator SlideTo(Vector2 target, float duration)
    {
        Vector2 start = errorSignRectTransform.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            errorSignRectTransform.anchoredPosition = Vector2.Lerp(start, target, elapsed / duration);
            yield return null;
        }

        errorSignRectTransform.anchoredPosition = target;
    }
}
