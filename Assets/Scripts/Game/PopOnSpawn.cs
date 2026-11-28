using System.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Plays a short "pop" (scale from zero, overshoot, settle) when this object is spawned.
/// The animation is purely local and runs on every peer, so the board looks the same for
/// the host and the client without synchronising the scale over the network.
/// It scales relative to the prefab's own scale, so the same component works for marks
/// and win lines of any size.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkObject))]
public class PopOnSpawn : NetworkBehaviour
{
    // MARK: Inspector

    [Header("Pop Animation")]
    [Tooltip("How long the whole animation takes, in seconds.")]
    [SerializeField, Min(0.01f)] private float popDuration = 0.2f;
    [Tooltip("How much bigger than normal the object gets at the peak of the pop.")]
    [SerializeField, Min(1f)] private float peakScaleMultiplier = 1.2f;
    [Tooltip("When the peak is reached, as a fraction of the animation (0-1).")]
    [SerializeField, Range(0.1f, 0.95f)] private float peakProgress = 0.7f;

    // MARK: State

    /// <summary>The scale the prefab was authored with; the animation always returns to it.</summary>
    private Vector3 defaultScale;
    private Coroutine popRoutine;

    // MARK: Lifecycle

    private void Awake()
    {
        defaultScale = transform.localScale;
    }

    public override void OnNetworkSpawn()
    {
        Play();
    }

    public override void OnNetworkDespawn()
    {
        Stop();
    }

    // MARK: Animation

    private void Play()
    {
        Stop();
        popRoutine = StartCoroutine(PopAnimation());
    }

    private void Stop()
    {
        if (popRoutine == null)
        {
            return;
        }

        StopCoroutine(popRoutine);
        popRoutine = null;
    }

    private IEnumerator PopAnimation()
    {
        float elapsed = 0f;

        while (elapsed < popDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / popDuration);

            // Grow from nothing to the peak, then settle back to the prefab's own scale.
            float scaleMultiplier = progress < peakProgress
                ? Mathf.Lerp(0f, peakScaleMultiplier, progress / peakProgress)
                : Mathf.Lerp(peakScaleMultiplier, 1f, (progress - peakProgress) / (1f - peakProgress));

            transform.localScale = defaultScale * scaleMultiplier;
            yield return null;
        }

        transform.localScale = defaultScale;
        popRoutine = null;
    }
}
