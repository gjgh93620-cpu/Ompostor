using Ompostor.Api.Events;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;

namespace Ompostor.Server.Events
{
    public class GameEndedEvent : IGameEndedEvent
    {
        public GameEndedEvent(IGame game, GameOverReason gameOverReason)
        {
            Game = game;
            GameOverReason = gameOverReason;
        }

        public IGame Game { get; }

        public GameOverReason GameOverReason { get; }
    }
}
