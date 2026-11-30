using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The avatar showroom controller. Lives on the always-active "AvatarShowroom" object.
// It opens by itself when MenuManager activates the Character Group (the menu button does that),
// and closes when the group is deactivated again (BACK, CONFIRM, Escape, controller menu button).
//
// Open : menu fades out, dais ring fades in, spotlight turns on, panel fades in (0.6 s), hall dims a little.
// Close: everything fades out, the hall brightens again, the menu fades back in.
[DefaultExecutionOrder(-50)]
public class AvatarShowroom : MonoBehaviour
{
    [Header("Opens when this group becomes active (MenuManager > Character Group)")]
    public CanvasGroup triggerGroup;

    [Header("Scene objects (filled by the builder)")]
    public GameObject visuals;              // everything that is shown while open
    public Transform spinner;               // rotates slowly
    public Transform avatarAnchor;          // child of spinner; the avatar prefab is spawned here
    public Renderer[] glowRenderers;        // the amber rings
    public Light blueSpot;
    public Light amberGlow;
    public CanvasGroup[] fadeGroups;        // panel and tips plaque
    public TMP_Text nameTag;                // floating "AVATAR n" above the dais

    [Header("Panel")]
    public AvatarCard[] cards;
    public Button confirmButton;
    public Button backButton;
    public Button rotateLeftButton;
    public Button rotateRightButton;
    public TMP_InputField nameInput;

    [Header("Look and timing")]
    public Color glowColor = new Color(6f, 2.5f, 0.2f, 1f);
    public float spinSpeed = 12f;           // degrees per second
    public float rotateStep = 40f;          // degrees per click on the rotate arrows
    public float blueIntensity = 35f;
    public float amberIntensity = 6f;
    [Range(0.3f, 1f)] public float hallDim = 0.8f;
    public float powerOnSeconds = 0.6f;
    public float powerOffSeconds = 0.35f;
    public float swapSeconds = 0.3f;
    public string[] hideWhileOpen = { "TitleGroup", "LeftShade" };

    bool isOpen;
    bool dimApplied;
    float power;
    float swapFactor = 1f;
    int pending;
    int shownIndex = -1;
    float autoYaw;
    float offsetYaw;
    float targetOffset;
    GameObject currentAvatar;
    Coroutine powerRoutine;
    Coroutine swapRoutine;
    MaterialPropertyBlock glowBlock;
    InputAction backAction;
    CanvasGroup[] hidden;
    float[] hiddenAlpha;
    readonly List<Light> dimmed = new List<Light>();

    // ------------------------------------------------------------------ setup

