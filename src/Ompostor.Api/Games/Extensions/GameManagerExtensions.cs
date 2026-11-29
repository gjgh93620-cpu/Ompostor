using System.Linq;
using Ompostor.Api.Games.Managers;
using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Games
{
    public static class GameManagerExtensions
    {
        public static int GetGameCount(this IGameManager manager, MapFlags map)
        {
            return manager.Games.Count(game => map.HasFlag((MapFlags)(1 << (byte)game.Options.Map)));
        }
    }
}
