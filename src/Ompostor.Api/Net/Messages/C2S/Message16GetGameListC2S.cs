using System;
using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Net.Messages.C2S
{
    public class Message16GetGameListC2S
    {
        public static void Serialize(IMessageWriter writer)
        {
            throw new NotImplementedException();
        }

        public static void Deserialize(IMessageReader reader, int clientVersion, out GameOptionsData options, out ChatType chatType)
        {
            reader.ReadPackedInt32(); // Hardcoded 0.
            options = GameOptionsData.DeserializeCreate(reader);

            chatType = 0; // 默认值
            
            // 🚨 2021.3.5 才新增了 ChatType
            if (clientVersion >= GameVersion.GetVersion(2021, 3, 5) && reader.Position < reader.Length)
            {
                chatType = (ChatType)reader.ReadByte();
            }
        }
    }
}