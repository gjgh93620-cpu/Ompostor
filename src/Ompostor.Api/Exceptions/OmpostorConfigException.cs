using System;
using System.Runtime.Serialization;

namespace Ompostor.Api
{
    public class OmpostorConfigException : OmpostorException
    {
        public OmpostorConfigException()
        {
        }

        public OmpostorConfigException(string? message) : base(message)
        {
        }

        public OmpostorConfigException(string? message, Exception? innerException) : base(message, innerException)
        {
        }

        protected OmpostorConfigException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
    }
}
