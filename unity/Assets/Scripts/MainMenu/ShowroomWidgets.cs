using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One avatar card in the showroom panel.
// Amber border while hovered, green border and a SELECTED tag when chosen.
public class AvatarCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Button button;
    public GameObject border;        // parent of the four border bars
    public GameObject selectedTag;

    static readonly Color Amber = new Color(1f, 0.62f, 0.15f, 0.95f);
    static readonly Color Green = new Color(0.3f, 1f, 0.5f, 1f);

    bool hovered;
    bool selected;

    public void SetSelected(bool value)
    {
        selected = value;
        Refresh();
    }

    public void ResetHover()
    {
        hovered = false;
        Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Refresh();
        if (!selected && MenuManager.Instance != null) MenuManager.Instance.PlayHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        Refresh();
    }

    void Refresh()
    {
        if (selectedTag != null) selectedTag.SetActive(selected);
        if (border == null) return;
        border.SetActive(selected || hovered);
        Color c = selected ? Green : Amber;
        foreach (Image im in border.GetComponentsInChildren<Image>(true)) im.color = c;
    }
}

// Hover sound for a showroom button, and a dimmed look when the button is disabled.
// (The hover, press and disabled fill colors come from the Button's color block.)
public class ShowroomButtonFx : MonoBehaviour, IPointerEnterHandler
{
    public Button button;
    public TMP_Text label;
    public GameObject border;

    bool initialized;
    bool lastState;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button != null && !button.IsInteractable()) return;
        if (MenuManager.Instance != null) MenuManager.Instance.PlayHover();
    }

    void Update()
    {
        if (button == null) return;
        bool on = button.IsInteractable();
        if (initialized && on == lastState) return;
        initialized = true;
        lastState = on;

        if (label != null) label.alpha = on ? 1f : 0.35f;
        if (border != null)
        {
            foreach (Image im in border.GetComponentsInChildren<Image>(true))
            {
                Color c = im.color;
                c.a = on ? 0.9f : 0.25f;
                im.color = c;
            }
        }
    }
}
