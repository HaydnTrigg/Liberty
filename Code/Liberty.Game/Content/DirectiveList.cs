using System.Collections.Generic;
using Liberty.Game.Content.Directives;

namespace Liberty.Game.Content;

public class DirectiveList : List<NpcDirective?>
{
    public DirectiveList()
    {
    }

    public DirectiveList(IEnumerable<NpcDirective?> directives)
        : base(directives)
    {
    }

    public DirectiveList Clone() => new(this);

    public void CopyFrom(DirectiveList other)
    {
        Clear();
        AddRange(other);
    }
}
