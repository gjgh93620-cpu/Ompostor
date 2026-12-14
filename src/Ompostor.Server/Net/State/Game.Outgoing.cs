using System.Linq;
using System.Threading.Tasks;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Hazel;
using Ompostor.Server.Net.Inner;
using Ompostor.Server.Net.Legacy;

namespace Ompostor.Server.Net.State
{
    internal partial class Game
    {
        public async ValueTask SendToAllAsync(IMessageWriter writer, LimboStates states = LimboStates.NotLimbo)
        {
            foreach (var connection in GetConnections(x => x.Limbo.HasFlag(states)))
            {
                await connection.SendAsync(writer);
            }
        }

        public async ValueTask SendToAllExceptAsync(IMessageWriter writer, int senderId, LimboStates states = LimboStates.NotLimbo)
        {
            foreach (var connection in GetConnections(x =>
                x.Limbo.HasFlag(states) &&
                x.Client.Id != senderId))
            {
                await connection.SendAsync(writer);
            }
        }

        public async ValueTask SendToAsync(IMessageWriter writer, int id)
        {
            if (TryGetPlayer(id, out var player))
            {
                await player.Client.Connection.SendAsync(writer);
            }
        }

        internal IMessageWriter StartRpc(uint targetNetId, RpcCalls callId, int targetClientId = -1, MessageType type = MessageType.Reliable)
        {
            var writer = MessageWriter.Get(type);

            if (targetClientId < 0)
            {
                writer.StartMessage(MessageFlags.GameData);
                writer.Write(Code);
            }
            else
            {
                writer.StartMessage(MessageFlags.GameDataTo);
                writer.Write(Code);
                writer.WritePacked(targetClientId);
            }

            writer.StartMessage(GameDataTag.RpcFlag);
            writer.WritePacked(targetNetId);

            if (IsLegacy201896)
            {
                // 9.6 has a completely different per-object RPC numbering (e.g. call 6
                // is CheckColor, not SetName), so never send it a server-originated RPC.
                writer.Write(byte.MaxValue);
            }
            else if (IsLegacy2018)
            {
                var target = FindObjectByNetId<InnerNetObject>(targetNetId);
                if (target != null && LegacyRpcTranslator.TryGetLegacyId(target, callId, out var legacyId))
                {
                    writer.Write(legacyId);
                }
                else
                {
                    // The 2018 client has no equivalent; 0xFF is its "unknown" custom RPC and
                    // is ignored by vanilla clients.
                    writer.Write(byte.MaxValue);
                }
            }
            else
            {
                writer.Write((byte)callId);
            }

            return writer;
        }

        internal ValueTask FinishRpcAsync(IMessageWriter writer, int? targetClientId = null)
        {
            writer.EndMessage();
            writer.EndMessage();

            return targetClientId.HasValue
                ? SendToAsync(writer, targetClientId.Value)
                : SendToAllAsync(writer);
        }

        private void WriteRemovePlayerMessage(IMessageWriter message, bool clear, int playerId, DisconnectReason reason)
        {
            Message04RemovePlayerS2C.Serialize(message, clear, Code, playerId, HostId, reason);
        }

        private void WriteJoinedGameMessage(IMessageWriter message, bool clear, IClientPlayer player)
        {
            var playerIds = _players
                .Where(x => x.Value != player)
                .Select(x => x.Key)
                .ToArray();

            Message07JoinedGameS2C.Serialize(message, clear, Code, player.Client.Id, HostId, playerIds);
        }

        private void WriteAlterGameMessage(IMessageWriter message, bool clear, bool isPublic)
        {
            Message10AlterGameS2C.Serialize(message, clear, Code, isPublic);
        }

        private void WriteKickPlayerMessage(IMessageWriter message, bool clear, int playerId, bool isBan)
        {
            Message11KickPlayerS2C.Serialize(message, clear, Code, playerId, isBan);
        }

        private void WriteWaitForHostMessage(IMessageWriter message, bool clear, IClientPlayer player)
        {
            Message12WaitForHostS2C.Serialize(message, clear, Code, player.Client.Id);
        }
    }
}
