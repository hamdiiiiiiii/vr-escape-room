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
//     (5 avatar cards, player name, team colors, rotate arrows, BACK, SAVE, JOIN GAME) and an info plaque.
//  3. Adds the AvatarShowroom component on an always-active root and fills all its slots.
public static class BuildAvatarShowroom
{
    static readonly Color Amber = new Color(1f, 0.62f, 0.15f, 1f);
    static readonly Color BlueText = new Color(0.55f, 0.82f, 1f, 1f);
    static readonly Color DimBlue = new Color(0.40f, 0.55f, 0.70f, 1f);
    static readonly Color Steel = new Color(0.06f, 0.07f, 0.09f, 0.96f);
    static readonly Color GlowColor = new Color(1.9f, 0.65f, 0.05f, 1f);

    const string UndoName = "Build Avatar Showroom";
    const float PanelW = 760f, PanelH = 848f, PanelScale = 0.0021f, SideScale = 0.0028f, TopScale = 0.0024f;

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

        AssetDatabase.Refresh();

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

        Vector3 daisPos = origin + fwd * 4.6f;
        daisPos.y = floorY;
        Quaternion daisRot = Quaternion.LookRotation(-fwd);

        Vector3 panelPos = origin + fwd * 3.6f + right * 1.6f;
        panelPos.y = floorY + 1.5f;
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
        Material steel = GetMaterial("ShowroomSteel", new Color(0.10f, 0.105f, 0.115f, 1f), false, 0.85f, 0.5f);
        Material steelLight = GetMaterial("ShowroomSteelLight", new Color(0.20f, 0.21f, 0.23f, 1f), false, 0.8f, 0.55f);
        Material grate = GetMaterial("ShowroomGrate", new Color(0.045f, 0.05f, 0.055f, 1f), false, 0.6f, 0.35f);
        Material glow = GetMaterial("ShowroomGlow", GlowColor, true, 0f, 0f);
        Material rubber = GetMaterial("ShowroomRubber", new Color(0.025f, 0.025f, 0.03f, 1f), false, 0f, 0.2f);
        ApplyTex(steel, "steel_albedo", 3f, 0.45f);
        ApplyTex(steelLight, "steel_albedo", 3f, 0.85f);
        ApplyTex(grate, "grate_albedo", 4f, 0.9f);
        Material metal = steelLight;

        Disc(dais, "FloorPlate", 3.7f, 0.03f, 0.015f, rubber);
        Disc(dais, "Base", 3.25f, 0.12f, 0.09f, steel);
        Disc(dais, "BaseTop", 3.05f, 0.03f, 0.165f, steelLight);
        Renderer outer = Disc(dais, "OuterRing", 2.88f, 0.02f, 0.18f, glow);       // thin lit rim
        Disc(dais, "Deck", 2.78f, 0.04f, 0.19f, steel);
        Disc(dais, "Tread", 2.5f, 0.03f, 0.215f, grate);
        Renderer inner = Disc(dais, "InnerRing", 1.78f, 0.012f, 0.228f, glow);
        Disc(dais, "Plate", 1.7f, 0.025f, 0.2385f, steelLight);

        // bolts around the deck
        for (int bo = 0; bo < 16; bo++)
        {
            float ba = bo * Mathf.PI * 2f / 16f;
            Disc(dais, "Bolt" + (bo + 1), 0.07f, 0.02f, 0.222f, steelLight).transform.localPosition = new Vector3(Mathf.Sin(ba) * 1.33f, 0.222f, Mathf.Cos(ba) * 1.33f);
        }

