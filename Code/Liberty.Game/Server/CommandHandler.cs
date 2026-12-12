using System.Collections.Generic;

namespace Liberty.Game.Server;

public delegate void CommandHandler(ChatMessage message, List<string> arguments);
