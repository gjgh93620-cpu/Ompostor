using System.Collections.Generic;
using Ompostor.Api.Net;
using Ompostor.Api.Reactor;

namespace Ompostor.Server.Net.Factories
{
    internal interface IClientFactory
    {
        ClientBase Create(IHazelConnection connection, string name, int clientVersion, ISet<Mod> mods);
    }
}
