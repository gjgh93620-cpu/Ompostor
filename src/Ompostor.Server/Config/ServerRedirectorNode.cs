using System.Diagnostics.CodeAnalysis;

namespace Ompostor.Server.Config
{
    public class ServerRedirectorNode
    {
        [AllowNull]
        public string Ip { get; set; }

        [AllowNull]
        public ushort Port { get; set; }
    }
}
