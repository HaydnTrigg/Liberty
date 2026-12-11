namespace Liberty.Client;

public static class Program
{
    public static int Run()
    {
        new main_cpp.AppHandler();
        new NN_Chat_cpp.ChatHandler();
        new SupportHandler_cpp.LocalHandler();

        return Globals.Lancer_Main();
    }
}
