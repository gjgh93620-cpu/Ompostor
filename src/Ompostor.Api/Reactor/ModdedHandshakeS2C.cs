using Ompostor.Api.Net.Messages;

namespace Ompostor.Api.Reactor
{
    public static class ModdedHandshakeS2C
    {
        public static void Serialize(IMessageWriter writer, string serverBrand)
        {
            writer.StartMessage(byte.MaxValue);
            writer.Write(serverBrand);
            writer.EndMessage();
        }
    }
}
