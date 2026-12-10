
namespace Liberty.Client;

public partial class NN_ArrivalText : WinControl
{
    public TextControl? text;
    public float showTime;
    public float delay;
    public bool named;
}

public static partial class Globals
{
    public static NN_ArrivalText? arrivalTextWindow;
}
