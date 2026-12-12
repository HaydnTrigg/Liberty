namespace Liberty.Client.Interface;

public static class WindowMessages
{
    public const uint Close = 0x0010;
    public const uint EraseBackground = 0x0014;
    public const uint ActivateApp = 0x001C;
    public const uint NonClientHitTest = 0x0084;
    public const uint KeyDown = 0x0100;
    public const uint KeyUp = 0x0101;
    public const uint Character = 0x0102;
    public const uint SystemKeyDown = 0x0104;
    public const uint SystemKeyUp = 0x0105;
    public const uint InitializeDialog = 0x0110;
    public const uint Command = 0x0111;
    public const uint SystemCommand = 0x0112;
    public const uint LeftButtonDown = 0x0201;
    public const uint ImeCharacter = 0x0286;
}
