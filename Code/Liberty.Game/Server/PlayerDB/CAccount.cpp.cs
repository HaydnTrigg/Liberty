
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
        string file = "";

        MakePath(ref file, folder, "name", null);
        CFile? @in = CFile.fopen(file, "rb");
        if (@in != null)
        {
            byte[] scrambled = new byte[1024 * sizeof(char)];
            string text = "";
            int count = CFile.fread(scrambled, sizeof(char), 1024, @in);
            CFile.fclose(@in);
            Unscramble(ref text, new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(new global::System.ReadOnlySpan<byte>(scrambled, 0, count * sizeof(char)))), count, NAME_KEY);
            int end = text.IndexOf('\0');
            name = end >= 0 ? text.Substring(0, end) : text;
        }

        MakePath(ref file, folder, "banned", null);
        CFile? banned = CFile.fopen(file, "rb");
        if (banned != null)
        {
            enabled = false;
            CFile.fclose(banned);
        }

        MakePath(ref file, folder, "admin", null);
        CFile? rights = CFile.fopen(file, "rb");
        if (rights != null)
        {
            admin = true;
            CFile.fclose(rights);
        }
    }

    public void AppendCharacterNames(StdList<string> arg0)
    {
    }

    public void DeleteCharacterFromID(ref string file_name)
    {
        for (var it = characters.begin(); it != characters.end(); ++it)
        {
            string file;
            file = "";
            GetCharacterFile(ref file, it.Value);
            if (CRuntime.StrICmp(file_name, file) == 0)
            {
                GetAccountPath(ref file, name);
                GetCharacterFile(ref file, it.Value);
                CRuntime._unlink(file);
                characters.erase(it);
                return;
            }
        }
    }

    public void ForceLogout()
    {
        StdVector<uint> logged_in = clients.Clone();
        foreach (uint client in logged_in)
        {
            pClient.CDPClientProxy__Disconnect(client);
        }
    }
}

internal static partial class CAccount_cpp
{
}
