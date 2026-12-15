using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class IdMaker
{
    public ObjectId AllocateObjectId()
    {
        return new ObjectId(NextObjectId++ & NicknameId.IdMask);
    }

    public static IdMaker? TheMaker;

    protected IdMaker()
    {
        NicknameCrc = null;
        NextObjectId = 1;
    }

    protected Crc? NicknameCrc;
    protected uint NextObjectId;

    public static IdMaker GetInstance()
    {
        if (TheMaker == null)
        {
            TheMaker = new IdMaker();
        }
        return TheMaker;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public static void Shutdown()
    {
        TheMaker?.Delete();
        TheMaker = null;
    }

    [MemberNotNull(nameof(NicknameCrc))]
    public void Initialize()
    {
        if (NicknameCrc != null)
        {
            return;
        }

        NicknameCrc = new Crc();
    }

    public uint CreateStaticId(string? name)
    {
        if (NicknameCrc == null)
        {
            Initialize();
        }

        if (name == null)
        {
            return 0;
        }

        uint crc = NicknameCrc.Compute(name);
        return (crc >> (32 - Crc.Width)) | NicknameId.StaticBit;
    }
}
