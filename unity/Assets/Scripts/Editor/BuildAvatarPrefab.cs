using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The Last Protocol > Make Avatar 1 From My Avatar
// Takes the Character Creator export in Assets/Avatars (finalavatar.Fbx), pulls its textures and materials out of the FBX,
// sets them up for URP (normal maps, smoothness, hair cutouts, clear eyes), and saves Assets/Resources/Avatars/Avatar_1.prefab.
// The avatar showroom loads that prefab and shows it on the dais. Safe to run more than once.
public static class BuildAvatarPrefab
{
    const string OutDir = "Assets/Avatars/Extracted";
    const string TexRoot = "Assets/Avatars/textures";
    const string PrefabFolder = "Assets/Resources/Avatars";
    const string PrefabPath = "Assets/Resources/Avatars/Avatar_1.prefab";
    const float TargetHeight = 1.75f;

    [MenuItem("The Last Protocol/Make Avatar 1 From My Avatar")]
    static void Run()
    {
        if (EditorApplication.isPlaying) { Msg("Stop Play mode first, then run this again."); return; }

        string modelPath = FindModel();
        if (modelPath == null) { Msg("Could not find finalavatar.Fbx inside Assets/Avatars."); return; }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);   // make sure newly copied pictures are imported
        EnsureFolder(OutDir);
        EnsureFolder(OutDir + "/Textures");
        EnsureFolder(OutDir + "/Materials");

        ResetMaterialLinks(modelPath);
        string extractInfo = ExtractFromModel(modelPath);
        int fixedCount = FixMaterials();
        int colorMaps = CountColorMaps();
        string result = MakePrefab(modelPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        string warn = colorMaps == 0
            ? "\n\nWARNING: no color textures were found, so the avatar will look white or pink.\nIn the Project window click finalavatar, open the Inspector, go to the Materials tab, click Extract Textures (pick Assets/Avatars/Extracted/Textures), then Extract Materials (pick Assets/Avatars/Extracted/Materials). Then run this menu item again."
            : "";
        string texDir = TexRoot + "/finalavatar";
        int pics = 0;
        if (Directory.Exists(texDir))
            foreach (string f in Directory.GetFiles(texDir, "*_Diffuse.*"))
                if (!f.EndsWith(".meta")) pics++;
        Msg(result + "\n\n" + extractInfo + "\nColor pictures found in " + texDir + ": " + pics + "\nMaterials set up: " + fixedCount + "\nMaterials with a color texture: " + colorMaps + warn + "\n\nNow run The Last Protocol > Build Avatar Showroom (if you have not since the last update), save the scene with Ctrl+S, press Play and click CHOOSE YOUR CHARACTER.");
    }

    // ------------------------------------------------------------------ model

