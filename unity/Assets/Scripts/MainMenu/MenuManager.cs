using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Controls the main menu: button clicks, smooth panel transitions, sounds and the Exit button.
// The vault opening sequence (Enter the Facility) is added in a later stage through OnEnterRequested.
public class MenuManager : MonoBehaviour
{
    public static MenuManager Instance { get; private set; }

    [Header("Panels")]
    public CanvasGroup mainGroup;
    public CanvasGroup howToGroup;
    public CanvasGroup settingsGroup;

    [Header("Main buttons")]
    public Button enterButton;
    public Button howToButton;
    public Button settingsButton;
    public Button exitButton;

    [Header("Panel back buttons")]
    public Button howToBack;
    public Button settingsBack;

    // NEW: Choose Your Character (the avatar list inside this panel is built by the avatar teammate)
    [Header("Character")]
    public CanvasGroup characterGroup;
    public Button characterButton;
    public Button characterBack;

    [Header("Feedback")]
    public TMP_Text toastText;

    [Header("Sound")]
    public AudioSource audioSource;
    public AudioClip hoverClip;
    public AudioClip clickClip;

    // Set by the vault sequence script (next stage). While it is null, Enter shows a short message.
    public System.Action OnEnterRequested;

    CanvasGroup current;
    readonly Dictionary<CanvasGroup, Vector2> homes = new Dictionary<CanvasGroup, Vector2>();
    bool switching;
    bool locked;                 // true once the player has entered the facility
    Coroutine toastRoutine;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;

        Hook(enterButton, OnEnter);
        Hook(howToButton, () => Show(howToGroup));
        Hook(settingsButton, () => Show(settingsGroup));
        Hook(exitButton, OnExit);
        Hook(howToBack, () => Show(mainGroup));
        Hook(settingsBack, () => Show(mainGroup));

        // NEW: character button and its back button
        Hook(characterButton, () => Show(characterGroup));
        Hook(characterBack, () => Show(mainGroup));

        RememberHome(mainGroup);
        RememberHome(characterGroup);

        SetGroup(mainGroup, true, 1f);
        SetGroup(howToGroup, false, 0f);
        SetGroup(settingsGroup, false, 0f);

        // NEW: hide the character panel at the start
        SetGroup(characterGroup, false, 0f);

