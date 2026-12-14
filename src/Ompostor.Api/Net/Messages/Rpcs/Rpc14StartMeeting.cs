using Ompostor.Api.Games;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Net.Messages.Rpcs
{
    public static class Rpc14StartMeeting
    {
        public static void Serialize(IMessageWriter writer, byte targetId)
        {
            writer.Write(targetId);
        }

        public static void Deserialize(IMessageReader reader, out byte targetId)
        {
            targetId = reader.ReadByte();
        }

        /// <summary>
        ///     2018.11.14 sends the meeting target as a packed netId instead of a playerId.
        /// </summary>
        public static void DeserializeLegacy(IMessageReader reader, IGame game, out byte targetId)
        {
            var control = reader.ReadNetObject<IInnerPlayerControl>(game);
            targetId = control?.PlayerId ?? byte.MaxValue;
        }
    }
}