    static string FindModel()
    {
        string[] guids = AssetDatabase.FindAssets("finalavatar t:Model", new[] { "Assets/Avatars" });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.ToLowerInvariant().EndsWith(".fbx")) return p;
        }
        return null;
    }

    // After the Extracted folder was deleted the model still points at the deleted materials (that is what makes it pink).
    // Clearing those links makes the importer build fresh materials again.
    static void ResetMaterialLinks(string modelPath)
    {
        ModelImporter mi = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (mi == null) return;

        // Keep a link only if the material it points to still exists. Everything else is removed.
        List<AssetImporter.SourceAssetIdentifier> remove = new List<AssetImporter.SourceAssetIdentifier>();
        foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, Object> kv in mi.GetExternalObjectMap())
        {
            if (kv.Key.type != typeof(Material)) continue;
            string target = kv.Value != null ? AssetDatabase.GetAssetPath(kv.Value) : "";
            if (string.IsNullOrEmpty(target) || !File.Exists(target)) remove.Add(kv.Key);
        }
        if (remove.Count == 0) return;
        foreach (AssetImporter.SourceAssetIdentifier id in remove) mi.RemoveRemap(id);
        mi.SaveAndReimport();
        Debug.Log("Make Avatar 1: cleared " + remove.Count + " dead material links.");
    }

    static int CountColorMaps()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { OutDir + "/Materials" }))
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) n++;
        }
        return n;
    }

    static string ExtractFromModel(string modelPath)
    {
        int texCount = 0, matCount = 0;

        // 0. the textures stored inside the FBX itself (the same thing as the Extract Textures button in the Inspector)
        string extractedDir = OutDir + "/Textures";
        int extractedFiles = 0;
        ModelImporter mi0 = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (mi0 != null)
        {
            try
            {
                mi0.ExtractTextures(extractedDir);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            catch (System.Exception e) { Debug.LogWarning("Extract Textures: " + e.Message); }
        }
        foreach (string f in Directory.GetFiles(extractedDir))
            if (!f.EndsWith(".meta")) extractedFiles++;
        // 1. textures embedded in the FBX
        List<Texture2D> texs = new List<Texture2D>();
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
        {
            Texture2D t = o as Texture2D;
            if (t != null && AssetDatabase.IsSubAsset(t)) texs.Add(t);
        }
        texCount = texs.Count;
        if (texs.Count > 0)
        {
            foreach (Texture2D t in texs)
            {
                string p = AssetDatabase.GenerateUniqueAssetPath(OutDir + "/Textures/" + Safe(t.name) + ".png");
                string err = AssetDatabase.ExtractAsset(t, p);
                if (!string.IsNullOrEmpty(err)) Debug.LogWarning("Texture extract: " + err);
            }
            AssetDatabase.WriteImportSettingsIfDirty(modelPath);
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        }

        // 2. materials made by the FBX importer
        List<Material> mats = new List<Material>();
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
        {
            Material m = o as Material;
            if (m != null && AssetDatabase.IsSubAsset(m)) mats.Add(m);
        }
        matCount = mats.Count;
        if (mats.Count > 0)
        {
            foreach (Material m in mats)
            {
                string p = AssetDatabase.GenerateUniqueAssetPath(OutDir + "/Materials/" + Safe(m.name) + ".mat");
                string err = AssetDatabase.ExtractAsset(m, p);
                if (!string.IsNullOrEmpty(err)) Debug.LogWarning("Material extract: " + err);
            }
            AssetDatabase.WriteImportSettingsIfDirty(modelPath);
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        }
        return "Pulled out of the FBX: " + extractedFiles + " texture files, " + matCount + " materials.";
    }

    // ------------------------------------------------------------------ materials

    static int FixMaterials()
    {
        // map: folder name -> asset path of the folder (the texture folders are named after the materials)
        Dictionary<string, string> folders = new Dictionary<string, string>();
        if (Directory.Exists(TexRoot))
        {
            foreach (string d in Directory.GetDirectories(TexRoot, "*", SearchOption.AllDirectories))
            {
                string unified = d.Replace('\\', '/');
                string name = Path.GetFileName(unified);
                if (!folders.ContainsKey(name)) folders[name] = unified;
            }
        }

        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { OutDir + "/Materials" }))
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null) continue;
            string folder;
            folders.TryGetValue(m.name, out folder);
            Apply(m, folder);
            EditorUtility.SetDirty(m);
            count++;
        }
        return count;
    }

    static void Apply(Material m, string folder)
    {
        string n = m.name;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null && m.shader != lit) m.shader = lit;

        bool cornea = n.Contains("Cornea");
        bool occlusion = n.Contains("Occlusion");
        bool tear = n.ToLowerInvariant().Contains("tear");
        bool skin = n.StartsWith("Std_Skin") || n.Contains("Nails");
        bool hair = n.Contains("Hair") || n.Contains("Scalp") || n.Contains("Eyelash");
        bool eyeBall = n.StartsWith("Std_Eye_");

        // --- clear parts of the eye: very faint glass / shadow layers instead of white shells
        if (cornea || occlusion || tear)
        {
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            Color c = cornea ? new Color(1f, 1f, 1f, 0.05f) : occlusion ? new Color(0f, 0f, 0f, 0.22f) : new Color(1f, 1f, 1f, 0.04f);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", cornea ? 1f : 0.2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            return;
        }

        // --- color texture: the one extracted from the FBX itself wins; old copies are only a fallback
        if (!cornea)
        {
            string basePath = FindIn(OutDir + "/Textures", n + "_Diffuse");
            if (basePath == null && m.GetTexture("_BaseMap") == null) basePath = FindColorTexture(folder, n);
            if (basePath != null)
            {
                AssetDatabase.ImportAsset(basePath, ImportAssetOptions.ForceSynchronousImport);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
                m.SetColor("_BaseColor", Color.white);
            }
        }

        // --- normal map: the real one (Name_Normal) if it exists next to the model textures or in the extracted textures
        string ownNormal = FindIn(OutDir + "/Textures", n + "_Normal");
        if (ownNormal != null || m.GetTexture("_BumpMap") == null)
        {
            string normalPath = ownNormal != null ? ownNormal : FindNamed(folder, n + "_Normal");
            if (normalPath != null)
            {
                m.SetTexture("_BumpMap", LoadTex(normalPath, true, false));
                m.EnableKeyword("_NORMALMAP");
            }
        }
        if (m.GetTexture("_BumpMap") != null) m.SetFloat("_BumpScale", skin ? 0.8f : hair ? 0.5f : 1f);

        // --- shine: plain values instead of the exported maps (those made the surface sparkle and blow out under the showroom lights)
        m.SetTexture("_MetallicGlossMap", null);
        m.DisableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", skin ? 0.32f : hair ? 0.4f : eyeBall ? 0.6f : 0.28f);
        m.SetFloat("_SpecularHighlights", 1f);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

        // --- the normal map must be imported as a normal map, otherwise the surface looks like noise
        Texture bump = m.GetTexture("_BumpMap");
        if (bump != null)
        {
            LoadTex(AssetDatabase.GetAssetPath(bump), true, false);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", skin ? 0.8f : hair ? 0.5f : 1f);
        }

        // --- ambient occlusion
        if (folder != null && m.GetTexture("_OcclusionMap") == null)
        {
            string ao = folder + "/" + n + "_ao.jpg";
            if (File.Exists(ao) && !hair)
            {
                m.SetTexture("_OcclusionMap", LoadTex(ao, false, true));
                m.EnableKeyword("_OCCLUSIONMAP");
            }
        }
        if (m.GetTexture("_OcclusionMap") != null)
        {
            LoadTex(AssetDatabase.GetAssetPath(m.GetTexture("_OcclusionMap")), false, true);
            m.SetFloat("_OcclusionStrength", 0.7f);
        }
        m.SetColor("_EmissionColor", Color.black);
        m.DisableKeyword("_EMISSION");

        // --- hair, scalp, eyelashes: cut out with the alpha of the color texture, visible from both sides
        if (hair)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = 2450;
        }
    }

    static string FindIn(string dir, string baseName)
    {
        foreach (string e in new[] { ".png", ".jpg", ".tga" })
        {
            string p = dir + "/" + baseName + e;
            if (File.Exists(p)) return p;
        }
        return null;
    }

    static string FindColorTexture(string folder, string n)
    {
        string[] suffixes = { "_Diffuse", "_BaseMap", "_BaseColor", "_Albedo" };
        foreach (string suf in suffixes)
        {
            string p = FindNamed(folder, n + suf);
            if (p != null) return p;
        }
        return null;
    }

    // Looks for name + .png/.jpg/.tga in the material's texture folder, then Assets/Avatars/Extracted/Textures, then Assets/Avatars/textures/finalavatar.
    static string FindNamed(string folder, string baseName)
    {
        string[] exts = { ".png", ".jpg", ".tga" };
        string[] dirs = folder != null ? new[] { folder, OutDir + "/Textures", TexRoot + "/finalavatar" } : new[] { OutDir + "/Textures", TexRoot + "/finalavatar" };
        foreach (string d in dirs)
            foreach (string e in exts)
            {
                string p = d + "/" + baseName + e;
                if (File.Exists(p)) return p;
            }
        return null;
    }

    static Texture2D LoadTex(string path, bool normal, bool linear)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            bool changed = false;
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            if (!normal && linear && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ------------------------------------------------------------------ prefab

    static string MakePrefab(string modelPath)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null) return "The model could not be loaded.";

        EnsureFolder("Assets/Resources");
        EnsureFolder(PrefabFolder);

        GameObject root = new GameObject("Avatar_1");
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.transform.SetParent(root.transform, false);
        foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);
        foreach (Light l in inst.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);

        Bounds b = GetBounds(inst);
        float height = b.size.y;
        if (height > 0.01f && (height < 1.2f || height > 2.4f))
            inst.transform.localScale = Vector3.one * (TargetHeight / height);
        b = GetBounds(inst);
        inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);

        foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.updateWhenOffscreen = true;

        // no shadows on the avatar: the self-shadowing from the spotlights makes cloth look like a noisy mosaic ("shadow acne")
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            r.receiveShadows = false;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // underwear is always hidden under the clothes and only causes flickering where surfaces overlap
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            if (r.name.Contains("Underwear")) r.enabled = false;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab != null ? "Saved " + PrefabPath + "\nHeight on the dais: " + GetBoundsHeight(prefab).ToString("0.00") + " m" : "Could not save the prefab.";
    }

    static Bounds GetBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static float GetBoundsHeight(GameObject prefab)
    {
        GameObject tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        float h = GetBounds(tmp).size.y;
        Object.DestroyImmediate(tmp);
        return h;
    }

    // ------------------------------------------------------------------ helpers

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static string Safe(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s;
    }

    static void Msg(string message)
    {
        EditorUtility.DisplayDialog("Make Avatar 1", message, "OK");
    }
}
