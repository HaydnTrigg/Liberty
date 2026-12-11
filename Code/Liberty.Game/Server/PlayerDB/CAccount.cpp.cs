
namespace Liberty.Game.Server;
using static Liberty.Game.Server.CAccount_cpp;

public partial class CAccount
{
    public CAccount()
    {
        locked = false;
        enabled = true;
        admin = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void InitFromFolder(string? folder)
    {
        string? text = ReadAccountNameFile(MakePath(folder, "name", null));
        if (text != null)
        {
            int end = text.IndexOf('\0');
            name = end >= 0 ? text.Substring(0, end) : text;
        }

        if (global::System.IO.File.Exists(MakePath(folder, "banned", null)))
        {
            enabled = false;
        }
        if (global::System.IO.File.Exists(MakePath(folder, "admin", null)))
        {
            admin = true;
        }
    }

    public void DeleteCharacterFromID(ref string file_name)
    {
        for (int i = 0; i < characters.Count; i++)
        {
            if (global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(file_name, GetCharacterFile("", characters[i])))
            {
                DeleteFile(GetCharacterFile(GetAccountPath(name), characters[i]));
                characters.RemoveAt(i);
                return;
            }
        }
    }

    public void ForceLogout()
    {
        global::System.Collections.Generic.List<uint> logged_in = new(clients);
        foreach (uint client in logged_in)
        {
            ServerModule.Current.pClient.CDPClientProxy__Disconnect(client);
        }
    }
}

internal static partial class CAccount_cpp
{
}
