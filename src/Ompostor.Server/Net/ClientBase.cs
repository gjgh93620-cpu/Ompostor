using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ompostor.Api;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Api.Reactor;
using Ompostor.Hazel;
using Ompostor.Server.Net.State;

namespace Ompostor.Server.Net
{
    internal abstract class ClientBase : IClient
    {
        protected ClientBase(string name, int gameVersion, IHazelConnection connection, ISet<Mod> mods)
        {
            Name = name;
            GameVersion = gameVersion;
            Connection = connection;
            Mods = mods;
            Items = new ConcurrentDictionary<object, object>();

            ModIdMap = new Dictionary<int, string>();

            var i = -1;

            foreach (var mod in mods.OrderBy(x => x.Id))
            {
                if (mod.Side == PluginSide.Both)
                {
                    ModIdMap[i--] = mod.Id;
                }
            }
        }

        public int Id { get; set; }

        public string Name { get; }

        public int GameVersion { get; }

        public bool IsLegacy2018 => GameVersion == Ompostor.Api.Innersloth.GameVersion.Legacy2018;

        public bool IsLegacy201896 => GameVersion == Ompostor.Api.Innersloth.GameVersion.Legacy201896;

        public ISet<Mod> Mods { get; }

        public Dictionary<int, string> ModIdMap { get; }

        public IHazelConnection Connection { get; }

        public IDictionary<object, object> Items { get; }

        public ClientPlayer? Player { get; set; }

        IClientPlayer? IClient.Player => Player;

        public virtual ValueTask<bool> ReportCheatAsync(CheatContext context, string message)
        {
            return new ValueTask<bool>(false);
        }

        public abstract ValueTask HandleMessageAsync(IMessageReader message, MessageType messageType);

        public abstract ValueTask HandleDisconnectAsync(string reason);

        public async ValueTask DisconnectAsync(DisconnectReason reason, string? message = null)
        {
            if (!Connection.IsConnected)
            {
                return;
            }

            // The 2018 client only recognises a small subset of disconnect reasons and has no
            // custom-message popup. Map the rest so it doesn't show "IncorrectGame".
            if (IsLegacy2018)
            {
                reason = NormalizeLegacyReason(reason);
                message = null;
            }
            else if (IsLegacy201896)
            {
                reason = NormalizeLegacy201896Reason(reason);
                message = null;
            }

            using var packet = MessageWriter.Get(MessageType.Reliable);
            Message01JoinGameS2C.SerializeError(packet, false, reason, message);

            await Connection.SendAsync(packet);

            // Need this to show the correct message, otherwise it shows a generic disconnect message.
            await Task.Delay(TimeSpan.FromMilliseconds(250));

            await Connection.DisconnectAsync(message ?? reason.ToString());
        }

        private static DisconnectReason NormalizeLegacy201896Reason(DisconnectReason reason)
        {
            // 2018.9.6 only recognises Error(0), GameFull(1), GameStarted(2),
            // GameNotFound(3) and IncorrectVersion(4).
            return reason switch
            {
                DisconnectReason.GameFull => DisconnectReason.GameFull,
                DisconnectReason.GameStarted => DisconnectReason.GameStarted,
                DisconnectReason.GameMissing => DisconnectReason.GameMissing,
                DisconnectReason.IncorrectGame => DisconnectReason.GameMissing,
                DisconnectReason.IncorrectVersion => (DisconnectReason)4, // 9.6 calls this GameNotFound/IncorrectVersion
                _ => DisconnectReason.Error,
            };
        }

        private static DisconnectReason NormalizeLegacyReason(DisconnectReason reason)
        {
            return reason switch
            {
                DisconnectReason.ExitGame => DisconnectReason.ExitGame,
                DisconnectReason.GameFull => DisconnectReason.GameFull,
                DisconnectReason.GameStarted => DisconnectReason.GameStarted,
                DisconnectReason.GameMissing => DisconnectReason.GameMissing,
                DisconnectReason.IncorrectVersion => DisconnectReason.IncorrectVersion,
                DisconnectReason.Banned => DisconnectReason.Banned,
                DisconnectReason.Kicked => DisconnectReason.Kicked,
                DisconnectReason.Error => DisconnectReason.Error,

                // Not present in the 2018 client's recognised list.
                DisconnectReason.Custom => DisconnectReason.Kicked,
                DisconnectReason.Hacking => DisconnectReason.Kicked,
                DisconnectReason.ServerFull => DisconnectReason.GameFull,
                DisconnectReason.IncorrectGame => DisconnectReason.GameMissing,
                DisconnectReason.Destroy => DisconnectReason.Error,
                DisconnectReason.ServerRequest => DisconnectReason.Error,
                DisconnectReason.NewConnection => DisconnectReason.Error,
                _ => DisconnectReason.Error,
            };
        }
    }
}
