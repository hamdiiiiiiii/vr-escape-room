using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Editor tool: builds the whole avatar showroom in the open MainMenu scene.
// Menu: The Last Protocol > Build Avatar Showroom   (Play mode OFF). Safe to run twice: it rebuilds from scratch.
//
// What it does
//  1. Removes the old flat character screen inside CharacterGroup (CharacterGroup stays, empty, as the trigger).
//  2. Builds the dais (steel disc, amber rings, cables), two lights, a name tag, a world-space panel
//     (5 avatar cards, player name, rotate arrows, BACK, CONFIRM) (no tips plaque).
//  3. Adds the AvatarShowroom component on an always-active root and fills all its slots.
public static class BuildAvatarShowroom
{
    static readonly Color Amber = new Color(1f, 0.62f, 0.15f, 1f);
    static readonly Color BlueText = new Color(0.55f, 0.82f, 1f, 1f);
    static readonly Color DimBlue = new Color(0.40f, 0.55f, 0.70f, 1f);
    static readonly Color Steel = new Color(0.06f, 0.07f, 0.09f, 0.96f);
    static readonly Color GlowColor = new Color(3.4f, 1.15f, 0.08f, 1f);

    const string UndoName = "Build Avatar Showroom";
    const float PanelW = 560f, PanelH = 1030f, PanelScale = 0.0018f;

