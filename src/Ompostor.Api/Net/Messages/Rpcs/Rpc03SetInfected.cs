using System;
using Ompostor.Api.Games;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Net.Messages.Rpcs
{
    public static class Rpc03SetInfected
    {
        public static void Serialize(IMessageWriter writer, byte[] infectedIds)
        {
            writer.WriteBytesAndSize(infectedIds);
        }

        public static void Deserialize(IMessageReader reader, out ReadOnlyMemory<byte> infectedIds)
        {
            infectedIds = reader.ReadBytesAndSize();
        }

        /// <summary>
        ///     2018.11.14 sends a packed count followed by packed netIds, not a playerId array.
        /// </summary>
        public static void DeserializeLegacy(IMessageReader reader, IGame game, out ReadOnlyMemory<byte> infectedIds)
        {
            var count = reader.ReadPackedInt32();
            var ids = new byte[count];

            for (var i = 0; i < count; i++)
            {
                var control = reader.ReadNetObject<IInnerPlayerControl>(game);
                ids[i] = control?.PlayerId ?? byte.MaxValue;
            }

            infectedIds = ids;
        }
    }
}