        // thin light ticks on the tread
        Renderer[] marks = new Renderer[24];
        for (int m = 0; m < marks.Length; m++)
        {
            float a = m * Mathf.PI * 2f / marks.Length;
            Renderer mr = Block(dais, "Mark" + (m + 1), new Vector3(Mathf.Sin(a) * 1.08f, 0.232f, Mathf.Cos(a) * 1.08f),
                new Vector3(0.022f, 0.006f, 0.12f), glow);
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

        Transform spinner = NewLocal("Spinner", dais, new Vector3(0f, 0.251f, 0f));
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
        Light spot = NewLight("BlueSpot", visuals.transform, LightType.Spot, spotPos, spotRot, new Color(0.8f, 0.88f, 1f), show.blueIntensity, 9f);
        spot.spotAngle = 55f;
        spot.innerSpotAngle = 25f;
        Light amber = NewLight("AmberGlow", visuals.transform, LightType.Point, daisPos + Vector3.up * 0.5f, Quaternion.identity, Amber, show.amberIntensity, 5f);

        // chamfered UI shapes (generated PNGs in Assets/UI/Showroom, 9-sliced)
        sPanelFill = LoadSprite("panel_fill", 96f); sPanelLine = LoadSprite("panel_line", 96f);
        sTabFill = LoadSprite("tab_fill", 36f); sTabLine = LoadSprite("tab_line", 36f);
        sJoinFill = LoadSprite("join_fill", 88f); sJoinLine = LoadSprite("join_line", 88f);

        // ---------------------------------------------------------- panel (slides in from the right) - lobby style
        Transform panelRoot = NewNode("PanelRoot", visuals.transform, panelPos, panelRot);

        Canvas panelCanvas = NewWorldCanvas("ShowroomPanel", panelRoot, panelPos, panelRot, PanelW, PanelH, PanelScale, menuCanvas, uiLayer);
        RectTransform panelRt = (RectTransform)panelCanvas.transform;

        float halfH = PanelH * PanelScale * 0.5f;

        PanelBg(panelRt);

        // header
        Label(panelRt, "Title", 30f, 20f, PanelW - 60f, 44f, "AVATAR SELECTION", 32f, Color.white, TextAlignmentOptions.Left, font);
        RectTransform line = Box(panelRt, "TitleLine", 30f, 68f, PanelW - 60f, 2f);
        AddImage(line.gameObject, new Color(Amber.r, Amber.g, Amber.b, 0.55f));

        // ---- avatar grid: 3 columns, like the reference (5 characters + 1 empty slot)
        Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        Color silhouette = new Color(0.42f, 0.44f, 0.48f, 1f);
        const float cw = 216f, ch = 190f, gap = 16f, gridY = 90f;
        AvatarCard[] cards = new AvatarCard[AvatarSelection.Count];
        for (int i = 0; i < cards.Length; i++)
        {
            int row = i / 3;
            int col = i % 3;
            float x = 30f + col * (cw + gap);
            float y = gridY + row * (ch + gap);

            RectTransform cardRt = Box(panelRt, "Card_" + (i + 1), x, y, cw, ch);
            Image cardImg = AddImage(cardRt.gameObject, Color.white);
            cardImg.raycastTarget = true;
            Button cardBtn = cardRt.gameObject.AddComponent<Button>();
            cardBtn.targetGraphic = cardImg;
            SetButtonColors(cardBtn, new Color(0.09f, 0.10f, 0.13f, 0.97f), new Color(0.14f, 0.16f, 0.20f, 1f), new Color(0.22f, 0.24f, 0.30f, 1f));

            // portrait placeholder (grey silhouette until the real character pictures exist)
            RectTransform portrait = Box(cardRt, "Portrait", 6f, 6f, cw - 12f, ch - 12f);
            AddImage(portrait.gameObject, new Color(0.13f, 0.14f, 0.17f, 1f));
            portrait.gameObject.AddComponent<RectMask2D>();
            Image head = AddImage(Box(portrait, "Head", (cw - 12f) * 0.5f - 27f, 22f, 54f, 54f).gameObject, silhouette);
            head.sprite = knob;
            Image shoulders = AddImage(Box(portrait, "Shoulders", (cw - 12f) * 0.5f - 59f, 84f, 118f, 118f).gameObject, silhouette);
            shoulders.sprite = knob;

            RectTransform strip = Box(portrait, "NameStrip", 0f, ch - 12f - 34f, cw - 12f, 34f);
            AddImage(strip.gameObject, new Color(0f, 0f, 0f, 0.6f));
            Label(strip, "Name", 0f, 0f, cw - 12f, 34f, AvatarSelection.NameOf(i), 20f, BlueText, TextAlignmentOptions.Center, font);

            RectTransform tagRt = Box(cardRt, "SelectedTag", cw - 92f, 10f, 82f, 24f);
            AddImage(tagRt.gameObject, new Color(0.08f, 0.40f, 0.18f, 0.97f));
            RectTransform tagLabel = NewUI("Label", tagRt);
            Stretch(tagLabel);
            TextMeshProUGUI tagText = AddText(tagLabel, "SELECTED", 14f, new Color(0.75f, 1f, 0.8f, 1f), TextAlignmentOptions.Center, font);
            tagText.enableAutoSizing = true;
            tagText.fontSizeMin = 9f;
            tagText.fontSizeMax = 14f;
            tagRt.gameObject.SetActive(false);

            RectTransform border = Frame(cardRt, "Border", 3f, Amber);
            border.gameObject.SetActive(false);

            AvatarCard card = cardRt.gameObject.AddComponent<AvatarCard>();
            card.button = cardBtn;
            card.border = border.gameObject;
            card.selectedTag = tagRt.gameObject;
            cards[i] = card;
        }

        // ---- player name
        Label(panelRt, "NameLabel", 30f, 504f, 400f, 26f, "PLAYER NAME", 20f, Color.white, TextAlignmentOptions.Left, font);
        TMP_InputField nameInput = MakeInput(panelRt, "NameInput", 30f, 532f, PanelW - 60f, 52f, font, 26f);

        // ---- team color swatches
        Label(panelRt, "TeamLabel", 30f, 600f, 400f, 26f, "TEAM COLOR", 20f, Color.white, TextAlignmentOptions.Left, font);
        Button[] teamButtons = new Button[AvatarSelection.TeamColors.Length];
        GameObject[] teamBorders = new GameObject[AvatarSelection.TeamColors.Length];
        for (int t = 0; t < teamButtons.Length; t++)
        {
            RectTransform sw = Box(panelRt, "Team_" + (t + 1), 30f + t * 66f, 630f, 52f, 52f);
            Image swImg = AddImage(sw.gameObject, AvatarSelection.TeamColors[t]);
            swImg.raycastTarget = true;
            Button swBtn = sw.gameObject.AddComponent<Button>();
            swBtn.targetGraphic = swImg;
            SetButtonColors(swBtn, Color.white, new Color(0.8f, 0.8f, 0.8f, 1f), new Color(0.6f, 0.6f, 0.6f, 1f));
            RectTransform swBorder = Frame(sw, "Border", 4f, Amber);
            swBorder.gameObject.SetActive(false);
            teamButtons[t] = swBtn;
            teamBorders[t] = swBorder.gameObject;
        }

        // ---- buttons
        Button rotateLeft = MakeButton(panelRt, "RotateLeft", "<  ROTATE", 30f, 710f, (PanelW - 72f) * 0.5f, 48f, font, 22f);
        Button rotateRight = MakeButton(panelRt, "RotateRight", "ROTATE  >", 42f + (PanelW - 72f) * 0.5f, 710f, (PanelW - 72f) * 0.5f, 48f, font, 22f);
        Button back = MakeButton(panelRt, "BackButton", "BACK", 30f, 774f, (PanelW - 72f) * 0.5f, 56f, font, 28f);
        Button confirm = MakeButton(panelRt, "ConfirmButton", "SAVE", 42f + (PanelW - 72f) * 0.5f, 774f, (PanelW - 72f) * 0.5f, 56f, font, 28f);

        // ---- big JOIN GAME button, its own plate under the panel (like the reference)
        Vector3 joinPos = panelPos - Vector3.up * (halfH + 0.17f);
        Canvas joinCanvas = NewWorldCanvas("ShowroomJoin", panelRoot, joinPos, panelRot, PanelW, 112f, PanelScale, menuCanvas, uiLayer);
        RectTransform joinRt = (RectTransform)joinCanvas.transform;
        Button join = MakeButton(joinRt, "JoinButton", "JOIN GAME", 0f, 0f, PanelW, 112f, font, 44f);
        SetButtonColors(join, new Color(0.26f, 0.13f, 0.03f, 0.97f), new Color(0.55f, 0.28f, 0.05f, 1f), new Color(0.85f, 0.42f, 0.08f, 1f));
        Transform joinBorder = join.transform.Find("Border");
        if (joinBorder != null)
            foreach (Image im in joinBorder.GetComponentsInChildren<Image>(true))
            {
                im.color = Amber;
            }
        ShapeButton(join, sJoinFill, sJoinLine);

        // ---------------------------------------------------------- top-left title (like THE LAST PROTOCOL / MULTIPLAYER LOBBY)
        Vector3 baseP = origin + fwd * 3.6f;
        Vector3 titlePos = baseP - right * 1.83f; titlePos.y = floorY + 2.68f;
        Canvas titleCanvas = NewWorldCanvas("ShowroomTitle", visuals.transform, titlePos, panelRot, 560f, 110f, TopScale, menuCanvas, uiLayer);
        RectTransform titleRt = (RectTransform)titleCanvas.transform;
        Label(titleRt, "Title", 0f, 0f, 560f, 64f, "CHOOSE YOUR AVATAR", 40f, Amber, TextAlignmentOptions.Left, font);
        Label(titleRt, "Sub", 4f, 66f, 540f, 36f, "THE LAST PROTOCOL", 24f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Left, font);

        // ---------------------------------------------------------- top nav bar (PLAY = join, SETTINGS = settings, EXIT = back to menu)
        Vector3 navPos = baseP; navPos.y = floorY + 2.78f;
        Canvas navCanvas = NewWorldCanvas("ShowroomNav", visuals.transform, navPos, panelRot, 940f, 64f, TopScale, menuCanvas, uiLayer);
        RectTransform navRt = (RectTransform)navCanvas.transform;
        string[] navNames = { "PLAY", "AVATAR", "SETTINGS", "BACK" };
        Button[] navButtons = new Button[4];
        for (int n = 0; n < 4; n++)
            navButtons[n] = NavTab(navRt, "Nav_" + navNames[n], navNames[n], n * 236f, 0f, 228f, 64f, n == 1, font, 26f, n != 1);

        // status (top right)
        Vector3 statusPos = baseP + right * 2.0f; statusPos.y = floorY + 2.78f;
        Canvas statusCanvas = NewWorldCanvas("ShowroomStatus", visuals.transform, statusPos, panelRot, 300f, 56f, TopScale, menuCanvas, uiLayer);
        RectTransform statusRt = (RectTransform)statusCanvas.transform;
        Image dot = AddImage(Box(statusRt, "Dot", 8f, 20f, 16f, 16f).gameObject, new Color(0.25f, 0.9f, 0.3f, 1f));
        dot.sprite = knob;
        Label(statusRt, "Online", 34f, 8f, 200f, 40f, "ONLINE", 26f, new Color(0.35f, 0.95f, 0.4f, 1f), TextAlignmentOptions.Left, font);

        // ---------------------------------------------------------- PLAYERS list (left): only you, live name and team color
        Vector3 listPos = baseP - right * 1.95f; listPos.y = floorY + 2.0f;
        Canvas listCanvas = NewWorldCanvas("ShowroomPlayers", visuals.transform, listPos, panelRot, 460f, 176f, SideScale, menuCanvas, uiLayer);
        RectTransform listRt = (RectTransform)listCanvas.transform;
        PanelBg(listRt);
        Label(listRt, "Header", 32f, 20f, 300f, 36f, "PLAYERS", 26f, Color.white, TextAlignmentOptions.Left, font);
        AddImage(Box(listRt, "HeaderLine", 32f, 62f, 396f, 2f).gameObject, new Color(Amber.r, Amber.g, Amber.b, 0.4f));
        RectTransform prow = Box(listRt, "Row_1", 32f, 78f, 396f, 70f);
        AddImage(prow.gameObject, new Color(0.30f, 0.16f, 0.04f, 0.55f));
        Image pTeam = AddImage(Box(prow, "TeamDot", 14f, 15f, 40f, 40f).gameObject, AvatarSelection.TeamColors[AvatarSelection.DefaultTeamColor]);
        pTeam.sprite = knob;
        TextMeshProUGUI pName = Label(prow, "Name", 70f, 14f, 230f, 42f, "Player_One", 26f, Color.white, TextAlignmentOptions.MidlineLeft, font);
        pName.enableAutoSizing = true; pName.fontSizeMin = 14f; pName.fontSizeMax = 26f;
        Label(prow, "Host", 296f, 20f, 90f, 30f, "YOU", 18f, Amber, TextAlignmentOptions.MidlineRight, font);

        // ---------------------------------------------------------- info plaque (bottom left, like the reference)
        Vector3 plaquePos = baseP - right * 1.85f;
        plaquePos.y = floorY + 0.9f;
        Canvas plaqueCanvas = NewWorldCanvas("ShowroomPlaque", visuals.transform, plaquePos, panelRot, 580f, 150f, 0.0026f, menuCanvas, uiLayer);
        RectTransform plaqueRt = (RectTransform)plaqueCanvas.transform;
        PanelBg(plaqueRt);
        RectTransform iconBox = Box(plaqueRt, "Icon", 34f, 36f, 78f, 78f);
        AddImage(iconBox.gameObject, new Color(0.30f, 0.16f, 0.04f, 0.9f));
        Frame(iconBox, "Frame", 2f, new Color(Amber.r, Amber.g, Amber.b, 0.8f));
        Image ic1 = AddImage(Box(iconBox, "P1", 12f, 14f, 22f, 22f).gameObject, Amber); ic1.sprite = knob;
        Image ic2 = AddImage(Box(iconBox, "P2", 44f, 14f, 22f, 22f).gameObject, Amber); ic2.sprite = knob;
        Image ic3 = AddImage(Box(iconBox, "B1", 6f, 40f, 34f, 28f).gameObject, Amber); ic3.sprite = knob;
        Image ic4 = AddImage(Box(iconBox, "B2", 38f, 40f, 34f, 28f).gameObject, Amber); ic4.sprite = knob;
        TextMeshProUGUI ptxt = Label(plaqueRt, "Text", 134f, 22f, 420f, 106f, "Choose your avatar and join the team. Work together to solve the puzzles and escape!", 24f, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.MidlineLeft, font);

        // ---------------------------------------------------------- Resources folder for the real avatar prefabs
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Avatars")) AssetDatabase.CreateFolder("Assets/Resources", "Avatars");

        // ---------------------------------------------------------- wire AvatarShowroom
        Undo.RecordObject(show, UndoName);
        show.triggerGroup = trigger;
        show.visuals = visuals;
        show.layoutPivot = origin;
        show.layoutYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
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
        show.fadeGroups = new[] { panelCanvas.GetComponent<CanvasGroup>(), joinCanvas.GetComponent<CanvasGroup>(), plaqueCanvas.GetComponent<CanvasGroup>(),
            titleCanvas.GetComponent<CanvasGroup>(), navCanvas.GetComponent<CanvasGroup>(), statusCanvas.GetComponent<CanvasGroup>(), listCanvas.GetComponent<CanvasGroup>() };
        show.panelRoot = panelRoot;
        show.joinButton = join;
        show.navPlayButton = navButtons[0];
        show.navSettingsButton = navButtons[2];
        show.navBackButton = navButtons[3];
        show.teamButtons = teamButtons;
        show.teamBorders = teamBorders;
        show.nameTag = tag;
        show.playerRowName = pName;
        show.playerRowTeam = pTeam;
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
            "2. Press Play and click CHOOSE YOUR CHARACTER (the menu swipes left, the panel swipes in from the right).\n\n" +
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
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.dynamicPixelsPerUnit = 4f;
        cs.referencePixelsPerUnit = 100f;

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

    static RectTransform NewUIStretch(Transform parent, string name)
    {
        RectTransform rt = NewUI(name, parent);
        Stretch(rt);
        return rt;
    }

    static Sprite sPanelFill, sPanelLine, sTabFill, sTabLine, sJoinFill, sJoinLine;

    static Sprite LoadSprite(string name, float border)
    {
        string path = "Assets/UI/Showroom/" + name + ".png";
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return null;
        if (ti.textureType != TextureImporterType.Sprite || ti.spriteBorder.x != border || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spriteBorder = new Vector4(border, border, border, border);
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Puts a generated texture on a material (every build, so it also fixes materials that already exist).
    static void ApplyTex(Material m, string texName, float tiling, float tint)
    {
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Showroom/" + texName + ".png");
        if (tex == null || m == null) return;
        if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling)); }
        if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", new Vector2(tiling, tiling)); }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(tint, tint, tint * 1.04f, 1f));
        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(tint, tint, tint * 1.04f, 1f));
        EditorUtility.SetDirty(m);
    }

    static Image SlicedImage(Transform parent, string name, Sprite sprite, Color color)
    {
        RectTransform rt = NewUIStretch(parent, name);
        Image im = AddImage(rt.gameObject, color);
        if (sprite != null) { im.sprite = sprite; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f; }
        return im;
    }

    // Chamfered steel plate with a glowing amber outline (falls back to a plain frame if the PNGs are missing).
    static void PanelBg(RectTransform parent)
    {
        if (sPanelFill == null || sPanelLine == null)
        {
            AddImage(NewUIStretch(parent, "Background").gameObject, Steel);
            Frame(parent, "Frame", 3f, new Color(Amber.r, Amber.g, Amber.b, 0.85f));
            return;
        }
        SlicedImage(parent, "Background", sPanelFill, Steel);
        SlicedImage(parent, "Outline", sPanelLine, new Color(Amber.r, Amber.g, Amber.b, 0.95f));
    }

    // Give a MakeButton button the chamfered shape: fill sprite on the button, outline sprite on its Border object.
    static void ShapeButton(Button b, Sprite fillSprite, Sprite lineSprite)
    {
        if (fillSprite == null || lineSprite == null) return;
        Image img = b.GetComponent<Image>();
        img.sprite = fillSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 2f;
        Transform border = b.transform.Find("Border");
        if (border == null) return;
        for (int i = border.childCount - 1; i >= 0; i--) Object.DestroyImmediate(border.GetChild(i).gameObject);
        Image li = border.gameObject.AddComponent<Image>();
        li.sprite = lineSprite;
        li.type = Image.Type.Sliced;
        li.pixelsPerUnitMultiplier = 2f;
        li.color = Amber;
        li.raycastTarget = false;
    }

    // Chamfered tab / nav item: active one is filled amber with an underline. Optionally clickable.
    static Button NavTab(Transform parent, string name, string label, float x, float y, float w, float h, bool active, TMP_FontAsset font, float size, bool clickable)
    {
        RectTransform rt = Box(parent, name, x, y, w, h);
        Color fillCol = active ? new Color(0.38f, 0.20f, 0.04f, 0.97f) : new Color(0.07f, 0.08f, 0.10f, 0.95f);
        Image fillImg;
        if (sTabFill != null && sTabLine != null)
        {
            fillImg = SlicedImage(rt, "Fill", sTabFill, fillCol);
            SlicedImage(rt, "Line", sTabLine, active ? Amber : new Color(Amber.r, Amber.g, Amber.b, 0.45f));
        }
        else
        {
            fillImg = AddImage(NewUIStretch(rt, "Fill").gameObject, fillCol);
            Frame(rt, "Border", 2f, active ? Amber : new Color(Amber.r, Amber.g, Amber.b, 0.3f));
        }
        if (active) AddImage(Box(rt, "Underline", 14f, h - 6f, w - 28f, 4f).gameObject, Amber);
        TextMeshProUGUI t = Label(rt, "Label", 0f, 0f, w, h, label, size, active ? Amber : new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, font);
        if (!clickable) return null;

        fillImg.raycastTarget = true;
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = fillImg;
        SetButtonColors(b, new Color(0.8f, 0.8f, 0.8f, 1f), Color.white, new Color(0.6f, 0.6f, 0.6f, 1f));
        ShowroomButtonFx fx = rt.gameObject.AddComponent<ShowroomButtonFx>();
        fx.button = b;
        fx.label = t;
        return b;
    }

    static void Msg(string message)
    {
        EditorUtility.DisplayDialog("Avatar showroom", message, "OK");
    }
}
