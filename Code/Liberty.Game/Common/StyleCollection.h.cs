using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial struct StyleCollection
{
    public partial class Style : RenderDisplayList
    {
        public Style()
        {
        }
    }

    internal static Dictionary<ushort, StyleCollection.Style> mStyles = [];
}
