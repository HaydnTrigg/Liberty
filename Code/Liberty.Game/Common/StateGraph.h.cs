
namespace Liberty.Game.Common
{

    public partial class IStateGraph
    {
        public IStateGraph()
        {
            foreach (float[] row in weights)
            {
                global::System.Array.Clear(row);
            }
            id = -1;
        }

        public int id;
        public int escort;
        public string name { get; set => field = Text.Fit(value, 63); } = "";
        public float[][] weights = Arrays.Jagged<float>(21, 21);
    }
}

namespace Liberty.Game.Server
{
    public static partial class Pub
    {
        public static partial class StateGraph
        {
            public enum Type
            {
            }
        }
    }
}
