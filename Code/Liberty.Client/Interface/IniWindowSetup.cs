using Liberty.Client.Common;
using Liberty.Files.Ini;

namespace Liberty.Client.Interface;

public sealed record IniWindowSetup(IniReader Reader) : IWindowSetup;
