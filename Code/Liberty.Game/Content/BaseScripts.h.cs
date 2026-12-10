global using static Liberty.Game.Content.BaseScripts_h;

namespace Liberty.Game.Content;

public static partial class Globals
{
    public static void AddScriptString(CharacterBehaviorDescription desc, string? script, int type)
    {
        if (script != null && script.Length != 0)
        {
            desc.add_string(script, type);
        }
    }
}

public static partial class BaseScripts_h
{
    public const int SEGMENT_FIDGET = 0;
    public const int SEGMENT_A01aG = 1;
    public const int SEGMENT_A02aG = 2;
    public const int SEGMENT_A02cG = 3;
    public const int SEGMENT_A02dG = 4;
    public const int SEGMENT_A02eB = 5;
    public const int SEGMENT_A03aG = 6;
    public const int SEGMENT_A04aG = 7;
    public const int SEGMENT_C01aR = 8;
    public const int SEGMENT_D01aN = 9;
    public const int SEGMENT_D01bG = 10;
    public const int SEGMENT_D01cG = 11;
    public const int SEGMENT_D01dG = 12;
    public const int SEGMENT_D01fG = 13;
    public const int SEGMENT_D01fGm = 14;
    public const int SEGMENT_D01hG = 15;
    public const int SEGMENT_D01kG = 16;
    public const int SEGMENT_D01kGm = 17;
    public const int SEGMENT_D02aP = 18;
    public const int SEGMENT_D02aPm = 19;
    public const int SEGMENT_D02bP = 20;
    public const int SEGMENT_D02dP = 21;
    public const int SEGMENT_D02eP = 22;
    public const int SEGMENT_D03aN = 23;
    public const int SEGMENT_D04aG = 24;
    public const int SEGMENT_D04bB = 25;
    public const int SEGMENT_D05aP = 26;
    public const int SEGMENT_D05bP = 27;
    public const int SEGMENT_D06aG = 28;
    public const int SEGMENT_D07aG = 29;
    public const int SEGMENT_D07bG = 30;
    public const int SEGMENT_F01aB = 31;
    public const int SEGMENT_F01bB = 32;
    public const int SEGMENT_F01dG = 33;
    public const int SEGMENT_F01eG = 34;
    public const int SEGMENT_F01fG = 35;
    public const int SEGMENT_F01jG = 36;
    public const int SEGMENT_F02aP = 37;
    public const int SEGMENT_F03aR = 38;
    public const int SEGMENT_F03bR = 39;
    public const int SEGMENT_F03cR = 40;
    public const int SEGMENT_F03dR = 41;
    public const int SEGMENT_F04aG = 42;
    public const int SEGMENT_F04dG = 43;
    public const int SEGMENT_F04fG = 44;
    public const int SEGMENT_F04gP = 45;
    public const int SEGMENT_F05aG = 46;
    public const int SEGMENT_F05bG = 47;
    public const int SEGMENT_F05cG = 48;
    public const int SEGMENT_F06aP = 49;
    public const int SEGMENT_F07aP = 50;
    public const int SEGMENT_F07bP = 51;
    public const int SEGMENT_F07cP = 52;
    public const int SEGMENT_F08dR = 53;
    public const int SEGMENT_F08bR = 54;
    public const int SEGMENT_F08cR = 55;
    public const int SEGMENT_F09bP = 56;
    public const int SEGMENT_F10aR = 57;
    public const int SEGMENT_F10bR = 58;
    public const int SEGMENT_F10bRm = 59;
    public const int SEGMENT_W01cG = 60;
    public const int SEGMENT_W01bB = 61;
    public const int SEGMENT_W02aF = 62;
    public const int SEGMENT_W03bB = 63;
    public const int SEGMENT_W04bP = 64;
    public const int SEGMENT_W04cP = 65;
    public const int SCRIPT_SEGMENT_COUNT = 66;
}
