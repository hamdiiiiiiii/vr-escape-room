using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

[InitializeOnLoad]
internal static class HauntedLightingReview
{
    const string Key = "HauntedLightingReview.";
    static int frames;
    static double start;
    static int phase;
    static readonly List<MonoBehaviour> flickers = new List<MonoBehaviour>();
    static readonly List<string> logs = new List<string>();
    static HauntedLightingReview()
    {
        string state = SessionState.GetString(Key + "State", "Idle");
        if (state == "WaitingForCompile") EditorApplication.delayCall += () => {
            SessionState.SetString(Key + "State", "EnteringPlayMode");
            EditorApplication.playModeStateChanged += OnState;
            EditorApplication.isPlaying = true;
        };
        else if (state == "EnteringPlayMode") {
            EditorApplication.playModeStateChanged += OnState;
            if (EditorApplication.isPlaying) Begin();
        }
        else if (state == "InPlayMode" && EditorApplication.isPlaying) EditorApplication.update += Tick;
    }
    static void OnState(PlayModeStateChange s) { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); }
    static void Begin() { EditorApplication.playModeStateChanged -= OnState; SessionState.SetString(Key + "State", "InPlayMode"); EditorApplication.update += Tick; }
    static void Check(bool value, string message) { logs.Add(message + "=" + value); if (!value) throw new System.Exception(message); }
    static void Tick()
    {
        if (++frames < 15) return;
        try {
            if (phase == 0) {
                start = EditorApplication.timeSinceStartup;
                Check(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Museum_Lighting", "Runtime environment owner");
                Check(RenderSettings.ambientMode == AmbientMode.Trilight && Mathf.Abs(RenderSettings.fogDensity - .016f) < .0001f, "Saved ambient and fog applied");
                var cam = Camera.main;
                Check(cam != null, "Main camera present");
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                Check(data != null && data.renderPostProcessing && (data.volumeLayerMask.value & 1) != 0, "Camera post-processing wiring");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                Check(pipeline != null && pipeline.name == "Museum Atmosphere URP Config" && !pipeline.supportsHDR, "Museum pipeline with HDR disabled");
                int museumVolumes = 0;
                foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include)) if (v.gameObject.scene.name == "Museum_Lighting") {
                    museumVolumes++;
                    Check(v.sharedProfile != null && v.sharedProfile.name == "HauntedHouseReadable Profile", "Museum profile assignment");
                    Check(AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(v.sharedProfile)).Length == 5, "All profile overrides persisted");
                    foreach (var c in v.sharedProfile.components) Check(AssetDatabase.Contains(c), "Persisted override " + c.name);
                }
                Check(museumVolumes == 1, "Single museum volume");
                foreach (var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)) if (m.GetType().Name == "LightFlicker") flickers.Add(m);
                Check(flickers.Count == 3, "Three existing flickers retained");
                int tests = 0;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (t.name == "TestingUI") tests++;
                Check(tests == 1, "Testing UI remains single and present");
                phase = 1;
                return;
            }
            double elapsed = EditorApplication.timeSinceStartup - start;
            if (elapsed > 6) throw new System.Exception("Lighting test timed out");
            if (phase == 1) {
                foreach (var f in flickers) {
                    var so = new SerializedObject(f);
                    float minimum = so.FindProperty("minIntensity").floatValue;
                    float maximum = so.FindProperty("maxIntensity").floatValue;
                    float actual = f.GetComponent<Light>().intensity;
                    Check(actual >= minimum - .001f && actual <= maximum + .001f, "Flicker range " + f.name + " actual=" + actual + " limits=" + minimum + ":" + maximum);
                }
                if (elapsed < .5) return;
                ScreenCapture.CaptureScreenshot("Assets/Scenes 1/Museum_Lighting/Review_AfterGame.png");
                foreach (var f in flickers) f.GetType().GetMethod("RestorePower").Invoke(f, null);
                phase = 2;
                return;
            }
            if (elapsed < 1.1) return;
            foreach (var f in flickers) {
                var so = new SerializedObject(f);
                float maximum = so.FindProperty("maxIntensity").floatValue;
                Check(Mathf.Abs(f.GetComponent<Light>().intensity - maximum) < .001f, "Restored stable light " + f.name);
            }
            var color = VolumeManager.instance.stack.GetComponent<ColorAdjustments>();
            Check(color != null && Mathf.Abs(color.postExposure.value + .1f) < .01f && Mathf.Abs(color.saturation.value + 15f) < .1f, "Museum grading wins over template volume");
            Finish("PASS\n" + string.Join("\n", logs));
        }
        catch (System.Exception e) { Finish("FAIL " + e.Message + "\n" + string.Join("\n", logs)); }
    }
    static void Finish(string result) {
        EditorApplication.update -= Tick;
        SessionState.SetString(Key + "Result", result);
        SessionState.SetString(Key + "State", "Done");
        EditorApplication.isPlaying = false;
    }
}
