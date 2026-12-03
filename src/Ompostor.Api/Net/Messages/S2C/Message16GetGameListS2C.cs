using System;
using System.Collections.Generic;
using System.Linq;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net.Messages;

namespace Ompostor.Api.Net.Messages.S2C
{
    public class Message16GetGameListS2C
    {
        public static void Serialize(IMessageWriter writer, int clientVersion, IEnumerable<IGame> games)
        {
            writer.StartMessage(MessageFlags.GetGameListV2);

            var gameList = games.ToList();

            // 🚨 核心修复：如果是 3.5 之前的旧版（如 11.17），才需要这三个地图统计！
            if (clientVersion < GameVersion.GetVersion(2021, 3, 5))
            {
                var skeldCount = gameList.Count(x => x.Options.Map == MapTypes.Skeld);
                var miraCount = gameList.Count(x => x.Options.Map == MapTypes.MiraHQ);
                var polusCount = gameList.Count(x => x.Options.Map == MapTypes.Polus);

                writer.StartMessage(1);
                writer.Write(skeldCount);
                writer.Write(miraCount);
                writer.Write(polusCount);
                writer.EndMessage();
            }

            // Listing
            writer.StartMessage(0);

            foreach (var game in gameList)
            {
                writer.StartMessage(0);
                writer.Write(game.PublicIp.Address);
                writer.Write((ushort)game.PublicIp.Port);
                writer.Write(game.Code);
                writer.Write(game.DisplayName ?? game.Host?.Client.Name ?? string.Empty);
                writer.Write((byte)game.PlayerCount);
                writer.WritePacked(1); // Age
                writer.Write((byte)game.Options.Map);
                writer.Write((byte)game.Options.NumImpostors);
                writer.Write((byte)game.Options.MaxPlayers);
                writer.EndMessage();
            }

            writer.EndMessage();
            writer.EndMessage();
        }

        public static void Deserialize(IMessageReader reader)
        {
            throw new NotImplementedException();
        }
    }
}