        current = mainGroup;
        if (toastText != null) toastText.alpha = 0f;
    }

    void Hook(Button b, UnityEngine.Events.UnityAction action)
    {
        if (b == null) return;
        b.onClick.AddListener(() => { PlayClick(); action(); });
    }

    void Update()
    {
        if (locked) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && current != mainGroup) Show(mainGroup);
    }

    // ---------------------------------------------------------------- buttons

    void OnEnter()
    {
        if (locked) return;
        if (OnEnterRequested != null) { locked = true; OnEnterRequested(); }
        else Toast("ENTER THE FACILITY: the vault sequence is added in the next stage.");
    }

    // Same as pressing ENTER THE FACILITY in the menu. Used by JOIN GAME in the avatar showroom.
    public void EnterFacility()
    {
        OnEnter();
    }

    void OnExit()
    {
#if UNITY_EDITOR
        // Never stop Play mode or close the editor from this button.
        Debug.Log("Exit pressed: in a built game this closes the application.");
        Toast("EXIT GAME works in a build. (Ignored inside the Unity Editor.)");
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- panels

    public void Show(CanvasGroup target)
    {
        if (switching || target == null || target == current) return;
        StartCoroutine(Switch(current, target));
    }

    IEnumerator Switch(CanvasGroup from, CanvasGroup to)
    {
        switching = true;

        // Opening the avatar screen: the menu swipes out to the left.
        // Coming back from it: the menu swipes in from the left.
        bool swipeOut = characterGroup != null && to == characterGroup;
        bool swipeIn = characterGroup != null && from == characterGroup;

        if (swipeOut) yield return Slide(from, 0f, -1f, 1f, 0f, 0.38f);
        else yield return Fade(from, 1f, 0f, 0.18f);
        from.gameObject.SetActive(false);
        PutHome(from);

        to.gameObject.SetActive(true);
        if (swipeIn) yield return Slide(to, -1f, 0f, 0f, 1f, 0.4f);
        else yield return Fade(to, 0f, 1f, 0.28f);
        SetGroup(to, true, 1f);
        PutHome(to);
        current = to;
        switching = false;
    }

    void RememberHome(CanvasGroup g)
    {
        if (g == null) return;
        homes[g] = ((RectTransform)g.transform).anchoredPosition;
    }

    void PutHome(CanvasGroup g)
    {
        Vector2 p;
        if (g != null && homes.TryGetValue(g, out p))
        {
            RectTransform rt = (RectTransform)g.transform;
            rt.anchoredPosition = p;
            rt.localScale = Vector3.one;
        }
    }

    // Slides a panel sideways while it fades. kFrom/kTo are in "panel widths" (0 = home, -1 = one width to the left).
    IEnumerator Slide(CanvasGroup g, float kFrom, float kTo, float a, float b, float seconds)
    {
        g.interactable = false;
        g.blocksRaycasts = false;
        RectTransform rt = (RectTransform)g.transform;
        Vector2 home;
        if (!homes.TryGetValue(g, out home)) home = rt.anchoredPosition;
        float distance = Mathf.Max(200f, rt.rect.width) * 0.4f;

        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
            g.alpha = Mathf.Lerp(a, b, k);
            rt.anchoredPosition = home + new Vector2(Mathf.Lerp(kFrom, kTo, k) * distance, 0f);
            yield return null;
        }
        g.alpha = b;
        rt.anchoredPosition = home + new Vector2(kTo * distance, 0f);
    }

    IEnumerator Fade(CanvasGroup g, float a, float b, float seconds)
    {
        g.interactable = false;
        g.blocksRaycasts = false;
        RectTransform rt = (RectTransform)g.transform;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
            g.alpha = Mathf.Lerp(a, b, k);
            rt.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, g.alpha);
            yield return null;
        }
        g.alpha = b;
        rt.localScale = Vector3.one;
    }

    void SetGroup(CanvasGroup g, bool on, float alpha)
    {
        if (g == null) return;
        g.gameObject.SetActive(on || alpha > 0f);
        g.alpha = alpha;
        g.interactable = on;
        g.blocksRaycasts = on;
        if (!on && alpha <= 0f) g.gameObject.SetActive(false);
    }

    // Hides the whole main group (used when the vault sequence starts).
    public void HideMenu(float seconds = 0.6f)
    {
        StartCoroutine(HideRoutine(seconds));
    }

    IEnumerator HideRoutine(float seconds)
    {
        yield return Fade(current, current.alpha, 0f, seconds);
        current.gameObject.SetActive(false);
    }

    // Brings the main menu back (used if the next scene cannot be loaded).
    public void RestoreMenu()
    {
        locked = false;
        mainGroup.gameObject.SetActive(true);
        SetGroup(mainGroup, true, 1f);
        ((RectTransform)mainGroup.transform).localScale = Vector3.one;
        PutHome(mainGroup);
        current = mainGroup;
    }

    // ---------------------------------------------------------------- feedback

    public void Toast(string message)
    {
        if (toastText == null) { Debug.Log(message); return; }
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(message));
    }

    IEnumerator ToastRoutine(string message)
    {
        toastText.text = message;
        float t = 0f;
        while (t < 0.2f) { t += Time.unscaledDeltaTime; toastText.alpha = t / 0.2f; yield return null; }
        toastText.alpha = 1f;
        yield return new WaitForSecondsRealtime(3f);
        t = 0f;
        while (t < 0.5f) { t += Time.unscaledDeltaTime; toastText.alpha = 1f - t / 0.5f; yield return null; }
        toastText.alpha = 0f;
    }

    public void PlayHover() { if (audioSource != null && hoverClip != null) audioSource.PlayOneShot(hoverClip, 0.35f); }
    public void PlayClick() { if (audioSource != null && clickClip != null) audioSource.PlayOneShot(clickClip, 0.9f); }
}
