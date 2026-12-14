using System;
using Ompostor.Api.Games;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Net.Messages.Rpcs
{
    public static class Rpc23VotingComplete
    {
        public static void Serialize(IMessageWriter writer, byte[] states, byte playerId, bool tie)
        {
            writer.WriteBytesAndSize(states);
            writer.Write(playerId);
            writer.Write(tie);
        }

        public static void Deserialize(IMessageReader reader, out ReadOnlyMemory<byte> states, out byte playerId, out bool tie)
        {
            states = reader.ReadBytesAndSize();
            playerId = reader.ReadByte();
            tie = reader.ReadBoolean();
        }

        /// <summary>
        ///     2018.11.14 sends the exiled player as a packed netId instead of a playerId.
        /// </summary>
        public static void DeserializeLegacy(IMessageReader reader, IGame game, out ReadOnlyMemory<byte> states, out byte playerId, out bool tie)
        {
            states = reader.ReadBytesAndSize();

            var control = reader.ReadNetObject<IInnerPlayerControl>(game);
            playerId = control?.PlayerId ?? byte.MaxValue;

            tie = reader.ReadBoolean();
        }
    }
}
