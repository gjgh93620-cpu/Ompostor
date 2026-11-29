using Ompostor.Api.Events.Player;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Server.Events.Player
{
    public class PlayerVentEvent : IPlayerVentEvent
    {
        public PlayerVentEvent(IGame game, IClientPlayer sender, IInnerPlayerControl innerPlayerPhysics, VentLocation ventId, bool ventEnter)
        {
            Game = game;
            ClientPlayer = sender;
            PlayerControl = innerPlayerPhysics;
            VentId = ventId;
            VentEnter = ventEnter;
        }

        public IGame Game { get; }

        public IClientPlayer ClientPlayer { get; }

        public IInnerPlayerControl PlayerControl { get; }

        public VentLocation VentId { get; }

        public bool VentEnter { get; }
    }
}
