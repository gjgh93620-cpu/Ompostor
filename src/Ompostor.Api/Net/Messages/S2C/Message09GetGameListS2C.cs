using System;
using System.Collections.Generic;
using Ompostor.Api.Games;

namespace Ompostor.Api.Net.Messages.S2C
{
    /// <summary>
    ///     Game list response used by the 2018.11.14 client (message tag 9).
    /// </summary>
    /// <remarks>
    ///     The 2018 client reads:
    ///     packed count, then per game: int code, packed playerCount, packed age, string hostName.
    /// </remarks>
    public static class Message09GetGameListS2C
    {
        public static void Serialize(IMessageWriter writer, IEnumerable<IGame> games)
        {
            var gameList = new List<IGame>(games);

            writer.StartMessage(MessageFlags.GetGameList);
            writer.WritePacked(gameList.Count);

            foreach (var game in gameList)
            {
                writer.Write((int)game.Code);
                writer.WritePacked(game.PlayerCount);
                writer.WritePacked(0); // Age. The 2018 client only displays it.
                writer.Write(game.DisplayName ?? game.Host?.Client.Name ?? string.Empty);
            }

            writer.EndMessage();
        }

        public static void Deserialize(IMessageReader reader)
        {
            throw new NotImplementedException();
        }
    }
}
