using Ompostor.Api.Games;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Api.Net.Messages.Rpcs
{
    public static class Rpc12MurderPlayer
    {
        public static void Serialize(IMessageWriter writer, IInnerPlayerControl target)
        {
            writer.Write(target);
        }

        public static void Deserialize(IMessageReader reader, IGame game, out IInnerPlayerControl? target)
        {
            target = reader.ReadNetObject<IInnerPlayerControl>(game);
        }
    }
}
