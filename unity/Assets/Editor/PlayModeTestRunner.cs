using UnityEditor;
using UnityEngine;
using System;
using System.Reflection;
using System.Collections.Generic;

[InitializeOnLoad]
internal static class PlayModeTestRunner
{
    static int frames;
    static PlayModeTestRunner()
    {
        string state = SessionState.GetString("PlayModeTest.State", "Idle");
        if (state == "WaitingForCompile") EditorApplication.delayCall += () => {
            SessionState.SetString("PlayModeTest.State", "EnteringPlayMode");
            EditorApplication.playModeStateChanged += OnState;
            EditorApplication.isPlaying = true;
        };
        else if (state == "EnteringPlayMode") {
            EditorApplication.playModeStateChanged += OnState;
            if (EditorApplication.isPlaying) Begin();
        }
        else if (state == "InPlayMode" && EditorApplication.isPlaying) EditorApplication.update += Tick;
    }
    static void OnState(PlayModeStateChange state) { if (state == PlayModeStateChange.EnteredPlayMode) Begin(); }
    static void Begin() {
        EditorApplication.playModeStateChanged -= OnState;
        SessionState.SetString("PlayModeTest.State", "InPlayMode");
        EditorApplication.update += Tick;
    }
    static void Tick() {
        if (++frames < 10) return;
        EditorApplication.update -= Tick;
        try { Run(); SessionState.SetString("PlayModeTest.Result", "PASS: hint open/close, modal raycast blocking, pending-verdict preservation, panel geometry and all three puzzle defects verified. Preview images saved."); }
        catch (Exception e) { SessionState.SetString("PlayModeTest.Result", "FAIL: " + e); }
        SessionState.SetString("PlayModeTest.State", "Done");
        EditorApplication.isPlaying = false;
    }
    static void Check(bool condition, string message) { Debug.Log("[Test] " + message + " = " + condition); if (!condition) throw new Exception(message); }
    static object Get(Component p, string name) { return p.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(p); }
    static void Call(Component p, string name, params object[] args) { p.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, args); }
    static UnityEngine.UI.Button Button(Transform root, string name) {
        foreach (var b in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == name) return b;
        throw new Exception("Missing button " + name);
    }
    static void Run() {
        Component panel = null;
        foreach (var m in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)) if (m.GetType().Name == "TestingPanel") { panel = m; break; }
        Check(panel != null, "TestingPanel initialized");
        var root = (Transform)Get(panel, "_ui");
        var rect = (RectTransform)root;
        var canvas = root.GetComponent<Canvas>();
        Check(rect.rect.height == 880 && Mathf.Abs(rect.lossyScale.y - .001f) < .00001f, "Extended panel size and world scale");
        Transform overlay = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "HintOverlay") overlay = t;
        Check(overlay != null && !overlay.gameObject.activeSelf, "Hint modal initially hidden");
        int hintCount = 0;
        foreach (var b in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Ask for a hint") hintCount++;
        Check(hintCount == 1, "Exactly one hint button");
        var hint = Button(root, "Ask for a hint");
        var close = Button(root, "Close");
        string code = (string)Get(panel, "_code");
        Call(panel, "Append", "4");
        Call(panel, "Append", "7");
        Call(panel, "Append", "2");
        Call(panel, "Append", "1");
        Call(panel, "RunTest");
        Check((string)Get(panel, "_expected") == "ACCESS GRANTED" && (string)Get(panel, "_actual") == "ACCESS GRANTED", "Valid PIN regression");
        hint.onClick.Invoke();
        Check(overlay.gameObject.activeSelf && (bool)Get(panel, "_awaitingVerdict"), "Hints open with verdict pending");
        Check((string)Get(panel, "_pin") == "4721" && (int)Get(panel, "_specFailures") == 0 && (string)Get(panel, "_code") == code, "Hint preserves puzzle state");
        close.onClick.Invoke();
        Check(!overlay.gameObject.activeSelf && (bool)Get(panel, "_awaitingVerdict"), "Closing preserves pending verdict");
        Call(panel, "Verdict", true);
        Call(panel, "ResetSystem");
        Call(panel, "Append", "4"); Call(panel, "Append", "7"); Call(panel, "Append", "2"); Call(panel, "RunTest");
        Check((int)Get(panel, "_bug") == 0, "Short PIN defect regression"); Call(panel, "Verdict", false);
        Call(panel, "ResetSystem");
        foreach (char c in "04721") Call(panel, "Append", c.ToString()); Call(panel, "RunTest");
        Check((int)Get(panel, "_bug") == 1, "Leading zero defect regression"); Call(panel, "Verdict", false);
        Call(panel, "ResetSystem");
        for (int i = 0; i < 4; i++) { Call(panel, "Append", "1"); Call(panel, "RunTest"); if (i < 3) Call(panel, "Verdict", true); }
        Check((int)Get(panel, "_bug") == 2, "Lockout defect regression"); Call(panel, "Verdict", false);
        bool[] found = (bool[])Get(panel, "_found");
        Check(found[0] && found[1] && found[2], "All defects still reveal code segments");
        Call(panel, "ResetSystem");
        Check(found[0] && found[1] && found[2], "Reset retains discovered defects");
        hint.onClick.Invoke(); close.onClick.Invoke(); hint.onClick.Invoke(); close.onClick.Invoke();
        Check(!overlay.gameObject.activeSelf && (string)Get(panel, "_code") == code, "Repeated hints after solving preserve code");
        var camGo = new GameObject("HintTestPreviewCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false; cam.orthographic = true; cam.orthographicSize = .5f; cam.nearClipPlane = .01f; cam.farClipPlane = 3f;
        cam.transform.position = root.position + root.up * -.44f - root.forward * 1.2f;
        cam.transform.rotation = root.rotation;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.04f, .05f, .06f);
        var rt = new RenderTexture(720, 1000, 24); rt.Create(); cam.targetTexture = rt;
        canvas.worldCamera = cam;
        Canvas.ForceUpdateCanvases();
        foreach(var text in root.GetComponentsInChildren<TMPro.TMP_Text>(true)) { text.ForceMeshUpdate(true); Check(!text.isTextOverflowing, "Text fits: " + text.name); }
        SavePreview(cam, rt, "Assets/HintButtonPreview.png");
        overlay.gameObject.SetActive(false);
        hint.onClick.Invoke(); Canvas.ForceUpdateCanvases();
        Check(!Button(root, "Run test").interactable && !Button(root, "PASS").interactable && !Button(root, "Reset system").interactable, "Modal disables underlying puzzle controls");
        SavePreview(cam, rt, "Assets/HintModalPreview.png");
        cam.targetTexture = null;
        var runRect = (RectTransform)Button(root, "Run test").transform;
        var point = cam.WorldToScreenPoint(runRect.TransformPoint(runRect.rect.center));
        var eventData = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
        eventData.position = point;
        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
        root.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(eventData, hits);
        string hitNames = string.Join(",", hits.ConvertAll(h => h.gameObject.name));
        Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(overlay), "Overlay blocks clicks on test controls; hits=" + hits.Count + " [" + hitNames + "]; point=" + point + "; screen=" + Screen.width + "x" + Screen.height + "; camera=" + cam.pixelRect);
        SavePreview(cam, rt, "Assets/HintModalPreview.png");
        SessionState.SetString("PlayModeTest.ScreenshotPath", "Assets/HintButtonPreview.png");
    }
    static void SavePreview(Camera cam, RenderTexture target, string path) {
        cam.Render(); var previous = RenderTexture.active; RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
        System.IO.File.WriteAllBytes(path, image.EncodeToPNG()); RenderTexture.active = previous;
        UnityEngine.Object.Destroy(image);
    }
}
