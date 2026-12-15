using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

// Connects two players through Unity Relay. The host calls HostAsync and gets a short join code, the teammate calls
// JoinAsync with that code. A scene needs a NetworkManager (with a UnityTransport): the session starts it for us as
// host or client. The code is what the website stores as the team's "relayCode" later on.
public static class RelayConnector
{
    public const int TeamSize = 2;

    // How the game talks to the Relay server. DTLS (Relay's default) is blocked on some networks, which shows up as
    // "Failed to establish connection with the Relay server". UDP and WSS are the alternatives.
    // The test panel lets you pick one; both players should use the same.
    public static RelayProtocol Protocol = RelayProtocol.UDP;

    public static ISession Current { get; private set; }
    public static bool InSession { get { return Current != null; } }

    // Signs in to Unity Services without a login screen. Safe to call more than once.
    // Two game copies on one computer share their saved login, so give each a different name with the
    // command line option  -profile second  (Multiplayer Play Mode players do not need it).
    static async Task EnsureSignedInAsync()
    {
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
            await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            string profile = ProfileFromCommandLine();
            if (!string.IsNullOrEmpty(profile)) AuthenticationService.Instance.SwitchProfile(profile);
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    static string ProfileFromCommandLine()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-profile") return args[i + 1];
        return null;
    }

    // Starts a network room and returns its join code (6 characters).
    public static async Task<string> HostAsync(int maxPlayers = TeamSize)
    {
        if (InSession) throw new InvalidOperationException("Already in a session. Leave it first.");
        await EnsureSignedInAsync();

        SessionOptions options = new SessionOptions { MaxPlayers = maxPlayers, IsPrivate = true }
            .WithRelayNetwork()
            .WithNetworkOptions(new NetworkOptions { RelayProtocol = Protocol });
        Current = await MultiplayerService.Instance.CreateSessionAsync(options);
        Debug.Log("RelayConnector: hosting, code " + Current.Code);
        return Current.Code;
    }

    // Joins the host's room with the code the host got.
    public static async Task JoinAsync(string code)
    {
        if (InSession) throw new InvalidOperationException("Already in a session. Leave it first.");
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Type the join code first.");
        await EnsureSignedInAsync();

        JoinSessionOptions options = new JoinSessionOptions().WithNetworkOptions(new NetworkOptions { RelayProtocol = Protocol });
        Current = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), options);
        Debug.Log("RelayConnector: joined " + Current.Code);
    }

    // Leaves the room. If the host leaves, the room is closed for everyone.
    public static async Task LeaveAsync()
    {
        ISession session = Current;
        Current = null;
        if (session == null) return;
        try
        {
            if (session.IsHost) await session.AsHost().DeleteAsync();
            else await session.LeaveAsync();
        }
        catch (Exception e) { Debug.LogWarning("RelayConnector: leaving failed (" + e.Message + ")."); }
    }
}
