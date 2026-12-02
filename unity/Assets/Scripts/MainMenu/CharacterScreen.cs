using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The character-select screen: shows the stand, and handles Save, Play and Exit.
// The teammate who builds the avatars calls Choose(index) from each slot button.
// Runs before MenuManager so the stand is hidden again when MenuManager hides this panel at start.
[DefaultExecutionOrder(-100)]
public class CharacterScreen : MonoBehaviour
{
    public GameObject stand;            // CharacterStand
    public TMP_InputField nameInput;    // PLAYER NAME field
    public Button saveButton;
    public Button playButton;
    public Button exitButton;

    public const string AvatarKey = "avatarIndex";
    public const string NameKey = "playerName";
    public const string DefaultName = "Player_One";

    int pending;                        // avatar picked on this screen
    int savedAvatar;
    string savedName;

    GameObject titleObject;             // the big game title; hidden while this screen is open
    CanvasGroup titleGroup;
    float titleAlpha = 1f;

    public static int SavedAvatar { get { return PlayerPrefs.GetInt(AvatarKey, 0); } }
    public static string SavedName { get { return PlayerPrefs.GetString(NameKey, DefaultName); } }

    void Awake()
    {
        if (saveButton != null) saveButton.onClick.AddListener(Save);
        if (playButton != null) playButton.onClick.AddListener(Play);
        if (exitButton != null) exitButton.onClick.AddListener(Exit);
        if (nameInput != null) nameInput.characterLimit = 16;

        Transform t = transform.parent != null ? transform.parent.Find("TitleGroup") : null;
        if (t != null) titleObject = t.gameObject;
    }

    void OnEnable()
    {
        savedAvatar = SavedAvatar;
        savedName = SavedName;
        pending = savedAvatar;
        if (nameInput != null) nameInput.text = savedName;
        if (stand != null) stand.SetActive(true);
        SetTitleHidden(true);
    }

    void OnDisable()
    {
        if (stand != null) stand.SetActive(false);
        SetTitleHidden(false);
    }

    void SetTitleHidden(bool hidden)
    {
        if (titleObject == null) return;
        if (titleGroup == null)
        {
            titleGroup = titleObject.GetComponent<CanvasGroup>();
            if (titleGroup == null) titleGroup = titleObject.AddComponent<CanvasGroup>();
        }
        if (hidden) { titleAlpha = titleGroup.alpha; titleGroup.alpha = 0f; }
        else titleGroup.alpha = titleAlpha;
    }

    // Called by each avatar slot (the teammate hooks this up).
    public void Choose(int index)
    {
        pending = index;
    }

    void Save()
    {
        savedAvatar = pending;
        savedName = CleanName();
        PlayerPrefs.SetInt(AvatarKey, savedAvatar);
        PlayerPrefs.SetString(NameKey, savedName);
        PlayerPrefs.Save();
        MenuManager.Instance.PlayClick();
        MenuManager.Instance.Toast("SAVED: " + savedName);
    }

    void Play()
    {
        Save();
        GoToLobby();
    }

    void Exit()
    {
        pending = savedAvatar;          // discard changes
        if (nameInput != null) nameInput.text = savedName;
        MenuManager.Instance.PlayClick();
        GoToLobby();
    }

    string CleanName()
    {
        if (nameInput == null) return DefaultName;
        string n = nameInput.text.Trim();
        return string.IsNullOrEmpty(n) ? DefaultName : n;
    }

    void GoToLobby()
    {
        MenuManager.Instance.Show(MenuManager.Instance.mainGroup);
    }
}
