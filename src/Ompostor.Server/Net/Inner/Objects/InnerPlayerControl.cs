using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Ompostor.Api;
using Ompostor.Api.Events.Managers;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Innersloth.Customization;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Inner.Objects;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.Rpcs;
using Ompostor.Server.Events.Player;
using Ompostor.Server.Net.Inner.Objects.Components;
using Ompostor.Server.Net.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.Inner.Objects
{
    internal partial class InnerPlayerControl : InnerNetObject
    {
        private static readonly byte ColorsCount = (byte)Enum.GetValues<ColorType>().Length;

        private readonly ILogger<InnerPlayerControl> _logger;

        private bool _legacyInitialImpostor;
        private bool _legacyInitialDead;
        private bool _legacyHasInitial;
        private string? _legacyInitialName;
        private ColorType _legacyInitialColor;
        private HatType _legacyInitialHat;
        private readonly IEventManager _eventManager;
        private readonly Game _game;
        private readonly IDateTimeProvider _dateTimeProvider;

        public InnerPlayerControl(ILogger<InnerPlayerControl> logger, IServiceProvider serviceProvider, IEventManager eventManager, Game game, IDateTimeProvider dateTimeProvider)
        {
            _logger = logger;
            _eventManager = eventManager;
            _game = game;
            _dateTimeProvider = dateTimeProvider;

            Physics = ActivatorUtilities.CreateInstance<InnerPlayerPhysics>(serviceProvider, this, _eventManager, _game);
            NetworkTransform = ActivatorUtilities.CreateInstance<InnerCustomNetworkTransform>(serviceProvider, this, _game);

            Components.Add(this);
            Components.Add(Physics);
            Components.Add(NetworkTransform);

            PlayerId = byte.MaxValue;
        }

        public bool IsNew { get; private set; }

        public byte PlayerId { get; private set; }

        public InnerPlayerPhysics Physics { get; }

        public InnerCustomNetworkTransform NetworkTransform { get; }

        [AllowNull]
        public InnerPlayerInfo PlayerInfo { get; internal set; }

        internal Queue<string> RequestedPlayerName { get; } = new Queue<string>();

        internal Queue<ColorType> RequestedColorId { get; } = new Queue<ColorType>();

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

            if (sender.Client.IsLegacy201896)
            {
                if (initialState)
                {
                    var name = reader.ReadString();
                    var color = (ColorType)reader.ReadByte();

                    IsNew = reader.ReadBoolean();

                    var flags = reader.ReadByte();
                    _legacyInitialImpostor = (flags & 1) != 0;
                    _legacyInitialDead = (flags & 2) != 0;
                    _legacyHasInitial = true;
                    _legacyInitialName = name;
                    _legacyInitialColor = color;
                    _legacyInitialHat = 0;

                    PlayerId = reader.ReadByte();
                    ApplyLegacyInitialFlags();
                }
                else
                {
                    var flags = reader.ReadByte();
                    PlayerId = reader.ReadByte();

                    if (PlayerInfo != null)
                    {
                        PlayerInfo.IsImpostor = (flags & 1) != 0;
                        PlayerInfo.IsDead = (flags & 2) != 0;
                    }
                }

                return;
            }

            if (sender.Client.IsLegacy2018)
            {
                if (initialState)
                {
                    var name = reader.ReadString();
                    var color = (ColorType)reader.ReadByte();
                    var hat = (HatType)reader.ReadPackedUInt32();

                    IsNew = reader.ReadBoolean();

                    var flags = reader.ReadByte();
                    _legacyInitialImpostor = (flags & 1) != 0;
                    _legacyInitialDead = (flags & 2) != 0;

                    _legacyHasInitial = true;
                    _legacyInitialName = name;
                    _legacyInitialColor = color;
                    _legacyInitialHat = hat;

                    PlayerId = reader.ReadByte();

                    ApplyLegacyInitialFlags();
                }
                else
                {
                    var flags = reader.ReadByte();
                    PlayerId = reader.ReadByte();

                    if (PlayerInfo != null)
                    {
                        PlayerInfo.IsImpostor = (flags & 1) != 0;
                        PlayerInfo.IsDead = (flags & 2) != 0;
                    }
                }

                return;
            }

            if (initialState)
            {
                IsNew = reader.ReadBoolean();
            }

            PlayerId = reader.ReadByte();
        }

        /// <summary>
        ///     Applies the flags that were read before the PlayerInfo was linked.
        /// </summary>
        internal void ApplyLegacyInitialFlags()
        {
            if ((!_game.IsLegacy2018 && !_game.IsLegacy201896) || PlayerInfo == null)
            {
                return;
            }

            if (_legacyHasInitial)
            {
                PlayerInfo.PlayerName = _legacyInitialName ?? PlayerInfo.PlayerName;
                PlayerInfo.Color = _legacyInitialColor;
                PlayerInfo.Hat = _legacyInitialHat;
            }

            if (_legacyInitialImpostor)
            {
                PlayerInfo.IsImpostor = true;
            }

            if (_legacyInitialDead)
            {
                PlayerInfo.IsDead = true;
            }
        }

        public override async ValueTask<bool> HandleRpcAsync(ClientPlayer sender, ClientPlayer? target, RpcCalls call, IMessageReader reader)
        {
            switch (call)
            {
                case RpcCalls.PlayAnimation:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc00PlayAnimation.Deserialize(reader, out var task);
                    break;
                case RpcCalls.CompleteTask:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc01CompleteTask.Deserialize(reader, out var taskId);
                    await HandleCompleteTask(sender, taskId);
                    break;
                case RpcCalls.SyncSettings:
                    if (!await ValidateHost(call, sender)) return false;

                    if (sender.Client.IsLegacy2018)
                    {
                        Rpc02SyncSettings.DeserializeLegacy(reader, _game.Options);
                    }
                    else
                    {
                        Rpc02SyncSettings.Deserialize(reader, _game.Options);
                    }

                    break;
                case RpcCalls.SetInfected:
                    if (!await ValidateOwnership(call, sender) || !await ValidateHost(call, sender)) return false;

                    ReadOnlyMemory<byte> infectedIds;
                    if (sender.Client.IsLegacy2018)
                    {
                        Rpc03SetInfected.DeserializeLegacy(reader, _game, out infectedIds);
                    }
                    else
                    {
                        Rpc03SetInfected.Deserialize(reader, out infectedIds);
                    }

                    await HandleSetInfected(infectedIds);
                    break;
                case RpcCalls.CheckName:
                    if (!await ValidateOwnership(call, sender) || !await ValidateCmd(call, sender, target)) return false;
                    Rpc05CheckName.Deserialize(reader, out var name);
                    return await HandleCheckName(sender, name);
                case RpcCalls.SetName:
                    if (!await ValidateHost(call, sender)) return false;
                    Rpc06SetName.Deserialize(reader, out var newName);
                    return await HandleSetName(sender, newName);
                case RpcCalls.CheckColor:
                    if (!await ValidateOwnership(call, sender) || !await ValidateCmd(call, sender, target)) return false;
                    Rpc07CheckColor.Deserialize(reader, out var checkColor);
                    return await HandleCheckColor(sender, checkColor);
                case RpcCalls.SetColor:
                    if (!await ValidateHost(call, sender)) return false;
                    Rpc08SetColor.Deserialize(reader, out var color);
                    return await HandleSetColor(sender, color);
                case RpcCalls.SetHat:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc09SetHat.Deserialize(reader, out var hat);
                    return await HandleSetHat(sender, hat);
                case RpcCalls.SetSkin:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc10SetSkin.Deserialize(reader, out var skin);
                    return await HandleSetSkin(sender, skin);
                case RpcCalls.ReportDeadBody:
                    // The 2018 client can report on a PlayerControl that the server
                    // associates with a different client after a rejoin/host migration.
                    // Reporting is host-authoritative, so don't kick for this.
                    if (!sender.Client.IsLegacy2018 && !await ValidateOwnership(call, sender)) return false;

                    byte targetId;
                    if (sender.Client.IsLegacy2018)
                    {
                        Rpc11ReportDeadBody.DeserializeLegacy(reader, _game, out targetId);
                    }
                    else
                    {
                        Rpc11ReportDeadBody.Deserialize(reader, out targetId);
                    }

                    break;
                case RpcCalls.MurderPlayer:
                    if (!await ValidateOwnership(call, sender) || !await ValidateImpostor(RpcCalls.MurderPlayer, sender, PlayerInfo)) return false;
                    Rpc12MurderPlayer.Deserialize(reader, _game, out var murdered);
                    return await HandleMurderPlayer(sender, murdered);
                case RpcCalls.SendChat:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc13SendChat.Deserialize(reader, out var message);
                    return await HandleSendChat(sender, message);
                case RpcCalls.StartMeeting:
                    if (sender.Client.IsLegacy2018)
                    {
                        // 2018 lets any player report a body or call an emergency meeting, and
                        // its local reporter object can be stale after a rejoin. Never kick the
                        // host (or a client) for this; just relay the meeting trigger.
                        Rpc14StartMeeting.DeserializeLegacy(reader, _game, out var legacyMeetingTargetId);
                        await HandleStartMeeting(legacyMeetingTargetId);
                        break;
                    }

                    if (!await ValidateHost(call, sender)) return false;
                    Rpc14StartMeeting.Deserialize(reader, out var meetingTargetId);
                    await HandleStartMeeting(meetingTargetId);
                    break;
                case RpcCalls.SetScanner:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc15SetScanner.Deserialize(reader, out var on, out var scannerCount);
                    break;
                case RpcCalls.SendChatNote:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc16SendChatNote.Deserialize(reader, out var playerId, out var chatNoteType);
                    break;
                case RpcCalls.SetPet:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc17SetPet.Deserialize(reader, out var pet);
                    return await HandleSetPet(sender, pet);
                case RpcCalls.SetStartCounter:
                    if (!await ValidateOwnership(call, sender)) return false;
                    Rpc18SetStartCounter.Deserialize(reader, out var sequenceId, out var startCounter);
                    return await HandleSetStartCounter(sender, sequenceId, startCounter);
                case RpcCalls.CustomRpc:
                    return await HandleCustomRpc(reader, _game);
                default:
                    return await UnregisteredCall(call, sender);
            }

            return true;
        }

        internal void Die(DeathReason reason)
        {
            if (PlayerInfo == null)
            {
                _logger.LogWarning("Tried to kill player that didn't have a PlayerInfo set, this shouldn't happen");
            }
            else
            {
                PlayerInfo.IsDead = true;
                PlayerInfo.LastDeathReason = reason;
            }
        }

        private async ValueTask HandleCompleteTask(ClientPlayer sender, uint taskId)
        {
            if (PlayerInfo == null) return;
            var task = PlayerInfo.Tasks.ElementAtOrDefault((int)taskId);

            if (task != null)
            {
                task.Complete = true;
                await _eventManager.CallAsync(new PlayerCompletedTaskEvent(_game, sender, this, task));
            }
            else
            {
                _logger.LogWarning($"Client sent {nameof(RpcCalls.CompleteTask)} with a taskIndex that is not in their {nameof(InnerPlayerInfo)}");
            }
        }

        private async ValueTask HandleSetInfected(ReadOnlyMemory<byte> infectedIds)
        {
            for (var i = 0; i < infectedIds.Length; i++)
            {
                var player = _game.GameNet.GameData!.GetPlayerById(infectedIds.Span[i]);
                if (player != null)
                {
                    player.IsImpostor = true;
                }
            }

            if (_game.GameState == GameStates.Starting)
            {
                await _game.StartedAsync();
            }
        }

        private async ValueTask<bool> HandleCheckName(ClientPlayer sender, string name)
        {
            if (!_game.IsLegacy2018 && (string.IsNullOrWhiteSpace(name) || !name.All(TextBox.IsCharAllowed)))
            {
                if (await sender.Client.ReportCheatAsync(RpcCalls.CheckName, "Client sent name containing illegal characters"))
                {
                    return false;
                }
            }

            // 🚨 核心修改：检测到重名，直接断开连接（踢出）
            // 2018.11.14 hosts rename duplicates themselves ("Name 1"), so don't kick there.
            if (!_game.IsLegacy2018 && _game.Players.Any(x => x.Character != null && x.Character != this && x.Character.PlayerInfo != null && x.Character.PlayerInfo.PlayerName == name))
            {
                // 🚨 修复处：将 sender.Name 改为 sender.Client.Name
                _logger.LogWarning($"Player {sender.Client.Name} tried to join with duplicate name: {name}. Kicking.");
                await sender.Client.DisconnectAsync(DisconnectReason.Custom, "该名字已被房间内其他玩家占用，请更换名字后再试！");
                return false;
            }

            RequestedPlayerName.Enqueue(name);
            return true;
        }

        private async ValueTask<bool> HandleSetName(ClientPlayer sender, string name)
        {
            // The 2018 host is authoritative for names (including duplicate renames).
            if (_game.IsLegacy2018)
            {
                if (PlayerInfo != null)
                {
                    PlayerInfo.PlayerName = name;
                }

                return true;
            }

            if (!sender.IsOwner(this))
            {
                if (!RequestedPlayerName.Any())
                {
                    _logger.LogWarning($"Client sent {nameof(RpcCalls.SetName)} for a player that didn't request it");
                    return false;
                }

                var expected = RequestedPlayerName.Dequeue();
                if (name != expected)
                {
                    _logger.LogWarning($"Client sent {nameof(RpcCalls.SetName)} with incorrect name");
                    await SetNameAsync(expected);
                    return false;
                }
            }

            if (PlayerInfo != null)
            {
                PlayerInfo.PlayerName = name;
            }

            return true;
        }

        private async ValueTask<bool> HandleCheckColor(ClientPlayer sender, ColorType color)
        {
            var maxColors = _game.IsLegacy2018 ? (byte)10 : ColorsCount;

            if ((byte)color >= maxColors)
            {
                if (await sender.Client.ReportCheatAsync(RpcCalls.CheckColor, "Client sent invalid color"))
                {
                    return false;
                }
            }

            RequestedColorId.Enqueue(color);
            return true;
        }

        private async ValueTask<bool> HandleSetColor(ClientPlayer sender, ColorType color)
        {
            var maxColors = _game.IsLegacy2018 ? (byte)10 : ColorsCount;

            if ((byte)color >= maxColors)
            {
                _logger.LogWarning($"Client sent {nameof(RpcCalls.SetColor)} with out-of-range color {(byte)color}, ignored");
                return false;
            }

            if (PlayerInfo == null)
            {
                if (await sender.Client.ReportCheatAsync(RpcCalls.SetColor, "PlayerControl doesn't have PlayerInfo"))
                {
                    return false;
                }
                return false;
            }

            // The 2018 host already resolves duplicate colors in its own CheckColor RPC.
            if (_game.IsLegacy2018)
            {
                PlayerInfo.Color = color;
                return true;
            }

            // 🚨 智能轮询逻辑
            var expectedColor = color;
            if (_game.PlayerCount <= ColorsCount)
            {
                while (_game.Players.Any(x => x.Character != null && x.Character != this && x.Character.PlayerInfo != null && x.Character.PlayerInfo.Color == expectedColor))
                {
                    expectedColor = (ColorType)(((byte)expectedColor + 1) % ColorsCount);
                }
            }

            PlayerInfo.Color = expectedColor;

            if (color != expectedColor)
            {
                await SetColorAsync(expectedColor);
                return false; 
            }

            return true;
        }

        private async ValueTask<bool> HandleSetHat(ClientPlayer sender, HatType hat)
        {
            if (_game.GameState == GameStates.Started && await sender.Client.ReportCheatAsync(RpcCalls.SetHat, "Client tried to change hat while not in lobby"))
            {
                return false;
            }

            if (PlayerInfo != null)
            {
                PlayerInfo.Hat = hat;
            }

            return true;
        }

        private async ValueTask<bool> HandleSetSkin(ClientPlayer sender, SkinType skin)
        {
            if (_game.GameState == GameStates.Started && await sender.Client.ReportCheatAsync(RpcCalls.SetSkin, "Client tried to change skin while not in lobby"))
            {
                return false;
            }

            if (PlayerInfo != null)
            {
                PlayerInfo.Skin = skin;
            }

            return true;
        }

        private async ValueTask<bool> HandleSetPet(ClientPlayer sender, PetType pet)
        {
            if (_game.GameState == GameStates.Started && await sender.Client.ReportCheatAsync(RpcCalls.SetPet, "Client tried to change pet while not in lobby"))
            {
                return false;
            }

            if (PlayerInfo != null)
            {
                PlayerInfo.Pet = pet;
            }

            return true;
        }

        private async ValueTask<bool> HandleMurderPlayer(ClientPlayer sender, IInnerPlayerControl? target)
        {
            if (!_game.IsLegacy2018 && !PlayerInfo.CanMurder(_game, _dateTimeProvider))
            {
                if (await sender.Client.ReportCheatAsync(RpcCalls.MurderPlayer, "Client tried to murder too fast"))
                {
                    return false;
                }
            }

            if (target == null || target.PlayerInfo.IsImpostor)
            {
                if (await sender.Client.ReportCheatAsync(RpcCalls.MurderPlayer, "Client tried to murder invalid target"))
                {
                    return false;
                }
            }

            PlayerInfo.LastMurder = _dateTimeProvider.UtcNow;

            if (target != null && !target.PlayerInfo.IsDead)
            {
                ((InnerPlayerControl)target).Die(DeathReason.Kill);
                await _eventManager.CallAsync(new PlayerMurderEvent(_game, sender, this, target));
            }

            return true;
        }

        private async ValueTask<bool> HandleSendChat(ClientPlayer sender, string message)
        {
            var @event = new PlayerChatEvent(_game, sender, this, message);
            await _eventManager.CallAsync(@event);

            return !@event.IsCancelled;
        }

        private async ValueTask HandleStartMeeting(byte targetId)
        {
            var deadPlayer = _game.GameNet.GameData!.GetPlayerById(targetId)?.Controller;
            var owner = _game.GetClientPlayer(this.OwnerId);
            if (owner == null)
            {
                // 2018 can send StartMeeting on a stale PlayerControl after a rejoin.
                // The RPC is still relayed; the event just has no owner to report.
                return;
            }

            await _eventManager.CallAsync(new PlayerStartMeetingEvent(_game, owner, this, deadPlayer));
        }

        private async ValueTask<bool> HandleSetStartCounter(ClientPlayer sender, int sequenceId, sbyte startCounter)
        {
            if (!sender.IsHost && startCounter != -1)
            {
                if (await sender.Client.ReportCheatAsync(RpcCalls.MurderPlayer, "Client tried to set start counter as a non-host"))
                {
                    return false;
                }
            }

            if (startCounter != -1)
            {
                await _eventManager.CallAsync(new PlayerSetStartCounterEvent(_game, sender, this, (byte)startCounter));
            }

            return true;
        }
    }
}