using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
// 改名为 Ompostor
using Ompostor.Api;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner.Objects;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.Rpcs;
using Ompostor.Server.Net.Inner.Objects.Components;
using Ompostor.Server.Net.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.Inner.Objects
{
    internal partial class InnerGameData : InnerNetObject, IInnerGameData
    {
        private readonly ILogger<InnerGameData> _logger;
        private readonly Game _game;
        private readonly ConcurrentDictionary<byte, InnerPlayerInfo> _allPlayers;
        private readonly List<byte> _playerOrder = new List<byte>();

        public InnerGameData(ILogger<InnerGameData> logger, Game game, IServiceProvider serviceProvider)
        {
            _logger = logger;
            _game = game;
            _allPlayers = new ConcurrentDictionary<byte, InnerPlayerInfo>();

            Components.Add(this);
            Components.Add(ActivatorUtilities.CreateInstance<InnerVoteBanSystem>(serviceProvider));
        }

        public int PlayerCount => _allPlayers.Count;

        public IReadOnlyDictionary<byte, InnerPlayerInfo> Players => _allPlayers;

        /// <summary>
        ///     Gets the player order used by the host's GameData list. The 2018 meeting vote
        ///     states are positional, so this order matters.
        /// </summary>
        public IReadOnlyList<byte> PlayerOrder => _playerOrder;

        public bool GameStarted { get; private set; }

        public InnerPlayerInfo? GetPlayerById(byte id)
        {
            if (id == byte.MaxValue)
            {
                return null;
            }

            return _allPlayers.TryGetValue(id, out var player) ? player : null;
        }

        public override ValueTask<bool> SerializeAsync(IMessageWriter writer, bool initialState)
        {
            throw new NotImplementedException();
        }

        public override async ValueTask DeserializeAsync(IClientPlayer sender, IClientPlayer? target, IMessageReader reader, bool initialState)
        {
            if (!await ValidateHost(CheatContext.Deserialize, sender))
            {
                return;
            }

            if (sender.Client.IsLegacy2018)
            {
                DeserializeLegacy(reader, initialState);
                return;
            }

            if (initialState)
            {
                var num = reader.ReadPackedInt32();

                for (var i = 0; i < num; i++)
                {
                    var playerId = reader.ReadByte();
                    var playerInfo = new InnerPlayerInfo(playerId);

                    playerInfo.Deserialize(reader);

                    if (!_allPlayers.TryAdd(playerInfo.PlayerId, playerInfo))
                    {
                        // 改成 OmpostorException
                        throw new OmpostorException("Failed to add player to InnerGameData.");
                    }
                }
            }
            else
            {
                throw new NotImplementedException("This shouldn't happen, according to Among Us disassembly.");
            }
        }

        private void DeserializeLegacy(IMessageReader reader, bool initialState)
        {
            if (initialState)
            {
                // Telemetry GUID. The 2018 client writes it as a length-prefixed byte array.
                reader.ReadBytesAndSize();
            }

            GameStarted = reader.ReadBoolean();

            var count = reader.ReadByte();
            var order = new List<byte>(count);

            for (var i = 0; i < count; i++)
            {
                var playerId = reader.ReadByte();
                order.Add(playerId);

                if (!_allPlayers.TryGetValue(playerId, out var playerInfo))
                {
                    playerInfo = new InnerPlayerInfo(playerId);
                    _allPlayers[playerId] = playerInfo;
                }

                playerInfo.DeserializeLegacy(reader);
            }

            _playerOrder.Clear();
            _playerOrder.AddRange(order);

            if (!initialState)
            {
                // The 2018 host re-sends the whole list; players that were removed in the
                // lobby are no longer present.
                var seen = new HashSet<byte>(order);
                foreach (var id in _allPlayers.Keys.ToList())
                {
                    if (!seen.Contains(id))
                    {
                        _allPlayers.TryRemove(id, out _);
                    }
                }
            }
        }

        public override async ValueTask<bool> HandleRpcAsync(ClientPlayer sender, ClientPlayer? target, RpcCalls call, IMessageReader reader)
        {
            if (!await ValidateHost(call, sender))
            {
                return false;
            }

            switch (call)
            {
                case RpcCalls.SetTasks:
                {
                    Rpc29SetTasks.Deserialize(reader, out var playerId, out var taskTypeIds);
                    SetTasks(playerId, taskTypeIds);
                    break;
                }

                case RpcCalls.UpdateGameData:
                {
                    while (reader.Position < reader.Length)
                    {
                        using var message = reader.ReadMessage();
                        var player = GetPlayerById(message.Tag);
                        if (player != null)
                        {
                            player.Deserialize(message);
                        }
                        else
                        {
                            var playerInfo = new InnerPlayerInfo(message.Tag);

                            // 🚨 顺手修复原版Bug：这里应该读 message 而不是 reader
                            playerInfo.Deserialize(message);

                            if (!_allPlayers.TryAdd(playerInfo.PlayerId, playerInfo))
                            {
                                // 改成 OmpostorException
                                throw new OmpostorException("Failed to add player to InnerGameData.");
                            }
                        }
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

        internal InnerPlayerInfo? AddPlayer(InnerPlayerControl control)
        {
            var playerId = control.PlayerId;
            var playerInfo = new InnerPlayerInfo(control.PlayerId);

            if (_allPlayers.TryAdd(playerId, playerInfo))
            {
                return playerInfo;
            }

            return null;
        }

        private void SetTasks(byte playerId, ReadOnlyMemory<byte> taskTypeIds)
        {
            var player = GetPlayerById(playerId);
            if (player == null)
            {
                _logger.LogTrace("Could not set tasks for playerId {0}.", playerId);
                return;
            }

            if (player.Disconnected)
            {
                return;
            }

            player.Tasks = new List<TaskInfo>(taskTypeIds.Length);

            var index = 0;
            foreach (var taskId in taskTypeIds.ToArray())
            {
                player.Tasks.Add(new TaskInfo
                {
                    // The 2018 client stores the task index in TaskInfo.Id, not the task type.
                    Id = _game.IsLegacy2018 ? (uint)index : taskId,
                });

                index++;
            }
        }
    }
}