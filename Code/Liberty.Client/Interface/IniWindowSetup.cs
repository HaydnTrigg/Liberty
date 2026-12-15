using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public sealed record IniWindowSetup(IniFileReader Reader) : IWindowSetup;
