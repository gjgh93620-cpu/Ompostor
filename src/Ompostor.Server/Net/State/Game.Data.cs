using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ompostor.Api;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net.Inner;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Api.Unity;
using Ompostor.Hazel;
using Ompostor.Server.Events.Meeting;
using Ompostor.Server.Events.Player;
using Ompostor.Server.Net.Inner;
using Ompostor.Server.Net.Inner.Objects;
using Ompostor.Server.Net.Inner.Objects.Components;
using Ompostor.Server.Net.Legacy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.State
{
    internal partial class Game
    {
        /// <summary>
        ///     Used for global object, spawned by the host.
        /// </summary>
        private const int InvalidClient = -2;

        /// <summary>
        ///     Used internally to set the OwnerId to the current ClientId.
        ///     i.e: <code>ownerId = ownerId == -3 ? this.ClientId : ownerId;</code>
        /// </summary>
        private const int CurrentClient = -3;

        private static readonly Type[] SpawnableObjects =
        {
            typeof(InnerShipStatus), // ShipStatus
            typeof(InnerMeetingHud),
            typeof(InnerLobbyBehaviour),
            typeof(InnerGameData),
            typeof(InnerPlayerControl),
            typeof(InnerShipStatus), // HeadQuarters
            typeof(InnerShipStatus), // PlanetMap
            typeof(InnerShipStatus), // AprilShipStatus
        };

        private readonly List<InnerNetObject> _allObjects = new List<InnerNetObject>();

        private readonly Dictionary<uint, InnerNetObject> _allObjectsFast = new Dictionary<uint, InnerNetObject>();

        public T? FindObjectByNetId<T>(uint netId)
            where T : IInnerNetObject
        {
            if (_allObjectsFast.TryGetValue(netId, out var obj))
            {
                return (T)(IInnerNetObject)obj;
            }

            return default;
        }

        public async ValueTask<bool> HandleGameDataAsync(IMessageReader parent, ClientPlayer sender, bool toPlayer)
        {
            // Find target player.
            ClientPlayer? target = null;

            if (toPlayer)
            {
                var targetId = parent.ReadPackedInt32();

                // 🚨 拦截诱饵假玩家
                if (targetId == FakeClientId && !_gamedataFakeReceived && sender.IsHost)
                {
                    _gamedataFakeReceived = true;

                    // Remove the fake client, we received the data.
                    using (var message = MessageWriter.Get(MessageType.Reliable))
                    {
                        Message04RemovePlayerS2C.Serialize(message, false, Code, FakeClientId, HostId, DisconnectReason.ExitGame);
                        await sender.Client.Connection.SendAsync(message);
                    }
                }
                else if (!TryGetPlayer(targetId, out target))
                {
                    _logger.LogWarning("Player {0} tried to send GameData to unknown player {1}.", sender.Client.Id, targetId);
                    return false;
                }

                _logger.LogTrace("Received GameData for target {0}.", targetId);
            }

            // Parse GameData messages.
            while (parent.Position < parent.Length)
            {
                using var reader = parent.ReadMessage();

                // 2018.9.6 is a separate, older protocol generation. The server only
                // needs to track its spawns so it can join/leave cleanly; all RPCs and
                // object data are relayed verbatim to the other 9.6 clients.
                if (sender.Client.IsLegacy201896)
                {
                    if (reader.Tag == GameDataTag.RpcFlag && sender.IsHost)
                    {
                        var legacy96NetId = reader.ReadPackedUInt32();
                        var legacy96Call = reader.ReadByte();

                        // 9.6 starts the match with PlayerControl RPC 1 (StartGame),
                        // not the later outer StartGame message.
                        if (legacy96Call == 1 &&
                            FindObjectByNetId<InnerPlayerControl>(legacy96NetId) != null)
                        {
                            GameState = GameStates.Started;
                            _lobbyTimeoutCts.Cancel();
                        }
                    }

                    if (reader.Tag != GameDataTag.SpawnFlag &&
                        reader.Tag != GameDataTag.DespawnFlag)
                    {
                        continue;
                    }
                }

                switch (reader.Tag)
                {
                    case GameDataTag.DataFlag:
                    {
                        var netId = reader.ReadPackedUInt32();
                        if (_allObjectsFast.TryGetValue(netId, out var obj))
                        {
                            await obj.DeserializeAsync(sender, target, reader, false);
                        }
                        else
                        {
                            // 🚨 过滤掉未注册的 GameData(6) 和 LobbyBehaviour(5) 的警告
                            if (netId != 5 && netId != 6)
                            {
                                if (sender.Client.IsLegacy2018)
                                {
                                    _logger.LogDebug("Received DataFlag for unregistered NetId {0}.", netId);
                                }
                                else
                                {
                                    _logger.LogWarning("Received DataFlag for unregistered NetId {0}.", netId);
                                }
                            }
                        }

                        break;
                    }

                    case GameDataTag.RpcFlag:
                    {
                        var netId = reader.ReadPackedUInt32();
                        if (_allObjectsFast.TryGetValue(netId, out var obj))
                        {
                            // 🚨 核心修改：先读取原始字节
                            var rawRpcCall = reader.ReadByte();
                            RpcCalls rpcCall;

                            if (sender.Client.IsLegacy2018)
                            {
                                // 2018 uses per-component ids. Translate before validation/dispatch.
                                rpcCall = LegacyRpcTranslator.Translate(obj, rawRpcCall);

                                // TimesImpostor / SetReady / ExitAllVents / GameData.CompleteTask
                                // have no server state but must still be relayed to other legacy clients.
                                if (rpcCall == RpcCalls.LegacyNoOp)
                                {
                                    break;
                                }
                            }
                            else
                            {
                                rpcCall = (RpcCalls)rawRpcCall;

                                // 🚨 如果是旧版（如 2020.11.17）的自定义 RPC (50)，强行将其映射为新版的 CustomRpc (51)
                                if (rawRpcCall == 50 && (byte)RpcCalls.CustomRpc == 51)
                                {
                                    rpcCall = RpcCalls.CustomRpc;
                                }
                            }

                            if (!await obj.HandleRpcAsync(sender, target, rpcCall, reader))
                            {
                                return false;
                            }
                        }
                        else if (sender.Client.IsLegacy2018)
                        {
                            // 2018 sends SetReady/TimesImpostor/CheckName before its
                            // PlayerControl spawn has been parsed; this is expected.
                            _logger.LogDebug("Received RpcFlag for unregistered NetId {0}.", netId);
                        }
                        else
                        {
                            _logger.LogWarning("Received RpcFlag for unregistered NetId {0}.", netId);
                        }

                        break;
                    }

                    case GameDataTag.SpawnFlag:
                    {
                        // Only the host is allowed to despawn objects.
                        if (!sender.IsHost)
                        {
                            if (await sender.Client.ReportCheatAsync(new CheatContext(nameof(GameDataTag.SpawnFlag)), "Tried to send SpawnFlag as non-host."))
                            {
                                return false;
                            }
                        }

                        var objectId = reader.ReadPackedUInt32();
                        if (objectId < SpawnableObjects.Length)
                        {
                            var innerNetObject = (InnerNetObject)ActivatorUtilities.CreateInstance(_serviceProvider, SpawnableObjects[objectId], this);
                            var ownerClientId = reader.ReadPackedInt32();

                            // Prevent fake client from being broadcasted.
                            if (ownerClientId == FakeClientId)
                            {
                                return false;
                            }

                            innerNetObject.SpawnFlags = (SpawnFlags)reader.ReadByte();

                            var components = innerNetObject.GetComponentsInChildren<InnerNetObject>();
                            var componentsCount = reader.ReadPackedInt32();
                            var componentsToRead = componentsCount;

                            if (componentsCount != components.Count)
                            {
                                // 2018.11.14's GameData prefab only has the GameData component,
                                // while the server also models the (later) VoteBanSystem child.
                                // Read the components the old client actually sent.
                                if (sender.Client.IsLegacy2018 || sender.Client.IsLegacy201896)
                                {
                                    componentsToRead = Math.Min(componentsCount, components.Count);
                                    _logger.LogDebug(
                                        "Legacy spawnable {0} has {1} components, server has {2}; reading {3}.",
                                        innerNetObject.GetType().Name,
                                        componentsCount,
                                        components.Count,
                                        componentsToRead);
                                }
                                else
                                {
                                    _logger.LogError(
                                        "Children didn't match for spawnable {0}, name {1} ({2} != {3})",
                                        objectId,
                                        innerNetObject.GetType().Name,
                                        componentsCount,
                                        components.Count);
                                    continue;
                                }
                            }

                            _logger.LogDebug(
                                "Spawning {0} components, SpawnFlags {1}",
                                innerNetObject.GetType().Name,
                                innerNetObject.SpawnFlags);

                            for (var i = 0; i < componentsToRead; i++)
                            {
                                var obj = components[i];

                                obj.NetId = reader.ReadPackedUInt32();
                                obj.OwnerId = ownerClientId;

                                _logger.LogDebug(
                                    "- {0}, NetId {1}, OwnerId {2}",
                                    obj.GetType().Name,
                                    obj.NetId,
                                    obj.OwnerId);

                                if (!AddNetObject(obj))
                                {
                                    _logger.LogTrace("Failed to AddNetObject, it already exists.");

                                    obj.NetId = uint.MaxValue;
                                    break;
                                }

                                using var readerSub = reader.ReadMessage();

                                // 9.6 object formats differ; only PlayerControl needs to be
                                // parsed for the server to associate owner/player/name.
                                if (!(sender.Client.IsLegacy201896 && obj is not InnerPlayerControl) &&
                                    readerSub.Length > 0)
                                {
                                    await obj.DeserializeAsync(sender, target, readerSub, true);
                                }

                                await OnSpawnAsync(obj);
                            }

                            continue;
                        }

                        _logger.LogError("Couldn't find spawnable object {0}.", objectId);
                        break;
                    }

                    // Only the host is allowed to despawn objects.
                    case GameDataTag.DespawnFlag:
                    {
                        var netId = reader.ReadPackedUInt32();
                        if (_allObjectsFast.TryGetValue(netId, out var obj))
                        {
                            if (sender.Client.Id != obj.OwnerId && !sender.IsHost)
                            {
                                _logger.LogWarning(
                                    "Player {0} ({1}) tried to send DespawnFlag for {2} but was denied.",
                                    sender.Client.Name,
                                    sender.Client.Id,
                                    netId);
                                return false;
                            }

                            RemoveNetObject(obj);
                            await OnDestroyAsync(obj);
                            _logger.LogDebug("Destroyed InnerNetObject {0} ({1}), OwnerId {2}", obj.GetType().Name, netId, obj.OwnerId);
                        }
                        else
                        {
                            _logger.LogDebug(
                                "Player {0} ({1}) sent DespawnFlag for unregistered NetId {2}.",
                                sender.Client.Name,
                                sender.Client.Id,
                                netId);
                        }

                        break;
                    }

                    case GameDataTag.SceneChangeFlag:
                    {
                        // Sender is only allowed to change his own scene.
                        var clientId = reader.ReadPackedInt32();
                        if (clientId != sender.Client.Id && clientId != FakeClientId)
                        {
                            _logger.LogWarning(
                                "Player {0} ({1}) tried to send SceneChangeFlag for another player.",
                                sender.Client.Name,
                                sender.Client.Id);
                            return false;
                        }

                        sender.Scene = reader.ReadString();

                        _logger.LogTrace("> Scene {0} to {1}", clientId, sender.Scene);
                        break;
                    }

                    case GameDataTag.ReadyFlag:
                    {
                        var clientId = reader.ReadPackedInt32();
                        _logger.LogTrace("> IsReady {0}", clientId);
                        break;
                    }

                    // 🚨 恢复 2021.3.5 的 ClientInfoFlag (205)
                    case GameDataTag.ClientInfoFlag:
                    {
                        var clientId = reader.ReadPackedInt32();
                        var platform = (RuntimePlatform)reader.ReadPackedInt32();

                        if (clientId != sender.Client.Id)
                        {
                            if (await sender.Client.ReportCheatAsync(new CheatContext(nameof(GameDataTag.ClientInfoFlag)), "Client sent info with wrong client id"))
                            {
                                return false;
                            }
                        }

                        sender.Platform = platform;

                        break;
                    }

                    default:
                    {
                        _logger.LogWarning("Bad GameData tag {0}", reader.Tag);
                        break;
                    }
                }

                if (sender.Client.Player == null)
                {
                    // Disconnect handler was probably invoked, cancel the rest.
                    return false;
                }
            }

            return true;
        }

        private async ValueTask OnSpawnAsync(InnerNetObject netObj)
        {
            switch (netObj)
            {
                case InnerLobbyBehaviour lobby:
                {
                    GameNet.LobbyBehaviour = lobby;
                    break;
                }

                case InnerGameData data:
                {
                    GameNet.GameData = data;
                    break;
                }

                case InnerVoteBanSystem voteBan:
                {
                    GameNet.VoteBan = voteBan;
                    break;
                }

                case InnerShipStatus shipStatus:
                {
                    GameNet.ShipStatus = shipStatus;
                    break;
                }

                case InnerPlayerControl control:
                {
                    // Hook up InnerPlayerControl <-> IClientPlayer.
                    if (!TryGetPlayer(control.OwnerId, out var player))
                    {
                        throw new OmpostorException("Failed to find player that spawned the InnerPlayerControl");
                    }

                    player.Character = control;
                    player.DisableSpawnTimeout();

                    // 🚨 终极兜底：防止假玩家机制失败或延迟导致 GameData 依然为空
                    if (GameNet.GameData == null)
                    {
                        _logger.LogWarning("GameData (NetId 6) was missing during player spawn. Forcing creation to prevent timeout.");
                        var gameData = (InnerGameData)ActivatorUtilities.CreateInstance(_serviceProvider, typeof(InnerGameData), this);
                        gameData.NetId = 6;
                        gameData.OwnerId = -2; 
                        AddNetObject(gameData);
                        GameNet.GameData = gameData;
                    }

                    // Hook up InnerPlayerControl <-> InnerPlayerControl.PlayerInfo.
                    var playerInfo = GameNet.GameData.GetPlayerById(control.PlayerId) ?? GameNet.GameData.AddPlayer(control);

                    if (playerInfo != null)
                    {
                        playerInfo.Controller = control;
                        control.PlayerInfo = playerInfo;
                        control.ApplyLegacyInitialFlags();
                    }

                    await _eventManager.CallAsync(new PlayerSpawnedEvent(this, player, control));

                    break;
                }

                case InnerMeetingHud meetingHud:
                {
                    await _eventManager.CallAsync(new MeetingStartedEvent(this, meetingHud));
                    break;
                }
            }
        }

        private async ValueTask OnDestroyAsync(InnerNetObject netObj)
        {
            switch (netObj)
            {
                case InnerLobbyBehaviour:
                {
                    GameNet.LobbyBehaviour = null;
                    break;
                }

                case InnerGameData:
                {
                    GameNet.GameData = null;
                    break;
                }

                case InnerVoteBanSystem:
                {
                    GameNet.VoteBan = null;
                    break;
                }

                case InnerShipStatus:
                {
                    GameNet.ShipStatus = null;
                    break;
                }

                case InnerPlayerControl control:
                {
                    // Remove InnerPlayerControl <-> IClientPlayer.
                    if (TryGetPlayer(control.OwnerId, out var player))
                    {
                        player.Character = null;
                        await _eventManager.CallAsync(new PlayerDestroyedEvent(this, player, control));
                    }

                    break;
                }
            }
        }

        private bool AddNetObject(InnerNetObject obj)
        {
            if (_allObjectsFast.ContainsKey(obj.NetId))
            {
                return false;
            }

            _allObjects.Add(obj);
            _allObjectsFast.Add(obj.NetId, obj);
            return true;
        }

        private void RemoveNetObject(InnerNetObject obj)
        {
            var index = _allObjects.IndexOf(obj);
            if (index > -1)
            {
                _allObjects.RemoveAt(index);
            }

            _allObjectsFast.Remove(obj.NetId);

            obj.NetId = uint.MaxValue;
        }
    }
}