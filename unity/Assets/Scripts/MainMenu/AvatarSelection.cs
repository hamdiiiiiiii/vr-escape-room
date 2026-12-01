using System;
using UnityEngine;

// The player's saved avatar choice. Static, so any scene can read it:
//   AvatarSelection.Index           0..4
//   AvatarSelection.Name            "AVATAR 1".."AVATAR 5"
//   AvatarSelection.Id              "avatar_1".."avatar_5"
//   AvatarSelection.PlayerName      the name typed in the showroom
//   AvatarSelection.TeamColorIndex  0..4 (index into TeamColors)
// Saved in PlayerPrefs. Changed fires after the choice, the name or the team color changes.
public static class AvatarSelection
{
    public const int Count = 5;
    public const string DefaultPlayerName = "Player_One";

    // blue, amber, green, purple, red (same order as the swatches in the showroom)
    public static readonly Color[] TeamColors =
    {
        new Color(0.20f, 0.45f, 0.85f, 1f),
        new Color(1.00f, 0.62f, 0.15f, 1f),
        new Color(0.25f, 0.80f, 0.35f, 1f),
        new Color(0.55f, 0.35f, 0.90f, 1f),
        new Color(0.90f, 0.25f, 0.30f, 1f),
    };
    public const int DefaultTeamColor = 1;

    const string IndexKey = "avatarIndex";
    const string NameKey = "playerName";
    const string TeamKey = "teamColor";

    static int index = -1;
    static string playerName;
    static int teamColor = DefaultTeamColor;

    public static event Action Changed;

    public static int Index { get { Load(); return index; } }
    public static string Name { get { return NameOf(Index); } }
    public static string Id { get { return IdOf(Index); } }
    public static string PlayerName { get { Load(); return playerName; } }
    public static int TeamColorIndex { get { Load(); return teamColor; } }
    public static Color TeamColor { get { return TeamColors[TeamColorIndex]; } }

    public static string NameOf(int i) { return "AVATAR " + (i + 1); }
    public static string IdOf(int i) { return "avatar_" + (i + 1); }

    // Saves the choice and the name (keeps the current team color).
    public static void Set(int newIndex, string newPlayerName)
    {
        Load();
        Set(newIndex, newPlayerName, teamColor);
    }

    // Saves the choice, the name and the team color. Called by the SAVE and JOIN GAME buttons.
    public static void Set(int newIndex, string newPlayerName, int newTeamColor)
    {
        Load();
        newIndex = Mathf.Clamp(newIndex, 0, Count - 1);
        newTeamColor = Mathf.Clamp(newTeamColor, 0, TeamColors.Length - 1);
        string cleaned = string.IsNullOrWhiteSpace(newPlayerName) ? DefaultPlayerName : newPlayerName.Trim();
        bool changed = newIndex != index || cleaned != playerName || newTeamColor != teamColor;

        index = newIndex;
        playerName = cleaned;
        teamColor = newTeamColor;
        PlayerPrefs.SetInt(IndexKey, index);
        PlayerPrefs.SetString(NameKey, playerName);
        PlayerPrefs.SetInt(TeamKey, teamColor);
        PlayerPrefs.Save();

        if (changed && Changed != null) Changed();
    }

    static void Load()
    {
        if (index >= 0) return;
        index = Mathf.Clamp(PlayerPrefs.GetInt(IndexKey, 0), 0, Count - 1);
        playerName = PlayerPrefs.GetString(NameKey, DefaultPlayerName);
        teamColor = Mathf.Clamp(PlayerPrefs.GetInt(TeamKey, DefaultTeamColor), 0, TeamColors.Length - 1);
    }
}
