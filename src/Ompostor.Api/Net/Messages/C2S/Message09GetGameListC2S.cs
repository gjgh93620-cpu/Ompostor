using System;

namespace Ompostor.Api.Net.Messages.C2S
{
    /// <summary>
    ///     Game list request used by the 2018.11.14 client (message tag 9).
    /// </summary>
    public static class Message09GetGameListC2S
    {
        public static void Serialize(IMessageWriter writer)
        {
            throw new NotImplementedException();
        }

        public static void Deserialize(IMessageReader reader, out bool includePrivate)
        {
            includePrivate = reader.Position < reader.Length && reader.ReadBoolean();
        }
    }
}
