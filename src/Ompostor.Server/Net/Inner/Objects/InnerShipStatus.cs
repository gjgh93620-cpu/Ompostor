using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ompostor.Api;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner.Objects;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.Rpcs;
using Ompostor.Server.Net.Inner.Objects.Systems;
using Ompostor.Server.Net.Inner.Objects.Systems.ShipStatus;
using Ompostor.Server.Net.State;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.Inner.Objects
{
    internal class InnerShipStatus : InnerNetObject, IInnerShipStatus
    {
        private readonly ILogger<InnerShipStatus> _logger;
        private readonly Game _game;
        private readonly Dictionary<SystemTypes, ISystemType> _systems;

        public InnerShipStatus(ILogger<InnerShipStatus> logger, Game game)
        {
            _logger = logger;
            _game = game;

            _systems = new Dictionary<SystemTypes, ISystemType>
            {
                [SystemTypes.Electrical] = new SwitchSystem(),
                [SystemTypes.MedBay] = new MedScanSystem(),
                [SystemTypes.Reactor] = new ReactorSystemType(),
                [SystemTypes.LifeSupp] = new LifeSuppSystemType(),
                [SystemTypes.Security] = new SecurityCameraSystemType(),
                [SystemTypes.Comms] = new HudOverrideSystemType(),
                [SystemTypes.Doors] = new DoorsSystemType(_game),
            };

            _systems.Add(SystemTypes.Sabotage, new SabotageSystemType(new[]
            {
                (IActivatable)_systems[SystemTypes.Comms], (IActivatable)_systems[SystemTypes.Reactor], (IActivatable)_systems[SystemTypes.LifeSupp], (IActivatable)_systems[SystemTypes.Electrical],
            }));

            Components.Add(this);
        }

        public override ValueTask<bool> SerializeAsync(IMessageWriter writer, bool initialState)
        {
            throw new NotImplementedException();
        }

        public override async ValueTask DeserializeAsync(IClientPlayer sender, IClientPlayer? target, IMessageReader reader, bool initialState)
        {
            if (!await ValidateHost(CheatContext.Deserialize, sender) || !await ValidateBroadcast(CheatContext.Deserialize, sender, target))
            {
                return;
            }

            if (initialState)
            {
                foreach (var systemType in SystemTypeHelpers.AllTypes)
                {
                    if (_game.IsLegacy2018 && systemType == SystemTypes.Sabotage)
                    {
                        continue;
                    }

                    if (_systems.TryGetValue(systemType, out var system))
                    {
                        DeserializeSystem(system, reader, true);
                    }
                }
            }
            else
            {
                var dirtyBits = reader.ReadPackedUInt32();

                foreach (var systemType in SystemTypeHelpers.AllTypes)
                {
                    if (_game.IsLegacy2018 && systemType == SystemTypes.Sabotage)
                    {
                        continue;
                    }

                    if ((dirtyBits & (1u << (int)systemType)) != 0 && _systems.TryGetValue(systemType, out var system))
                    {
                        DeserializeSystem(system, reader, false);
                    }
                }
            }
        }

        private void DeserializeSystem(ISystemType system, IMessageReader reader, bool initialState)
        {
            if (!_game.IsLegacy2018)
            {
                system.Deserialize(reader, initialState);
                return;
            }

            switch (system)
            {
                case MedScanSystem medScan:
                    medScan.DeserializeLegacy(reader);
                    break;
                case ReactorSystemType reactor:
                    reactor.DeserializeLegacy(reader);
                    break;
                case LifeSuppSystemType lifeSupp:
                    lifeSupp.DeserializeLegacy(reader);
                    break;
                case HudOverrideSystemType hudOverride:
                    hudOverride.DeserializeLegacy(reader);
                    break;
                default:
                    system.Deserialize(reader, initialState);
                    break;
            }
        }

        public override async ValueTask<bool> HandleRpcAsync(ClientPlayer sender, ClientPlayer? target, RpcCalls call, IMessageReader reader)
        {
            // CloseDoorsOfType and RepairSystem are broadcast RPCs, so target is normally null.
            if (!await ValidateBroadcast(call, sender, target))
            {
                return false;
            }

            switch (call)
            {
                case RpcCalls.CloseDoorsOfType:
                {
                    if (!await ValidateImpostor(RpcCalls.MurderPlayer, sender, sender.Character!.PlayerInfo))
                    {
                        return false;
                    }

                    Rpc27CloseDoorsOfType.Deserialize(reader, out var systemType);
                    break;
                }

                case RpcCalls.RepairSystem:
                {
                    Rpc28RepairSystem.Deserialize(reader, _game, out var systemType, out var player, out var amount);

                    if (systemType == SystemTypes.Sabotage && !await ValidateImpostor(call, sender, sender.Character!.PlayerInfo))
                    {
                        return false;
                    }

                    break;
                }

                case RpcCalls.CustomRpc:
                    return await HandleCustomRpc(reader, _game);

                default:
                    return await UnregisteredCall(call, sender);
            }

            return true;
        }
    }
}
