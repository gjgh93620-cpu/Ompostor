using System.Collections.Generic;
using System.Threading.Tasks;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.C2S;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Api.Reactor;
using Ompostor.Hazel;
using Ompostor.Server.Config;
using Ompostor.Server.Net.Hazel;
using Ompostor.Server.Net.Manager;
using Serilog;

namespace Ompostor.Server.Net.Redirector
{
    internal class ClientRedirector : ClientBase
    {
        private static readonly ILogger Logger = Log.ForContext<ClientRedirector>();

        private readonly ClientManager _clientManager;
        private readonly INodeProvider _nodeProvider;
        private readonly INodeLocator _nodeLocator;

        public ClientRedirector(
            string name,
            int gameVersion,
            HazelConnection connection,
            ISet<Mod> mods,
            ClientManager clientManager,
            INodeProvider nodeProvider,
            INodeLocator nodeLocator)
            : base(name, gameVersion, connection, mods)
        {
            _clientManager = clientManager;
            _nodeProvider = nodeProvider;
            _nodeLocator = nodeLocator;
        }

        public override async ValueTask HandleMessageAsync(IMessageReader reader, MessageType messageType)
        {
            var flag = reader.Tag;

            Logger.Verbose("Server got {0}.", flag);

            switch (flag)
            {
                case MessageFlags.HostGame:
                {
                    using var packet = MessageWriter.Get(MessageType.Reliable);
                    Message13RedirectS2C.Serialize(packet, false, _nodeProvider.Get());
                    await Connection.SendAsync(packet);
                    break;
                }

                case MessageFlags.JoinGame:
                {
                    // 🚨 传入 GameVersion 以兼容不同版本
                    Message01JoinGameC2S.Deserialize(reader, GameVersion, out var gameCode);

                    using var packet = MessageWriter.Get(MessageType.Reliable);
                    var endpoint = await _nodeLocator.FindAsync(gameCode);
                    if (endpoint == null)
                    {
                        Message01JoinGameS2C.SerializeError(packet, false, DisconnectReason.GameMissing);
                    }
                    else
                    {
                        Message13RedirectS2C.Serialize(packet, false, endpoint);
                    }

                    await Connection.SendAsync(packet);
                    break;
                }

                case MessageFlags.GetGameListV2:
                {
                    // TODO: Implement.
                    using var packet = MessageWriter.Get(MessageType.Reliable);
                    Message01JoinGameS2C.SerializeError(packet, false, DisconnectReason.Custom, DisconnectMessages.NotImplemented);
                    await Connection.SendAsync(packet);
                    break;
                }

                default:
                {
                    Logger.Warning("Received unsupported message flag on the redirector ({0}).", flag);
                    break;
                }
            }
        }

        public override ValueTask HandleDisconnectAsync(string reason)
        {
            _clientManager.Remove(this);
            return default;
        }
    }
}