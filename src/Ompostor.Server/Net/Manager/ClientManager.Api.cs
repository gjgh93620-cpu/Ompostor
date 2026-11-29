using System.Collections.Generic;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Manager;

namespace Ompostor.Server.Net.Manager
{
    internal partial class ClientManager : IClientManager
    {
        IEnumerable<IClient> IClientManager.Clients => _clients.Values;
    }
}
