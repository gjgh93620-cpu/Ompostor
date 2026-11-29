using System.Collections.Generic;

namespace Ompostor.Api.Net.Manager
{
    public interface IClientManager
    {
        IEnumerable<IClient> Clients { get; }
    }
}
