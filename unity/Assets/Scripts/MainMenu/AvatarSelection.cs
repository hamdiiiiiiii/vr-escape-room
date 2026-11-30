using System;
using UnityEngine;

// The player's saved avatar choice. Static, so any scene can read it:
//   AvatarSelection.Index      0..4
//   AvatarSelection.Name       "AVATAR 1".."AVATAR 5"
//   AvatarSelection.Id         "avatar_1".."avatar_5"
//   AvatarSelection.PlayerName the name typed in the showroom
// Saved in PlayerPrefs. Changed fires after the choice or the name changes.
public static class AvatarSelection
{
    public const int Count = 5;
    public const string DefaultPlayerName = "Player_One";

    const string IndexKey = "avatarIndex";
    const string NameKey = "playerName";

    static int index = -1;
    static string playerName;

    public static event Action Changed;

    public static int Index { get { Load(); return index; } }
    public static string Name { get { return NameOf(Index); } }
    public static string Id { get { return IdOf(Index); } }
    public static string PlayerName { get { Load(); return playerName; } }

    public static string NameOf(int i) { return "AVATAR " + (i + 1); }
    public static string IdOf(int i) { return "avatar_" + (i + 1); }

    // Saves the choice. Called by the CONFIRM button.
    public static void Set(int newIndex, string newPlayerName)
    {
        Load();
        newIndex = Mathf.Clamp(newIndex, 0, Count - 1);
        string cleaned = string.IsNullOrWhiteSpace(newPlayerName) ? DefaultPlayerName : newPlayerName.Trim();
        bool changed = newIndex != index || cleaned != playerName;

        index = newIndex;
        playerName = cleaned;
        PlayerPrefs.SetInt(IndexKey, index);
        PlayerPrefs.SetString(NameKey, playerName);
        PlayerPrefs.Save();

        if (changed && Changed != null) Changed();
    }

    static void Load()
    {
        if (index >= 0) return;
        index = Mathf.Clamp(PlayerPrefs.GetInt(IndexKey, 0), 0, Count - 1);
        playerName = PlayerPrefs.GetString(NameKey, DefaultPlayerName);
    }
}
