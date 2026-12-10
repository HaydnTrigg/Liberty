
namespace Liberty.Game.Common;

public partial interface CommReferrable
{
    CommReferrable_State CommReferrable_state { get; }

    ref string msgIdPrefix => ref CommReferrable_state.msgIdPrefix;

    static void Construct(CommReferrable self)
    {
    }
}

public partial class CommReferrable_State
{
    public string msgIdPrefix = "";
}
