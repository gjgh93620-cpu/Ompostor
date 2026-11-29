using Ompostor.Server.Net.Inner.Objects;
using Ompostor.Server.Net.Inner.Objects.Components;

namespace Ompostor.Server.Net.State
{
    internal partial class GameNet
    {
        public InnerLobbyBehaviour? LobbyBehaviour { get; internal set; }

        public InnerGameData? GameData { get; internal set; }

        public InnerVoteBanSystem? VoteBan { get; internal set; }

        public InnerShipStatus? ShipStatus { get; internal set; }
    }
}
