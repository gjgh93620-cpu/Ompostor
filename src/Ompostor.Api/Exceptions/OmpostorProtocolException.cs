using System;
using System.Runtime.Serialization;

namespace Ompostor.Api
{
    public class OmpostorProtocolException : OmpostorException
    {
        public OmpostorProtocolException()
        {
        }

        public OmpostorProtocolException(string? message) : base(message)
        {
        }

        public OmpostorProtocolException(string? message, Exception? innerException) : base(message, innerException)
        {
        }

        protected OmpostorProtocolException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
    }
}
