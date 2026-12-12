using System;
using System.Collections.Generic;

namespace Liberty.Game.Content.Bases;

public class RoomInfo
{
    public List<RoomUser> Users = new();
    public List<Character> Characters = new();
    public List<Character> ClientCharacters = new();

    public bool HasUser(uint client, uint user)
    {
        foreach (RoomUser entry in Users)
        {
            if (entry.Client == client && entry.User == user)
            {
                return true;
            }
        }
        return false;
    }

    public bool HasCharacter(uint client, int placement)
    {
        foreach (Character character in Characters)
        {
            if (character.Client == client && character.Placement == placement)
            {
                return true;
            }
        }
        return false;
    }

    public void AddUser(uint client, uint user)
    {
        foreach (RoomUser roomUser in Users)
        {
            if (roomUser.Client == client && roomUser.User == user)
            {
                roomUser.Count++;
                return;
            }
        }

        RoomUser entry = new();
        entry.Client = client;
        entry.User = user;
        entry.Count = 1;
        Users.Add(entry);
    }

    public void RemoveUser(uint client, uint user)
    {
        for (int index = 0; index < Users.Count; index++)
        {
            RoomUser entry = Users[index];
            if (entry.Client == client && entry.User == user)
            {
                if (--entry.Count == 0)
                {
                    Users.RemoveAt(index);
                }
                return;
            }
        }
    }

    public bool FindCharacter(string fixture, uint client, ref Character? character)
    {
        foreach (Character candidate in Characters)
        {
            if (string.Equals(fixture, candidate.Fixture, StringComparison.OrdinalIgnoreCase) && candidate.Client == client)
            {
                character = candidate;
                return true;
            }
        }
        return false;
    }

    public int CountCharacters(uint client)
    {
        int result = 0;
        foreach (Character character in Characters)
        {
            if (character.Client == client)
            {
                result++;
            }
        }
        return result;
    }
}
