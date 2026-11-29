using System.Net;

namespace Ompostor.Server.Net.Redirector
{
    internal interface INodeProvider
    {
        IPEndPoint Get();
    }
}
