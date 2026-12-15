using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The Last Protocol > Build Multiplayer Test Scene
// Makes the network player prefab (a head and two hands that follow the real ones) and a small test scene
// "Assets/Scenes 1/Multiplayer_Test.unity" with a NetworkManager, a floor, a free camera and the Host / Join panel.
// Safe to run more than once: it replaces both. It does not touch Build Settings or any other scene.
public static class BuildMultiplayerTest
{
    const string PrefabFolder = "Assets/Prefabs/Multiplayer";
    const string PrefabPath = PrefabFolder + "/NetworkPlayer.prefab";
    const string MaterialPath = PrefabFolder + "/NetworkPlayer.mat";
    const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
    const string ScenePath = "Assets/Scenes 1/Multiplayer_Test.unity";

    [MenuItem("The Last Protocol/Build Multiplayer Test Scene")]
    static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run this again."); return; }
        Build();
        Debug.Log("Multiplayer test scene built: " + ScenePath);
    }

    // used from the command line:  Unity -batchmode -quit -projectPath unity -executeMethod BuildMultiplayerTest.BuildFromCommandLine
    public static void BuildFromCommandLine() { Build(); }

    static void Build()
    {
        EnsureFolder(PrefabFolder);
        GameObject playerPrefab = MakePlayerPrefab();
        MakeScene(playerPrefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static GameObject MakePlayerPrefab()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader != null ? shader : Shader.Find("Standard")) { color = new Color(0.2f, 0.85f, 0.75f) };
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        GameObject root = new GameObject("NetworkPlayer");
        root.AddComponent<NetworkObject>();
        NetworkTeamPlayer player = root.AddComponent<NetworkTeamPlayer>();

        player.head = Part(root.transform, "Head", PrimitiveType.Sphere, 0.25f, mat);
        GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);     // shows which way the head looks
        nose.name = "Nose";
        nose.transform.SetParent(player.head, false);
        nose.transform.localPosition = new Vector3(0f, 0f, 0.6f);
        nose.transform.localScale = new Vector3(0.25f, 0.25f, 0.5f);
        nose.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(nose.GetComponent<Collider>());

        player.leftHand = Part(root.transform, "LeftHand", PrimitiveType.Sphere, 0.1f, mat);
        player.rightHand = Part(root.transform, "RightHand", PrimitiveType.Sphere, 0.1f, mat);

        string path = PrefabPath;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // a visible piece whose position the owner sends to everyone (owner-controlled NetworkTransform)
    static Transform Part(Transform parent, string name, PrimitiveType shape, float size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(shape);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        NetworkTransform nt = go.AddComponent<NetworkTransform>();
        nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
        return go.transform;
    }

    static void MakeScene(GameObject playerPrefab)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject sun = new GameObject("Sun");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = new Vector3(3f, 1f, 3f);
        for (int i = 0; i < 5; i++)                                            // a few landmarks to see movement against
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Marker " + (i + 1);
            box.transform.position = new Vector3(-6f + i * 3f, 0.5f, 4f);
        }

        GameObject rig = new GameObject("Camera Rig");
        rig.tag = "MainCamera";
        rig.AddComponent<Camera>();
        rig.AddComponent<AudioListener>();
        rig.AddComponent<DesktopFlyCam>();
        rig.transform.position = new Vector3(0f, 1.6f, -4f);

        GameObject net = new GameObject("Network");
        NetworkManager manager = net.AddComponent<NetworkManager>();
        UnityTransport transport = net.AddComponent<UnityTransport>();
        manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
        manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(PrefabList(playerPrefab));

        new GameObject("Test panel").AddComponent<MultiplayerTestUI>();

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    // the list of things the network may spawn: it has to contain the player prefab
    static NetworkPrefabsList PrefabList(GameObject playerPrefab)
    {
        NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, PrefabListPath);
        }
        foreach (NetworkPrefab p in list.PrefabList) if (p.Prefab == playerPrefab) return list;
        list.Add(new NetworkPrefab { Prefab = playerPrefab });
        EditorUtility.SetDirty(list);
        return list;
    }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
