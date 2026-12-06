using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings tab bar: switches the visible page and recolours the selected tab.
/// </summary>
public class TabControl : MonoBehaviour
{
    // MARK: References

    [Header("References")]
    [SerializeField]
    private Button[] tabButtons;

    [SerializeField]
    private GameObject[] pages;

    // MARK: Tab Sprites

    [Header("Tab Sprites")]
    [SerializeField]
    private Sprite tabActiveSprite;

    [SerializeField]
    private Sprite tabInactiveSprite;

    // MARK: State

    private Image[] tabImages;

    // MARK: Lifecycle

    private void Awake()
    {
        tabImages = new Image[tabButtons.Length];

        for (int i = 0; i < tabButtons.Length; i++)
        {
            tabImages[i] = tabButtons[i].GetComponent<Image>();

            int tabIndex = i;
            tabButtons[i].onClick.AddListener(() => SelectTab(tabIndex));
        }
    }

    private void Start()
    {
        SelectTab(FindFirstVisibleTab());
    }

    private int FindFirstVisibleTab()
    {
        for (int i = 0; i < tabButtons.Length; i++)
        {
            if (tabButtons[i] != null && tabButtons[i].gameObject.activeSelf)
            {
                return i;
            }
        }

        return 0;
    }

    // MARK: Tabs

    /// <summary>Shows the page and highlights the tab at the given index.</summary>
    private void SelectTab(int tabIndex)
    {
        for (int i = 0; i < tabButtons.Length; i++)
        {
            bool isActive = i == tabIndex;

            if (pages[i] != null)
            {
                pages[i].SetActive(isActive);
            }

            if (tabImages[i] != null)
            {
                tabImages[i].sprite = isActive ? tabActiveSprite : tabInactiveSprite;
            }
        }

        AudioManager.Instance.PlaySelectSoundEffect();
    }
}