    void Awake()
    {
        if (visuals != null) visuals.SetActive(false);
        SetPower(0f);

        if (cards != null)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null) continue;
                int index = i;
                AddClick(cards[i].button, () => Select(index));
            }
        }
        AddClick(confirmButton, Confirm);
        AddClick(backButton, Back);
        AddClick(rotateLeftButton, () => Rotate(-1));
        AddClick(rotateRightButton, () => Rotate(1));

        if (nameInput != null)
        {
            nameInput.characterLimit = 16;
            nameInput.onValueChanged.AddListener(_ => UpdateButtons());
        }
    }

    void AddClick(Button b, UnityEngine.Events.UnityAction action)
    {
        if (b == null) return;
        b.onClick.AddListener(() =>
        {
            if (MenuManager.Instance != null) MenuManager.Instance.PlayClick();
            action();
        });
    }

    void OnDisable()
    {
        ApplyDim(false);
        HideMenuDecor(false);
        DisableBackAction();
    }

    // ------------------------------------------------------------------ open and close

    void Update()
    {
        bool active = triggerGroup != null && triggerGroup.gameObject.activeInHierarchy;
        if (active != isOpen)
        {
            if (active) Open();
            else Close();
        }

        if (visuals != null && visuals.activeSelf && spinner != null)
        {
            float dt = Time.unscaledDeltaTime;
            autoYaw += spinSpeed * dt;
            offsetYaw = Mathf.Lerp(offsetYaw, targetOffset, 1f - Mathf.Exp(-10f * dt));
            spinner.localRotation = Quaternion.Euler(0f, autoYaw + offsetYaw, 0f);
        }
    }

    void Open()
    {
        isOpen = true;
        pending = AvatarSelection.Index;
        offsetYaw = 0f;
        targetOffset = 0f;
        swapFactor = 1f;
        if (nameInput != null) nameInput.SetTextWithoutNotify(AvatarSelection.PlayerName);

        Camera cam = Camera.main;
        if (fadeGroups != null)
        {
            foreach (CanvasGroup g in fadeGroups)
            {
                if (g == null) continue;
                Canvas c = g.GetComponent<Canvas>();
                if (c != null && cam != null) c.worldCamera = cam;
            }
        }

        if (visuals != null) visuals.SetActive(true);
        RefreshCards();
        HideMenuDecor(true);
        ApplyDim(true);
        SpawnAvatar(pending);
        if (nameTag != null) nameTag.text = AvatarSelection.NameOf(pending);
        UpdateButtons();
        EnableBackAction();
        StartPower(1f, powerOnSeconds);
    }

    void Close()
    {
        isOpen = false;
        DisableBackAction();
        ApplyDim(false);
        HideMenuDecor(false);
        pending = AvatarSelection.Index;       // anything not confirmed is dropped
        StartPower(0f, powerOffSeconds);
    }

    void StartPower(float target, float seconds)
    {
        if (powerRoutine != null) StopCoroutine(powerRoutine);
        powerRoutine = StartCoroutine(PowerRoutine(target, seconds));
    }

    IEnumerator PowerRoutine(float target, float seconds)
    {
        float start = power;
        float t = 0f;
        seconds = Mathf.Max(0.01f, seconds);
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            SetPower(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds))));
            yield return null;
        }
        SetPower(target);
        powerRoutine = null;

        if (target <= 0f && !isOpen)
        {
            if (visuals != null) visuals.SetActive(false);
            DestroyAvatar();
        }
    }

    void SetPower(float p)
    {
        power = p;

        if (blueSpot != null) blueSpot.intensity = blueIntensity * p;
        if (amberGlow != null) amberGlow.intensity = amberIntensity * p;

        if (glowRenderers != null)
        {
            if (glowBlock == null) glowBlock = new MaterialPropertyBlock();
            Color c = glowColor * p;
            c.a = 1f;
            glowBlock.SetColor("_BaseColor", c);
            glowBlock.SetColor("_Color", c);
            foreach (Renderer r in glowRenderers)
                if (r != null) r.SetPropertyBlock(glowBlock);
        }

        if (fadeGroups != null)
        {
            bool live = isOpen && p > 0.9f;
            foreach (CanvasGroup g in fadeGroups)
            {
                if (g == null) continue;
                g.alpha = p;
                g.interactable = live;
                g.blocksRaycasts = live;
            }
        }

        if (nameTag != null) nameTag.alpha = p;
        ApplyAvatarScale();
    }

    // ------------------------------------------------------------------ hall dimming and menu decoration

    void ApplyDim(bool on)
    {
        if (on == dimApplied) return;
        dimApplied = on;
        float f = Mathf.Max(0.3f, hallDim);

        if (on)
        {
            dimmed.Clear();
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l == blueSpot || l == amberGlow) continue;
                if (l.transform.IsChildOf(transform)) continue;
                dimmed.Add(l);
            }
            foreach (Light l in dimmed) l.intensity *= f;
        }
        else
        {
            foreach (Light l in dimmed)
                if (l != null) l.intensity /= f;
            dimmed.Clear();
        }
    }

    // The big game title and the dark left-side shade belong to the main menu; hide them while the showroom is open.
    void HideMenuDecor(bool hide)
    {
        if (hide)
        {
            if (hidden != null) return;
            Transform parent = triggerGroup != null ? triggerGroup.transform.parent : null;
            List<CanvasGroup> list = new List<CanvasGroup>();
            if (parent != null && hideWhileOpen != null)
            {
                foreach (string n in hideWhileOpen)
                {
                    Transform t = parent.Find(n);
                    if (t == null) continue;
                    CanvasGroup g = t.GetComponent<CanvasGroup>();
                    if (g == null) g = t.gameObject.AddComponent<CanvasGroup>();
                    list.Add(g);
                }
            }
            hidden = list.ToArray();
            hiddenAlpha = new float[hidden.Length];
            for (int i = 0; i < hidden.Length; i++)
            {
                hiddenAlpha[i] = hidden[i].alpha;
                hidden[i].alpha = 0f;
            }
        }
        else if (hidden != null)
        {
            for (int i = 0; i < hidden.Length; i++)
                if (hidden[i] != null) hidden[i].alpha = hiddenAlpha[i];
            hidden = null;
        }
    }

    // ------------------------------------------------------------------ avatars

    public void Select(int i)
    {
        if (!isOpen || i < 0 || i >= AvatarSelection.Count) return;
        pending = i;
        RefreshCards();
        if (nameTag != null) nameTag.text = AvatarSelection.NameOf(i);
        UpdateButtons();

        if (swapRoutine != null) StopCoroutine(swapRoutine);
        swapRoutine = StartCoroutine(SwapRoutine(i));
    }

    // Quick shrink of the old avatar, spawn of the new one, quick grow. About 0.3 s in total.
    IEnumerator SwapRoutine(int i)
    {
        float half = Mathf.Max(0.02f, swapSeconds * 0.5f);

        if (i != shownIndex)
        {
            float from = swapFactor;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                swapFactor = Mathf.Lerp(from, 0f, Mathf.Clamp01(t / half));
                ApplyAvatarScale();
                yield return null;
            }
            swapFactor = 0f;
            ApplyAvatarScale();
            SpawnAvatar(i);
        }

        float start = swapFactor;
        float u = 0f;
        while (u < half)
        {
            u += Time.unscaledDeltaTime;
            swapFactor = Mathf.Lerp(start, 1f, Mathf.Clamp01(u / half));
            ApplyAvatarScale();
            yield return null;
        }
        swapFactor = 1f;
        ApplyAvatarScale();
        swapRoutine = null;
    }

    // Loads Resources/Avatars/Avatar_1 .. Avatar_5. If a prefab is missing the dais stays empty.
    void SpawnAvatar(int i)
    {
        DestroyAvatar();
        shownIndex = i;
        if (avatarAnchor == null) return;

        GameObject prefab = Resources.Load<GameObject>("Avatars/Avatar_" + (i + 1));
        if (prefab == null) return;

        currentAvatar = Instantiate(prefab, avatarAnchor);
        currentAvatar.transform.localPosition = Vector3.zero;
        currentAvatar.transform.localRotation = Quaternion.identity;
        ApplyAvatarScale();
    }

    void DestroyAvatar()
    {
        if (currentAvatar != null) Destroy(currentAvatar);
        currentAvatar = null;
    }

    void ApplyAvatarScale()
    {
        if (avatarAnchor != null)
            avatarAnchor.localScale = Vector3.one * Mathf.Max(0.001f, power * swapFactor);
    }

    void RefreshCards()
    {
        if (cards == null) return;
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null) continue;
            cards[i].ResetHover();
            cards[i].SetSelected(i == pending);
        }
    }

    void Rotate(int dir)
    {
        targetOffset += dir * rotateStep;
    }

    // ------------------------------------------------------------------ buttons

    void UpdateButtons()
    {
        if (confirmButton == null) return;
        string typed = nameInput != null ? Clean(nameInput.text) : AvatarSelection.PlayerName;
        confirmButton.interactable = pending != AvatarSelection.Index || typed != AvatarSelection.PlayerName;
    }

    static string Clean(string s)
    {
        s = s == null ? "" : s.Trim();
        return s.Length == 0 ? AvatarSelection.DefaultPlayerName : s;
    }

    void Confirm()
    {
        string n = nameInput != null ? nameInput.text : AvatarSelection.PlayerName;
        AvatarSelection.Set(pending, n);
        if (MenuManager.Instance != null) MenuManager.Instance.Toast("AVATAR SAVED: " + AvatarSelection.Name);
        ReturnToMenu();
    }

    void Back()
    {
        ReturnToMenu();
    }

    void ReturnToMenu()
    {
        MenuManager mm = MenuManager.Instance;
        if (mm != null && mm.mainGroup != null) mm.Show(mm.mainGroup);
    }

    // ------------------------------------------------------------------ controller menu button = BACK

    void EnableBackAction()
    {
        if (backAction != null) return;
        backAction = new InputAction("ShowroomBack", InputActionType.Button, "<XRController>/{Menu}");
        backAction.performed += OnBackAction;
        backAction.Enable();
    }

    void DisableBackAction()
    {
        if (backAction == null) return;
        backAction.performed -= OnBackAction;
        backAction.Disable();
        backAction.Dispose();
        backAction = null;
    }

    void OnBackAction(InputAction.CallbackContext ctx)
    {
        if (isOpen) Back();
    }
}
