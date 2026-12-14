using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Reactor;
using Ompostor.Hazel;
using Ompostor.Hazel.Udp;
using Ompostor.Server.Net.Hazel;
using Ompostor.Server.Net.Manager;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.ObjectPool;

namespace Ompostor.Server.Net
{
    internal class Matchmaker
    {
        private readonly ClientManager _clientManager;
        private readonly ObjectPool<MessageReader> _readerPool;
        private readonly ILogger<Matchmaker> _logger;
        private readonly ILogger<HazelConnection> _connectionLogger;
        private UdpConnectionListener? _connection;

        public Matchmaker(
            ILogger<Matchmaker> logger,
            ClientManager clientManager,
            ObjectPool<MessageReader> readerPool,
            ILogger<HazelConnection> connectionLogger)
        {
            _logger = logger;
            _clientManager = clientManager;
            _readerPool = readerPool;
            _connectionLogger = connectionLogger;
        }

        public async ValueTask StartAsync(IPEndPoint ipEndPoint)
        {
            var mode = ipEndPoint.AddressFamily switch
            {
                AddressFamily.InterNetwork => IPMode.IPv4,
                AddressFamily.InterNetworkV6 => IPMode.IPv6,
                _ => throw new InvalidOperationException(),
            };

            _connection = new UdpConnectionListener(ipEndPoint, _readerPool, mode)
            {
                NewConnection = OnNewConnection,
            };

            await _connection.StartAsync();
        }

        public async ValueTask StopAsync()
        {
            if (_connection != null)
            {
                await _connection.DisposeAsync();
            }
        }

        private async ValueTask OnNewConnection(NewConnectionEventArgs e)
        {
            try
            {
                // Handshake.
                ModdedHandshakeC2S.Deserialize(e.HandshakeData, out var clientVersion, out var name, out var mods);

                if (e.Connection is UdpConnection udpConnection)
                {
                    // The 2018.11.14 client has no Ping opcode; use Hello keepalives for it.
                    udpConnection.UseLegacyKeepAlive = GameVersion.IsAnyLegacy2018(clientVersion);
                }

                var connection = new HazelConnection(e.Connection, _connectionLogger);

                // Register client
                await _clientManager.RegisterConnectionAsync(connection, name, clientVersion, mods);
            }
            catch (Exception ex)
            {
                // Random internet scanners and truncated packets often send a Hello
                // with an invalid handshake. Don't let them produce error-level logs.
                _logger.LogDebug("Rejected invalid handshake from {EndPoint}", e.Connection.EndPoint);

                try
                {
                    await e.Connection.Disconnect("Invalid handshake");
                }
                catch
                {
                }
            }
        }
    }
}
