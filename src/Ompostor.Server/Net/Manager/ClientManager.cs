using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Api.Reactor;
using Ompostor.Hazel;
using Ompostor.Server.Config;
using Ompostor.Server.Net.Factories;
using Ompostor.Server.Utils;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.Manager
{
    internal partial class ClientManager
    {
        private static readonly HashSet<int> SupportedVersions = new HashSet<int>
        {
            // Among Us 2018.11.14 (Android). This is a distinct protocol generation, not a
            // formula-derived version.
            GameVersion.Legacy2018,
            GameVersion.Legacy201896,

            GameVersion.GetVersion(2020, 08, 31),
            GameVersion.GetVersion(2020, 8, 31),
            GameVersion.GetVersion(2020, 09, 07),
            GameVersion.GetVersion(2020, 10, 08),
            GameVersion.GetVersion(2020, 11, 17),
            GameVersion.GetVersion(2020, 12, 09),
            GameVersion.GetVersion(2020, 12, 19),
            GameVersion.GetVersion(2021, 2, 21),
            GameVersion.GetVersion(2021, 3, 5), // 2021.3.5
        };

        private static readonly string ServerBrand = $"Ompostor {DotnetUtils.GetVersion()}";

        private readonly ILogger<ClientManager> _logger;
        private readonly ConcurrentDictionary<int, ClientBase> _clients;
        private readonly IClientFactory _clientFactory;
        private int _idLast;

        public ClientManager(ILogger<ClientManager> logger, IClientFactory clientFactory)
        {
            _logger = logger;
            _clientFactory = clientFactory;
            _clients = new ConcurrentDictionary<int, ClientBase>();
        }

        public IEnumerable<ClientBase> Clients => _clients.Values;

        public int NextId()
        {
            var clientId = Interlocked.Increment(ref _idLast);

            if (clientId < 1)
            {
                // Super rare but reset the _idLast because of overflow.
                _idLast = 0;

                // And get a new id.
                clientId = Interlocked.Increment(ref _idLast);
            }

            return clientId;
        }

        public async ValueTask RegisterConnectionAsync(IHazelConnection connection, string name, int clientVersion, ISet<Mod>? mods)
        {
            if (!SupportedVersions.Contains(clientVersion))
            {
                using var packet = MessageWriter.Get(MessageType.Reliable);
                Message01JoinGameS2C.SerializeError(packet, false, DisconnectReason.IncorrectVersion);
                await connection.SendAsync(packet);
                return;
            }

            var isLegacy = GameVersion.IsAnyLegacy2018(clientVersion);

            if (name.Length > 10)
            {
                using var packet = MessageWriter.Get(MessageType.Reliable);
                Message01JoinGameS2C.SerializeError(
                    packet,
                    false,
                    isLegacy ? DisconnectReason.Error : DisconnectReason.Custom,
                    isLegacy ? null : DisconnectMessages.UsernameLength);
                await connection.SendAsync(packet);
                return;
            }

            // The 2018 client only checks for a non-space name, so don't apply the
            // modern character whitelist to it.
            if (string.IsNullOrWhiteSpace(name) || (!isLegacy && !name.All(TextBox.IsCharAllowed)))
            {
                using var packet = MessageWriter.Get(MessageType.Reliable);
                Message01JoinGameS2C.SerializeError(
                    packet,
                    false,
                    isLegacy ? DisconnectReason.Error : DisconnectReason.Custom,
                    isLegacy ? null : DisconnectMessages.UsernameIllegalCharacters);
                await connection.SendAsync(packet);
                return;
            }

            var client = _clientFactory.Create(connection, name, clientVersion, mods ?? new HashSet<Mod>(0));
            var id = NextId();

            client.Id = id;
            _logger.LogTrace("Client connected.");
            _clients.TryAdd(id, client);

            // The 2018 client has no modded handshake and logs an unknown tag for it.
            if (!client.IsLegacy2018)
            {
                using var writer = MessageWriter.Get(MessageType.Reliable);
                ModdedHandshakeS2C.Serialize(writer, ServerBrand);
                await connection.SendAsync(writer);
            }
        }

        public void Remove(IClient client)
        {
            _logger.LogTrace("Client disconnected.");
            _clients.TryRemove(client.Id, out _);
        }

        public bool Validate(IClient client)
        {
            return client.Id != 0
                   && _clients.TryGetValue(client.Id, out var registeredClient)
                   && ReferenceEquals(client, registeredClient);
        }
    }
}
