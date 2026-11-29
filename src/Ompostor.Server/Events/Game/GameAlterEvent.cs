using Ompostor.Api.Events;
using Ompostor.Api.Games;

namespace Ompostor.Server.Events
{
    public class GameAlterEvent : IGameAlterEvent
    {
        public GameAlterEvent(IGame game, bool isPublic)
        {
            Game = game;
            IsPublic = isPublic;
        }

        public IGame Game { get; }

        public bool IsPublic { get; }
    }
}
