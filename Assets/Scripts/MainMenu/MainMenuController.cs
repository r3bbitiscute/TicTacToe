using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Main menu flow: play → game-mode selection → join-room prompt, plus create room, join room and
/// settings. Handles the button animations, the menu canvases and the room-code form.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    // MARK: Constants

    private const string ButtonPressAnimation = "ButtonAnimation";
    private const string SubmitButtonAnimation = "SubmitButtonAnimation";
    private const string MainMenuTable = "MainMenu";
    private const string SinglePlayerSceneName = "SingleplayerGameScene";

    // MARK: Main Menu Buttons

    [Header("Main Menu Buttons")]
    [SerializeField]
    private Button playButton;

    [SerializeField]
    private Button settingsButton;

    [SerializeField]
    private Button creditButton;

    // MARK: Loading Messages

    // The table/key pairs are filled in here so the component works in a scene that was saved
    // before these fields existed; the Inspector still shows (and can override) the values.
    [Header("Loading Messages")]
    [SerializeField]
    private LocalizedString creatingRoomString = new LocalizedString(
        MainMenuTable,
        "mainMenu.creating_room"
    );

    [SerializeField]
    private LocalizedString joiningRoomString = new LocalizedString(
        MainMenuTable,
        "mainMenu.joining_room"
    );

    // MARK: Single Player

    [Header("Single Player")]
    [SerializeField]
    [FormerlySerializedAs("PVEButton")]
    private Button singlePlayerButton;

    // MARK: Create Room

    [Header("Create Room")]
    [SerializeField]
    private Button createRoomButton;

    // MARK: Join Room

    [Header("Join Room")]
    [SerializeField]
    private Button joinRoomButton;

    [SerializeField]
    private Button backButton;

    [SerializeField]
    private Button joinRoomSubmitButton;

    [SerializeField]
    private TMP_InputField roomCodeInputField;

    // MARK: Canvases

    [Header("Canvases")]
    [SerializeField]
    private GameObject mainMenuCanvas;

    [SerializeField]
    private GameObject selectGameModeCanvas;

    [SerializeField]
    private GameObject joinRoomCanvas;

    // MARK: Animators

    private Animator playButtonAnimator;
    private Animator settingsButtonAnimator;
    private Animator creditButtonAnimator;
    private Animator joinRoomButtonAnimator;
    private Animator backButtonAnimator;
    private Animator singlePlayerButtonAnimator;
    private Animator createRoomButtonAnimator;
    private Animator joinRoomSubmitButtonAnimator;

    // MARK: State

    /// <summary>True while a room is being created or joined; stops a second request from starting.</summary>
    private bool isStartingSession;

    // MARK: Lifecycle

    private void Awake()
    {
        playButtonAnimator = playButton.GetComponent<Animator>();
        settingsButtonAnimator = settingsButton.GetComponent<Animator>();
        creditButtonAnimator = creditButton.GetComponent<Animator>();
        joinRoomButtonAnimator = joinRoomButton.GetComponent<Animator>();
        backButtonAnimator = backButton.GetComponent<Animator>();
        singlePlayerButtonAnimator = singlePlayerButton.GetComponent<Animator>();
        createRoomButtonAnimator = createRoomButton.GetComponent<Animator>();
        joinRoomSubmitButtonAnimator = joinRoomSubmitButton.GetComponent<Animator>();

        playButton.onClick.AddListener(HandlePlayButtonClicked);
        settingsButton.onClick.AddListener(HandleSettingsButtonClicked);
        joinRoomButton.onClick.AddListener(HandleJoinRoomButtonClicked);
        backButton.onClick.AddListener(HandleBackButtonClicked);
        createRoomButton.onClick.AddListener(HandleCreateRoomButtonClicked);
        joinRoomSubmitButton.onClick.AddListener(HandleJoinRoomSubmitButtonClicked);
        creditButton.onClick.AddListener(HandleCreditButtonClicked);
        singlePlayerButton.onClick.AddListener(HandleSinglePlayerButtonClicked);

        // Pressing Enter in the code field joins, which is faster than moving to the button.
        roomCodeInputField.onSubmit.AddListener(HandleRoomCodeSubmitted);
    }

    // MARK: Session Handlers

    private async void HandleCreateRoomButtonClicked()
    {
        if (isStartingSession)
        {
            return;
        }

        isStartingSession = true;
        PlayButtonAnimation(createRoomButtonAnimator);

        createRoomButton.interactable = false;
        LoadingScreen.Instance.Show(creatingRoomString, HandleSessionRequestTimedOut);

        try
        {
            // No Hide() on success: the overlay stays up until the game scene has loaded.
            await RelayRoomManager.Instance.CreateRoomAsync();
        }
        catch (Exception exception)
        {
            Debug.LogError($"[MainMenuController] Failed to create a room: {exception}");
            LoadingScreen.Instance.Hide();
            AudioManager.Instance.PlayErrorSoundEffect();
            createRoomButton.interactable = true;
            isStartingSession = false;
        }
    }

    private async void HandleJoinRoomSubmitButtonClicked()
    {
        if (isStartingSession)
        {
            return;
        }

        // Clean the code before showing the overlay, so an empty field never leaves it stuck.
        string roomCode = RelayRoomManager.NormalizeJoinCode(roomCodeInputField.text);

        if (string.IsNullOrEmpty(roomCode))
        {
            AudioManager.Instance.PlayErrorSoundEffect();
            return;
        }

        isStartingSession = true;
        roomCodeInputField.text = roomCode;
        PlayButtonAnimation(
            joinRoomSubmitButtonAnimator,
            playSoundEffect: false,
            SubmitButtonAnimation
        );

        joinRoomSubmitButton.interactable = false;
        LoadingScreen.Instance.Show(joiningRoomString, HandleSessionRequestTimedOut);

        try
        {
            await RelayRoomManager.Instance.JoinRoomAsync(roomCode);
            AudioManager.Instance.PlaySelectSoundEffect();
        }
        catch (Exception exception)
        {
            Debug.LogError($"[MainMenuController] Failed to join a room: {exception}");
            LoadingScreen.Instance.Hide();
            AudioManager.Instance.PlayErrorSoundEffect();
            joinRoomSubmitButton.interactable = true;
            isStartingSession = false;
        }
    }

    private void HandleRoomCodeSubmitted(string submittedCode) =>
        HandleJoinRoomSubmitButtonClicked();

    /// <summary>
    /// Runs when Relay never answers. Without it the menu would stay locked behind a disabled button,
    /// because nothing else resets the starting flag once the overlay closes.
    /// </summary>
    private void HandleSessionRequestTimedOut()
    {
        Debug.LogWarning(
            "[MainMenuController] The session request timed out; the menu is usable again."
        );
        AudioManager.Instance.PlayErrorSoundEffect();

        createRoomButton.interactable = true;
        joinRoomSubmitButton.interactable = true;
        isStartingSession = false;
    }

    // MARK: Single Player Handler

    private void HandleSinglePlayerButtonClicked()
    {
        if (isStartingSession)
        {
            return;
        }

        isStartingSession = true;
        PlayButtonAnimation(singlePlayerButtonAnimator);

        singlePlayerButton.interactable = false;
        LoadingScreen.Instance.Show(creatingRoomString, HandleSessionRequestTimedOut);

        try
        {
            SceneManager.LoadScene(SinglePlayerSceneName);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"[MainMenuController] Failed to start the single player game: {exception}"
            );
            LoadingScreen.Instance.Hide();
            AudioManager.Instance.PlayErrorSoundEffect();
            singlePlayerButton.interactable = true;
            isStartingSession = false;
        }
    }

    // MARK: Navigation Handlers

    private void HandlePlayButtonClicked()
    {
        PlayButtonAnimation(playButtonAnimator);
        mainMenuCanvas.SetActive(false);
        selectGameModeCanvas.SetActive(true);
    }

    private void HandleSettingsButtonClicked()
    {
        PlayButtonAnimation(settingsButtonAnimator);
        SettingsCanvasManager.Instance.OpenSettings();
    }

    private void HandleJoinRoomButtonClicked()
    {
        PlayButtonAnimation(joinRoomButtonAnimator);
        selectGameModeCanvas.SetActive(false);
        joinRoomCanvas.SetActive(true);
    }

    private void HandleBackButtonClicked()
    {
        PlayButtonAnimation(backButtonAnimator);
        joinRoomCanvas.SetActive(false);
        mainMenuCanvas.SetActive(true);
    }

    private void HandleCreditButtonClicked()
    {
        PlayButtonAnimation(creditButtonAnimator);
    }

    // MARK: Helpers

    /// <summary>Plays the button's press animation and, unless asked not to, the UI select sound.</summary>
    private static void PlayButtonAnimation(
        Animator animator,
        bool playSoundEffect = true,
        string animationStateName = ButtonPressAnimation
    )
    {
        if (animator != null)
        {
            animator.Play(animationStateName);
        }

        if (playSoundEffect)
        {
            AudioManager.Instance.PlaySelectSoundEffect();
        }
    }
}
