using Ompostor.Api.Net.Inner;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Server.Net.State
{
    /// <inheritdoc />
    internal partial class GameNet : IGameNet
    {
        IInnerLobbyBehaviour? IGameNet.LobbyBehaviour => LobbyBehaviour;

        IInnerGameData? IGameNet.GameData => GameData;

        IInnerVoteBanSystem? IGameNet.VoteBan => VoteBan;

        IInnerShipStatus? IGameNet.ShipStatus => ShipStatus;
    }
}
