using System.Collections.Generic;
using System.IO;
using Liberty.Files.Text;

namespace Liberty.Game.Server.Players;

public class Account
{
    public string Name = "";
    public string Id = "";
    public List<string> Characters = new();
    public bool Locked;
    public bool Enabled;
    public bool Administrator;
    public List<ClientId> Clients = new();

    public Account()
    {
        Enabled = true;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void InitializeFromFolder(string? folder)
    {
        string? text = PlayerFiles.ReadAccountNameFile(PlayerFiles.MakePath(folder, "name", null));
        if (text != null)
        {
            int end = text.IndexOf('\0');
            Name = end >= 0 ? text.Substring(0, end) : text;
        }

        if (File.Exists(PlayerFiles.MakePath(folder, "banned", null)))
        {
            Enabled = false;
        }
        if (File.Exists(PlayerFiles.MakePath(folder, "admin", null)))
        {
            Administrator = true;
        }
    }

    public void DeleteCharacterFromId(ref string fileName)
    {
        for (int characterIndex = 0; characterIndex < Characters.Count; characterIndex++)
        {
            if (AsciiLowerCaseComparer.Instance.Equals(fileName, PlayerFiles.GetCharacterFile("", Characters[characterIndex])))
            {
                PlayerFiles.DeleteFile(PlayerFiles.GetCharacterFile(PlayerFiles.GetAccountPath(Name), Characters[characterIndex]));
                Characters.RemoveAt(characterIndex);
                return;
            }
        }
    }

    public void ForceLogout()
    {
        List<ClientId> loggedIn = new(Clients);
        foreach (ClientId client in loggedIn)
        {
            ServerModule.Current.Client.DropClient(client);
        }
    }
}
