global using static Liberty.Game.Server.CheatReason;
global using static Liberty.Game.Server.ListKind;
global using static Liberty.Game.Server.PlayerFiles_h;

namespace Liberty.Game.Server;
using System.IO;

public enum ListKind
{
    LIST_ALL = 0,
    LIST_FOLDERS = 1,
    LIST_FILES = 2,
}

public partial class SaveGameWriter : ISave, global::System.IDisposable
{
    public void Dispose() => Delete();

    public TextWriter? file()
    {
        return stream;
    }

    private StreamWriter? stream;
    private bool error;

    private const int SAVE_BUFFER_SIZE = 1 << 20;
}

public enum CheatReason
{
    CHEAT_NONE = 0,
    CHEAT_ASSETS = 1,
    CHEAT_NOT_SOLD = 2,
    CHEAT_CLASS = 3,
    CHEAT_OVERLOADED = 4,
}

public static partial class Globals
{
    public const uint MAX_CHARACTERS = 5;
    public const int MAX_MONEY = 999999999;
    public const float SHIP_VALUE = 0.8f;
    public const float CARGO_VALUE = 0.3f;

    public const string RESTART_NAME = "Restart";
    public const string AUTOSAVE_NAME = "AutoSave";
    public const string FILE_EXTENSION = "fl";
    public const uint AUTOSAVE_STRID = 1628;
    public const string NAME_KEY = "AKL!8167fGBA0712";
}

public static partial class PlayerFiles_h
{

    public const int LOGIN_BANNED = 0;
    public const int LOGIN_IN_USE = 1;
    public const int LOGIN_REJECTED = 2;
    public const int LOGIN_OK = 3;
    public const int LOGIN_NO_FOLDER = 6;
    public const int LOGIN_LOCKED = 7;
}
