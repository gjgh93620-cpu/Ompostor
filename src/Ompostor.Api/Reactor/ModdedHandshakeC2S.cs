using System.Collections.Generic;
using Ompostor.Api.Net.Messages;

namespace Ompostor.Api.Reactor
{
    public static class ModdedHandshakeC2S
    {
        public static void Deserialize(IMessageReader reader, out int clientVersion, out string name, out ISet<Mod>? mods)
        {
            clientVersion = reader.ReadInt32();

            // 2018.9.6 sends only the version; the name arrives in its PlayerControl spawn.
            if (reader.Length > reader.Position)
            {
                name = reader.ReadString();
            }
            else
            {
                name = "Player";
            }

            if (reader.Length > reader.Position)
            {
                ModList.Deserialize(reader, out mods);
            }
            else
            {
                mods = null;
            }
        }
    }
}
