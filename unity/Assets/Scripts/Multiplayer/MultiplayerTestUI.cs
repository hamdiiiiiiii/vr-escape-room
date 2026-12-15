using System;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;

// A plain on-screen panel for trying multiplayer without a headset: Host shows a join code, the other copy types it
// and presses Join. Only for the Multiplayer_Test scene. The real game will start a team from the website instead.
public class MultiplayerTestUI : MonoBehaviour
{
    // Some networks block one of these. DTLS is the Relay default, UDP is the same without encryption,
    // and WSS goes over the normal web port. If one fails, stop, press Play again and try another.
    static readonly string[] ProtocolNames = { "DTLS", "UDP", "WSS" };
    static readonly RelayProtocol[] Protocols = { RelayProtocol.DTLS, RelayProtocol.UDP, RelayProtocol.WSS };
    int protocolIndex = 1;

    string joinCode = "";
    string status = "Not connected.";
    string hostCode = "";
    bool busy;

    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(16, 16, 340, 360), GUI.skin.box);
        GUILayout.Label("Multiplayer test");
        GUILayout.Label(status);

        NetworkManager nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening)
            GUILayout.Label("Players connected: " + nm.ConnectedClientsIds.Count + (nm.IsHost ? "  (you are the host)" : ""));

        GUI.enabled = !busy && !RelayConnector.InSession;
        GUILayout.Label("Connection type (use the same on both players)");
        protocolIndex = GUILayout.Toolbar(protocolIndex, ProtocolNames);
        RelayConnector.Protocol = Protocols[protocolIndex];
        GUILayout.Space(6);
        if (GUILayout.Button("Host a room")) Host();
        GUILayout.Space(6);
        GUILayout.Label("Join code");
        joinCode = GUILayout.TextField(joinCode, 12).ToUpperInvariant();
        if (GUILayout.Button("Join")) Join();

        GUI.enabled = !busy && RelayConnector.InSession;
        GUILayout.Space(6);
        if (!string.IsNullOrEmpty(hostCode) && GUILayout.Button("Copy code " + hostCode)) GUIUtility.systemCopyBuffer = hostCode;
        if (GUILayout.Button("Leave")) Leave();
        GUI.enabled = true;
        GUILayout.EndArea();
    }

    async void Host()
    {
        busy = true; status = "Creating the room...";
        try { hostCode = await RelayConnector.HostAsync(); status = "Hosting. Give this code to your teammate: " + hostCode; }
        catch (Exception e) { status = "Could not host: " + e.Message; Debug.LogException(e); }
        busy = false;
    }

    async void Join()
    {
        busy = true; status = "Joining...";
        try { await RelayConnector.JoinAsync(joinCode); status = "Joined room " + joinCode + "."; hostCode = ""; }
        catch (Exception e) { status = "Could not join: " + e.Message; Debug.LogException(e); }
        busy = false;
    }

    async void Leave()
    {
        busy = true;
        await RelayConnector.LeaveAsync();
        hostCode = ""; status = "Left the room.";
        busy = false;
    }
}
