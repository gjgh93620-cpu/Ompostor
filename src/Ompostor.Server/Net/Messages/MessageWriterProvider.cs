using Ompostor.Api.Net.Messages;
using Ompostor.Hazel;

namespace Ompostor.Server.Net.Messages
{
    public class MessageWriterProvider : IMessageWriterProvider
    {
        public IMessageWriter Get(MessageType sendOption = MessageType.Unreliable)
        {
            return MessageWriter.Get(sendOption);
        }
    }
}
