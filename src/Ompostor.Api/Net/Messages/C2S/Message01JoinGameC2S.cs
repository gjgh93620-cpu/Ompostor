using System;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Net.Messages.C2S
{
    public static class Message01JoinGameC2S
    {
        public static void Serialize(IMessageWriter writer)
        {
            throw new NotImplementedException();
        }

        public static void Deserialize(IMessageReader reader, int clientVersion, out GameCode gameCode)
        {
            gameCode = reader.ReadInt32();

            // 🚨 2021.3.5 才新增了 1 个字节的 unknown
            if (clientVersion >= GameVersion.GetVersion(2021, 3, 5) && reader.Position < reader.Length)
            {
                reader.ReadByte(); // 读掉那个没用的字节
            }
        }
    }
}