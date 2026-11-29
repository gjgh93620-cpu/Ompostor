using System;
using System.Runtime.Serialization;
using Ompostor.Api;

namespace Ompostor.Server.Plugins
{
    public class PluginLoaderException : OmpostorException
    {
        public PluginLoaderException()
        {
        }

        public PluginLoaderException(string? message) : base(message)
        {
        }

        public PluginLoaderException(string? message, Exception? innerException) : base(message, innerException)
        {
        }

        protected PluginLoaderException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
    }
}
