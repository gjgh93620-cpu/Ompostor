using System;
using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Net.Messages.C2S
{
    public static class Message00HostGameC2S
    {
        public static void Serialize(IMessageWriter writer, GameOptionsData gameOptionsData)
        {
            writer.StartMessage(MessageFlags.HostGame);
            gameOptionsData.Serialize(writer);
            writer.EndMessage();
        }

        /// <summary>
        ///     Deserialize a packet.
        /// </summary>
        /// <param name="reader"><see cref="IMessageReader" /> with <see cref="IMessageReader.Tag" /> 0.</param>
        /// <param name="clientVersion">The version of the client sending this packet.</param>
        /// <param name="chatType">The chat type selected in the client of the player.</param>
        /// <returns>Deserialized <see cref="GameOptionsData" />.</returns>
        public static GameOptionsData Deserialize(IMessageReader reader, int clientVersion, out ChatType chatType)
        {
            // The 2018.11.14 client sends an empty HostGame message. Options are synced later
            // through PlayerControl.SyncSettings.
            if (clientVersion == GameVersion.Legacy2018 || clientVersion == GameVersion.Legacy201896)
            {
                chatType = 0;
                return GameOptionsData.CreateLegacyDefault();
            }

            var gameOptionsData = GameOptionsData.DeserializeCreate(reader);
            
            // 默认旧版没有 ChatType，给个默认值
            chatType = 0; 

            // 🚨 只有 2021.3.5 及以上的版本才包含 ChatType
            if (clientVersion >= GameVersion.GetVersion(2021, 3, 5) && reader.Position < reader.Length)
            {
                chatType = (ChatType)reader.ReadByte();
            }

            return gameOptionsData;
        }
    }
}