    [MenuItem("The Last Protocol/Build Avatar Showroom")]
    static void Build()
    {
        if (EditorApplication.isPlaying) { Msg("Stop Play mode first, then run this again."); return; }

        MenuManager mm = Object.FindFirstObjectByType<MenuManager>(FindObjectsInactive.Include);
        if (mm == null) { Msg("No MenuManager found. Open the MainMenu scene first."); return; }

        CanvasGroup trigger = mm.characterGroup;
        if (trigger == null) trigger = FindGroup("CharacterGroup");
        if (trigger == null) { Msg("CharacterGroup was not found. Make the CHOOSE YOUR CHARACTER button and CharacterGroup first (they are filled in MenuManager > Character)."); return; }

        Canvas menuCanvas = trigger.GetComponentInParent<Canvas>();
        if (menuCanvas != null) menuCanvas = menuCanvas.rootCanvas;
        int uiLayer = menuCanvas != null ? menuCanvas.gameObject.layer : 5;

        // ---------------------------------------------------------- 1. clean up the old screen
        foreach (MonoBehaviour mb in trigger.GetComponents<MonoBehaviour>())
            if (mb != null && mb.GetType().Name == "CharacterScreen") Undo.DestroyObjectImmediate(mb);
        for (int i = trigger.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(trigger.transform.GetChild(i).gameObject);
        DestroyRootByName("CharacterStand");
        DestroyRootByName("AvatarShowroom");

        Undo.RecordObject(mm, UndoName);
        mm.characterGroup = trigger;
        mm.characterBack = null;
        EditorUtility.SetDirty(mm);

        // ---------------------------------------------------------- placement (relative to the player)
        GameObject rig = GameObject.Find("XR Origin Hands (XR Rig)");
        Vector3 origin = rig != null ? rig.transform.position : new Vector3(0f, 0f, -5.5f);
        Vector3 fwd = rig != null ? rig.transform.forward : Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 eye = origin + Vector3.up * 1.6f;
        float floorY = origin.y;

        Vector3 daisPos = origin + fwd * 5.5f;
        daisPos.y = floorY;
        Quaternion daisRot = Quaternion.LookRotation(-fwd);

        Vector3 panelPos = origin + fwd * 3.6f + right * 1.9f;
        panelPos.y = floorY + 1.35f;
        Quaternion panelRot = Quaternion.LookRotation(fwd);      // straight: faces exactly the same way as the player

        TMP_FontAsset font = mm.toastText != null ? mm.toastText.font : null;

        // ---------------------------------------------------------- root
        GameObject root = new GameObject("AvatarShowroom");
        Undo.RegisterCreatedObjectUndo(root, UndoName);
        AvatarShowroom show = root.AddComponent<AvatarShowroom>();
        GameObject visuals = new GameObject("Visuals");
        visuals.transform.SetParent(root.transform, false);

        // ---------------------------------------------------------- dais
        Transform dais = NewNode("Dais", visuals.transform, daisPos, daisRot);
        Material dark = GetMaterial("StandMetal", new Color(0.08f, 0.09f, 0.10f, 1f), false, 0.8f, 0.6f);
        Material glow = GetMaterial("StandGlow", GlowColor, true, 0f, 0f);
        Material rubber = GetMaterial("StandCable", new Color(0.03f, 0.03f, 0.035f, 1f), false, 0f, 0.25f);

        Material metal = GetMaterial("StandMetal", new Color(0.17f, 0.18f, 0.20f, 1f), false, 0.35f, 0.55f);
        dark = metal;

        Disc(dais, "FloorPlate", 3.3f, 0.04f, 0.02f, rubber);
        Disc(dais, "Base", 2.8f, 0.10f, 0.09f, dark);
        Renderer outer = Disc(dais, "OuterRing", 2.7f, 0.012f, 0.146f, glow);
        Disc(dais, "Deck", 2.5f, 0.03f, 0.15f, dark);
        Renderer inner = Disc(dais, "InnerRing", 2.05f, 0.012f, 0.168f, glow);
        Disc(dais, "TopDisc", 1.95f, 0.03f, 0.17f, dark);

        // small light marks between the two rings
        Renderer[] marks = new Renderer[24];
        for (int m = 0; m < marks.Length; m++)
        {
            float a = m * Mathf.PI * 2f / marks.Length;
            Renderer mr = Block(dais, "Mark" + (m + 1), new Vector3(Mathf.Sin(a) * 1.19f, 0.168f, Mathf.Cos(a) * 1.19f),
                new Vector3(0.04f, 0.012f, 0.14f), glow);
            mr.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            marks[m] = mr;
        }

        Vector3[][] cables =
        {
            new[] { new Vector3(1.25f, 0.06f, 0.5f), new Vector3(1.7f, 0.03f, 0.7f), new Vector3(2.4f, 0.03f, 0.95f), new Vector3(3.2f, 0.03f, 0.6f) },
            new[] { new Vector3(-1.2f, 0.06f, -0.6f), new Vector3(-1.7f, 0.03f, -0.85f), new Vector3(-2.4f, 0.03f, -1.5f), new Vector3(-3.3f, 0.03f, -1.7f) },
            new[] { new Vector3(0.4f, 0.06f, -1.25f), new Vector3(0.6f, 0.03f, -1.8f), new Vector3(1.4f, 0.03f, -2.6f), new Vector3(1.5f, 0.03f, -3.5f) }
        };
        for (int c = 0; c < cables.Length; c++)
            for (int s = 0; s < cables[c].Length - 1; s++)
                Segment(dais, "Cable" + (c + 1) + "_" + (s + 1), cables[c][s], cables[c][s + 1], 0.03f, rubber);

        Transform spinner = NewLocal("Spinner", dais, new Vector3(0f, 0.185f, 0f));
        Transform anchor = NewLocal("AvatarAnchor", spinner, Vector3.zero);

        // floating name tag (faces the player)
        GameObject tagGo = new GameObject("NameTag", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(tagGo, UndoName);
        tagGo.transform.SetParent(dais, false);
        tagGo.transform.localPosition = new Vector3(0f, 2.25f, 0f);
        tagGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMeshPro tag = tagGo.AddComponent<TextMeshPro>();
        if (font != null) tag.font = font;
        tag.text = "AVATAR 1";
        tag.fontSize = 2.5f;
        tag.alignment = TextAlignmentOptions.Center;
        tag.color = BlueText;
        tag.rectTransform.sizeDelta = new Vector2(6f, 1f);

        // ---------------------------------------------------------- lights (only two extra lights)
        Vector3 spotPos = daisPos - right * 2.4f + Vector3.up * 3.6f - fwd * 1.0f;
        Quaternion spotRot = Quaternion.LookRotation((daisPos + Vector3.up * 1.0f) - spotPos);
        Light spot = NewLight("BlueSpot", visuals.transform, LightType.Spot, spotPos, spotRot, new Color(0.45f, 0.65f, 1f), show.blueIntensity, 9f);
        spot.spotAngle = 55f;
        spot.innerSpotAngle = 25f;
        Light amber = NewLight("AmberGlow", visuals.transform, LightType.Point, daisPos + Vector3.up * 0.5f, Quaternion.identity, Amber, show.amberIntensity, 5f);

        // ---------------------------------------------------------- panel
        Canvas panelCanvas = NewWorldCanvas("ShowroomPanel", visuals.transform, panelPos, panelRot, PanelW, PanelH, PanelScale, menuCanvas, uiLayer);
        RectTransform panelRt = (RectTransform)panelCanvas.transform;

        // steel frame so the panel stands on the floor like a real kiosk
        Transform kiosk = NewNode("PanelStand", visuals.transform, panelPos, panelRot);
        float halfW = PanelW * PanelScale * 0.5f;
        float halfH = PanelH * PanelScale * 0.5f;
        float drop = panelPos.y - floorY;
        Block(kiosk, "PostLeft", new Vector3(-halfW - 0.03f, -drop * 0.5f + halfH * 0.5f, 0.04f), new Vector3(0.05f, drop + halfH, 0.07f), metal);
        Block(kiosk, "PostRight", new Vector3(halfW + 0.03f, -drop * 0.5f + halfH * 0.5f, 0.04f), new Vector3(0.05f, drop + halfH, 0.07f), metal);
        Block(kiosk, "TopCap", new Vector3(0f, halfH + 0.03f, 0.04f), new Vector3(halfW * 2f + 0.11f, 0.05f, 0.09f), metal);
        Block(kiosk, "BasePlate", new Vector3(0f, -drop + 0.02f, 0.15f), new Vector3(halfW * 2f + 0.35f, 0.04f, 0.6f), metal);

        RectTransform bg = NewUI("Background", panelRt);
        Stretch(bg);
        AddImage(bg.gameObject, Steel);
        Frame(panelRt, "Frame", 3f, new Color(Amber.r, Amber.g, Amber.b, 0.85f));
        Accents(panelRt);

        Label(panelRt, "Title", 0f, 20f, PanelW, 70f, "CHOOSE YOUR AVATAR", 42f, Amber, TextAlignmentOptions.Center, font);
        RectTransform line = Box(panelRt, "TitleLine", 40f, 96f, PanelW - 80f, 3f);
        AddImage(line.gameObject, new Color(Amber.r, Amber.g, Amber.b, 0.7f));

        Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        Color silhouette = new Color(0.42f, 0.44f, 0.48f, 1f);
        AvatarCard[] cards = new AvatarCard[AvatarSelection.Count];
        for (int i = 0; i < cards.Length; i++)
        {
            float y = 116f + i * 128f;
            RectTransform cardRt = Box(panelRt, "Card_" + (i + 1), 30f, y, 500f, 118f);
            Image cardImg = AddImage(cardRt.gameObject, Color.white);
            cardImg.raycastTarget = true;
            Button cardBtn = cardRt.gameObject.AddComponent<Button>();
            cardBtn.targetGraphic = cardImg;
            SetButtonColors(cardBtn, new Color(0.09f, 0.10f, 0.13f, 0.97f), new Color(0.14f, 0.16f, 0.20f, 1f), new Color(0.22f, 0.24f, 0.30f, 1f));

            RectTransform portrait = Box(cardRt, "Portrait", 12f, 12f, 94f, 94f);
            AddImage(portrait.gameObject, new Color(0.13f, 0.14f, 0.17f, 1f));
            portrait.gameObject.AddComponent<RectMask2D>();
            Image head = AddImage(Box(portrait, "Head", 31f, 14f, 32f, 32f).gameObject, silhouette);
            head.sprite = knob;
            Image shoulders = AddImage(Box(portrait, "Shoulders", 13f, 52f, 68f, 70f).gameObject, silhouette);
            shoulders.sprite = knob;
            Frame(portrait, "PortraitFrame", 2f, new Color(DimBlue.r, DimBlue.g, DimBlue.b, 0.6f));

            Label(cardRt, "Name", 122f, 26f, 250f, 40f, AvatarSelection.NameOf(i), 30f, BlueText, TextAlignmentOptions.Left, font);
            Label(cardRt, "Id", 122f, 68f, 250f, 28f, AvatarSelection.IdOf(i), 20f, DimBlue, TextAlignmentOptions.Left, font);

            RectTransform tagRt = Box(cardRt, "SelectedTag", 372f, 40f, 114f, 38f);
            AddImage(tagRt.gameObject, new Color(0.08f, 0.40f, 0.18f, 0.97f));
            RectTransform tagLabel = NewUI("Label", tagRt);
            Stretch(tagLabel);
            TextMeshProUGUI tagText = AddText(tagLabel, "SELECTED", 20f, new Color(0.75f, 1f, 0.8f, 1f), TextAlignmentOptions.Center, font);
            tagText.enableAutoSizing = true;
            tagText.fontSizeMin = 12f;
            tagText.fontSizeMax = 20f;
            tagRt.gameObject.SetActive(false);

            RectTransform border = Frame(cardRt, "Border", 3f, Amber);
            border.gameObject.SetActive(false);

            AvatarCard card = cardRt.gameObject.AddComponent<AvatarCard>();
            card.button = cardBtn;
            card.border = border.gameObject;
            card.selectedTag = tagRt.gameObject;
            cards[i] = card;
        }

        Label(panelRt, "NameLabel", 30f, 762f, 500f, 28f, "PLAYER NAME", 22f, Amber, TextAlignmentOptions.Left, font);
        TMP_InputField nameInput = MakeInput(panelRt, "NameInput", 30f, 794f, 500f, 58f, font, 28f);

        Button rotateLeft = MakeButton(panelRt, "RotateLeft", "<  ROTATE", 30f, 872f, 238f, 56f, font, 26f);
        Button rotateRight = MakeButton(panelRt, "RotateRight", "ROTATE  >", 292f, 872f, 238f, 56f, font, 26f);
        Button back = MakeButton(panelRt, "BackButton", "BACK", 30f, 944f, 238f, 64f, font, 32f);
        Button confirm = MakeButton(panelRt, "ConfirmButton", "CONFIRM", 292f, 944f, 238f, 64f, font, 32f);

        // ---------------------------------------------------------- Resources folder for the real avatar prefabs
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Avatars")) AssetDatabase.CreateFolder("Assets/Resources", "Avatars");

        // ---------------------------------------------------------- wire AvatarShowroom
        Undo.RecordObject(show, UndoName);
        show.triggerGroup = trigger;
        show.visuals = visuals;
        show.spinner = spinner;
        show.avatarAnchor = anchor;
        Renderer[] glowAll = new Renderer[2 + marks.Length];
        glowAll[0] = outer;
        glowAll[1] = inner;
        for (int g = 0; g < marks.Length; g++) glowAll[2 + g] = marks[g];
        show.glowRenderers = glowAll;
        show.glowColor = GlowColor;
        show.blueSpot = spot;
        show.amberGlow = amber;
        show.fadeGroups = new[] { panelCanvas.GetComponent<CanvasGroup>() };
        show.nameTag = tag;
        show.cards = cards;
        show.confirmButton = confirm;
        show.backButton = back;
        show.rotateLeftButton = rotateLeft;
        show.rotateRightButton = rotateRight;
        show.nameInput = nameInput;
        EditorUtility.SetDirty(show);

        EditorSceneManager.MarkSceneDirty(mm.gameObject.scene);
        Selection.activeGameObject = root;
        AssetDatabase.SaveAssets();
        Msg("Done. The showroom is built.\n\n" +
            "1. Press Ctrl+S to save the scene.\n" +
            "2. Press Play and click CHOOSE YOUR CHARACTER.\n\n" +
            "In edit mode the showroom is visible so you can move it. In Play mode it is hidden until you open it.");
    }

    // ------------------------------------------------------------------ find and clean

    static CanvasGroup FindGroup(string name)
    {
        foreach (CanvasGroup g in Resources.FindObjectsOfTypeAll<CanvasGroup>())
            if (g != null && g.name == name && g.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(g)) return g;
        return null;
    }

    static void DestroyRootByName(string name)
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t != null && t.parent == null && t.name == name && t.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(t))
                Undo.DestroyObjectImmediate(t.gameObject);
        }
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
    }

    // ------------------------------------------------------------------ 3D helpers

    static Transform NewNode(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(worldPos, worldRot);
        return go.transform;
    }

    static Transform NewLocal(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    static Renderer Disc(Transform parent, string name, float diameter, float height, float centerY, Material m)
    {
        GameObject d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);     // default cylinder: 1 wide, 2 tall
        Undo.RegisterCreatedObjectUndo(d, UndoName);
        d.name = name;
        d.transform.SetParent(parent, false);
        d.transform.localPosition = new Vector3(0f, centerY, 0f);
        d.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        Collider col = d.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        Renderer r = d.GetComponent<Renderer>();
        r.sharedMaterial = m;
        return r;
    }

    static Renderer Block(Transform parent, string name, Vector3 localPos, Vector3 size, Material m)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(b, UndoName);
        b.name = name;
        b.transform.SetParent(parent, false);
        b.transform.localPosition = localPos;
        b.transform.localScale = size;
        Collider col = b.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        Renderer r = b.GetComponent<Renderer>();
        r.sharedMaterial = m;
        return r;
    }

    static void Segment(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material m)
    {
        GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Undo.RegisterCreatedObjectUndo(c, UndoName);
        c.name = name;
        c.transform.SetParent(parent, false);
        Vector3 dir = b - a;
        c.transform.localPosition = (a + b) * 0.5f;
        c.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        c.transform.localScale = new Vector3(radius * 2f, dir.magnitude * 0.5f, radius * 2f);
        Collider col = c.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        c.GetComponent<Renderer>().sharedMaterial = m;
    }

    static Light NewLight(string name, Transform parent, LightType type, Vector3 pos, Quaternion rot, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        Light l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    static Material GetMaterial(string file, Color color, bool unlit, float metallic, float smoothness)
    {
        string path = "Assets/Materials/" + file + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            Shader s;
            if (unlit)
            {
                s = Shader.Find("Universal Render Pipeline/Unlit");
                if (s == null) s = Shader.Find("Unlit/Color");
            }
            else
            {
                s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("Standard");
            }
            m = new Material(s);
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = color;
        if (!unlit)
        {
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ UI helpers

    static Canvas NewWorldCanvas(string name, Transform parent, Vector3 pos, Quaternion rot, float w, float h, float scale, Canvas menuCanvas, int layer)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        RectTransform rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(w, h);
        rt.localScale = Vector3.one * scale;

        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasGroup>();

        // same raycasters as the main menu canvas, so the controller ray (or the simulator mouse) can click it
        bool any = false;
        if (menuCanvas != null)
        {
            foreach (BaseRaycaster r in menuCanvas.GetComponents<BaseRaycaster>())
            {
                if (r == null) continue;
                go.AddComponent(r.GetType());
                any = true;
            }
        }
        if (!any) go.AddComponent<GraphicRaycaster>();
        return c;
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        go.layer = parent.gameObject.layer;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.localScale = Vector3.one;
        return rt;
    }

    // Box in pixels from the top-left corner of the parent.
    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        RectTransform rt = NewUI(name, parent);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static Image AddImage(GameObject go, Color c)
    {
        Image im = go.AddComponent<Image>();
        im.color = c;
        im.raycastTarget = false;
        return im;
    }

    static TextMeshProUGUI AddText(RectTransform rt, string text, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    static TextMeshProUGUI Label(Transform parent, string name, float x, float y, float w, float h, string text, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        return AddText(Box(parent, name, x, y, w, h), text, size, color, align, font);
    }

    // Four thin bars around the parent. Separate graphics, so button tints do not dim them.
    static RectTransform Frame(Transform parent, string name, float t, Color color)
    {
        RectTransform root = NewUI(name, parent);
        Stretch(root);

        RectTransform top = NewUI("Top", root);
        top.anchorMin = new Vector2(0f, 1f); top.anchorMax = new Vector2(1f, 1f);
        top.offsetMin = new Vector2(0f, -t); top.offsetMax = Vector2.zero;
        AddImage(top.gameObject, color);

        RectTransform bottom = NewUI("Bottom", root);
        bottom.anchorMin = new Vector2(0f, 0f); bottom.anchorMax = new Vector2(1f, 0f);
        bottom.offsetMin = Vector2.zero; bottom.offsetMax = new Vector2(0f, t);
        AddImage(bottom.gameObject, color);

        RectTransform left = NewUI("Left", root);
        left.anchorMin = new Vector2(0f, 0f); left.anchorMax = new Vector2(0f, 1f);
        left.offsetMin = Vector2.zero; left.offsetMax = new Vector2(t, 0f);
        AddImage(left.gameObject, color);

        RectTransform rightBar = NewUI("Right", root);
        rightBar.anchorMin = new Vector2(1f, 0f); rightBar.anchorMax = new Vector2(1f, 1f);
        rightBar.offsetMin = new Vector2(-t, 0f); rightBar.offsetMax = Vector2.zero;
        AddImage(rightBar.gameObject, color);

        return root;
    }

    static void Accents(RectTransform parent)
    {
        for (int cx = 0; cx < 2; cx++)
        {
            for (int cy = 0; cy < 2; cy++)
            {
                Vector2 a = new Vector2(cx, cy);
                Corner(parent, "AccentH", a, new Vector2(64f, 6f));
                Corner(parent, "AccentV", a, new Vector2(6f, 64f));
            }
        }
    }

    static void Corner(RectTransform parent, string name, Vector2 anchor, Vector2 size)
    {
        RectTransform rt = NewUI(name, parent);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        AddImage(rt.gameObject, Amber);
    }

    static void SetButtonColors(Button b, Color normal, Color highlighted, Color pressed)
    {
        ColorBlock cb = b.colors;
        cb.normalColor = normal;
        cb.highlightedColor = highlighted;
        cb.pressedColor = pressed;
        cb.selectedColor = normal;
        cb.disabledColor = new Color(0.06f, 0.06f, 0.07f, 0.55f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;
    }

    // Steel button with an amber border, amber hover, brighter press, dimmed disabled look and a hover sound.
    static Button MakeButton(Transform parent, string name, string label, float x, float y, float w, float h, TMP_FontAsset font, float size)
    {
        RectTransform rt = Box(parent, name, x, y, w, h);
        Image img = AddImage(rt.gameObject, Color.white);
        img.raycastTarget = true;
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        SetButtonColors(b, new Color(0.10f, 0.11f, 0.14f, 0.97f), new Color(0.38f, 0.20f, 0.04f, 1f), new Color(0.62f, 0.32f, 0.06f, 1f));

        RectTransform border = Frame(rt, "Border", 2f, new Color(Amber.r, Amber.g, Amber.b, 0.9f));
        RectTransform lr = NewUI("Label", rt);
        Stretch(lr);
        TextMeshProUGUI t = AddText(lr, label, size, Color.white, TextAlignmentOptions.Center, font);

        ShowroomButtonFx fx = rt.gameObject.AddComponent<ShowroomButtonFx>();
        fx.button = b;
        fx.label = t;
        fx.border = border.gameObject;
        return b;
    }

    static TMP_InputField MakeInput(Transform parent, string name, float x, float y, float w, float h, TMP_FontAsset font, float size)
    {
        RectTransform rt = Box(parent, name, x, y, w, h);
        Image bg = AddImage(rt.gameObject, new Color(0.03f, 0.04f, 0.05f, 0.97f));
        bg.raycastTarget = true;
        TMP_InputField input = rt.gameObject.AddComponent<TMP_InputField>();
        Frame(rt, "Border", 2f, new Color(Amber.r, Amber.g, Amber.b, 0.8f));

        RectTransform area = NewUI("Text Area", rt);
        area.gameObject.AddComponent<RectMask2D>();
        Stretch(area);
        area.offsetMin = new Vector2(14f, 6f);
        area.offsetMax = new Vector2(-14f, -6f);

        RectTransform phRt = NewUI("Placeholder", area);
        Stretch(phRt);
        TextMeshProUGUI ph = AddText(phRt, "Enter your name...", size, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Left, font);
        ph.fontStyle = FontStyles.Italic;

        RectTransform txRt = NewUI("Text", area);
        Stretch(txRt);
        TextMeshProUGUI tx = AddText(txRt, "", size, Color.white, TextAlignmentOptions.Left, font);
        tx.raycastTarget = true;

        input.textViewport = area;
        input.textComponent = tx;
        input.placeholder = ph;
        input.targetGraphic = bg;
        if (font != null) input.fontAsset = font;
        input.pointSize = size;
        return input;
    }

    static void Msg(string message)
    {
        EditorUtility.DisplayDialog("Avatar showroom", message, "OK");
    }
}
