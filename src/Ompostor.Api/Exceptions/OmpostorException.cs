using System;
using System.Runtime.Serialization;

namespace Ompostor.Api
{
    public class OmpostorException : Exception
    {
        public OmpostorException()
        {
        }

        public OmpostorException(string? message) : base(message)
        {
        }

        public OmpostorException(string? message, Exception? innerException) : base(message, innerException)
        {
        }

        protected OmpostorException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
    }
}
