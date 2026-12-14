
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Ompostor.Api.Events.Managers;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;
using Ompostor.Api.Net.Messages;
using Ompostor.Api.Net.Messages.S2C;
using Ompostor.Hazel;
using Ompostor.Server.Events;
using Ompostor.Server.Net.Inner;
using Ompostor.Server.Net.Manager;
using Microsoft.Extensions.Logging;

namespace Ompostor.Server.Net.State
{
    internal partial class Game
    {
        // 假玩家常量
        private const int FakeClientId = int.MaxValue - 1;

        // 大厅等待超时时间
        private static readonly TimeSpan LobbyTimeout = TimeSpan.FromMinutes(10);

        // 大厅超时取消令牌
        private readonly CancellationTokenSource _lobbyTimeoutCts = new();

        private readonly ILogger<Game> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly GameManager _gameManager;
        private readonly ClientManager _clientManager;
        private readonly ConcurrentDictionary<int, ClientPlayer> _players;
        private readonly HashSet<IPAddress> _bannedIps;
        private readonly IEventManager _eventManager;

        // 假玩家初始化状态
        private int _gamedataInitialized;
        private bool _gamedataFakeReceived;

        public Game(
            ILogger<Game> logger,
            IServiceProvider serviceProvider,
            GameManager gameManager,
            IPEndPoint publicIp,
            GameCode code,
            GameOptionsData options,
            ClientManager clientManager,
            IEventManager eventManager,
            bool isLegacy2018,
            bool isLegacy201896)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
            _gameManager = gameManager;
            _players = new ConcurrentDictionary<int, ClientPlayer>();
            _bannedIps = new HashSet<IPAddress>();

            PublicIp = publicIp;
            Code = code;
            HostId = -1;
            GameState = GameStates.NotStarted;
            GameNet = new GameNet();
            Options = options;
            IsLegacy2018 = isLegacy2018;
            IsLegacy201896 = isLegacy201896;

            if (isLegacy2018 || isLegacy201896)
            {
                // Both 2018 clients only support The Skeld, 10 players and 10 colors.
                Options.Version = 0;
                Options.MaxPlayers = 10;
                Options.Map = MapTypes.Skeld;
                Options.Keywords = GameKeywords.English;
            }

            _clientManager = clientManager;
            _eventManager = eventManager;
            Items = new ConcurrentDictionary<object, object>();

            // 房间创建后开始大厅等待计时
            _ = CloseLobbyAfterTimeoutAsync(_lobbyTimeoutCts.Token);
        }

        public IPEndPoint PublicIp { get; }

        public GameCode Code { get; }

        public bool IsPublic { get; private set; }

        /// <inheritdoc />
        public bool IsLegacy2018 { get; }

        /// <inheritdoc />
        public bool IsLegacy201896 { get; }

        public string? DisplayName { get; set; }

        public int HostId { get; private set; }

        public GameStates GameState { get; private set; }

        public GameOptionsData Options { get; }

        public IDictionary<object, object> Items { get; }

        public int PlayerCount => _players.Count;

        public ClientPlayer? Host => _players.GetValueOrDefault(HostId);

        public IEnumerable<IClientPlayer> Players => _players.Select(p => p.Value);

        internal GameNet GameNet { get; }

        public bool TryGetPlayer(int id, [MaybeNullWhen(false)] out ClientPlayer player)
        {
            if (_players.TryGetValue(id, out var result))
            {
                player = result;
                return true;
            }

            player = default;
            return false;
        }

        public IClientPlayer? GetClientPlayer(int clientId)
        {
            return _players.TryGetValue(clientId, out var clientPlayer) ? clientPlayer : null;
        }

        public ValueTask EndAsync()
        {
            // 房间关闭时取消大厅计时
            _lobbyTimeoutCts.Cancel();

            return _gameManager.RemoveAsync(Code);
        }

        /// <summary>
        /// 大厅等待超时自动关闭
        /// </summary>
        private async Task CloseLobbyAfterTimeoutAsync(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(LobbyTimeout, cancellationToken);

                // 只有仍处于等待大厅状态的房间才关闭
                if (GameState == GameStates.NotStarted)
                {
                    _logger.LogWarning(
                        "Game {GameCode} has been waiting in lobby for 10 minutes. Closing.",
                        Code
                    );

                    await EndAsync();
                }
            }
            catch (OperationCanceledException)
            {
                // 游戏开始或房间关闭，正常取消计时
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to close lobby timeout game {GameCode}.",
                    Code
                );
            }
        }

        // 强制开始游戏，供插件直接调用
        public async ValueTask ForceStartGameAsync()
        {
            if (GameState != GameStates.NotStarted)
            {
                return;
            }

            try
            {
                // 1. 将服务器状态改为 Starting
                GameState = GameStates.Starting;

                // 2. 手动构造并发送开始游戏包
                using (var writer = MessageWriter.Get(MessageType.Reliable))
                {
                    writer.StartMessage(MessageFlags.StartGame);
                    writer.Write(Code);
                    writer.EndMessage();
                    await SendToAllAsync(writer);
                }

                // 3. 触发服务器开始逻辑
                await StartedAsync();

                _logger.LogInformation("Game force started via API.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to force start game.");
            }
        }

        internal async ValueTask StartedAsync()
        {
            if (GameState == GameStates.Starting)
            {
                // 游戏开始，取消大厅超时计时
                _lobbyTimeoutCts.Cancel();

                for (var i = 0; i < _players.Values.Count; i++)
                {
                    var player = _players.Values.ElementAt(i);

                    if (player.Character == null)
                    {
                        continue;
                    }

                    var spawnIndex = i % 15;
                    var spawnLocation = MapSpawn.Maps[Options.Map]
                        .GetSpawnLocation(spawnIndex, PlayerCount, true);

                    await player.Character.NetworkTransform.SetPositionAsync(
                        player,
                        spawnLocation,
                        Vector2.Zero
                    );
                }

                GameState = GameStates.Started;

                await _eventManager.CallAsync(new GameStartedEvent(this));
            }
        }

        // 诱饵假玩家逻辑（仅对旧版生效）
        private async ValueTask InitGameDataAsync(ClientPlayer player)
        {
            // 2018.11.14 creates its own GameData when it changes to the OnlineGame scene, so
            // the fake-player workaround used for 2020 clients must not run here.
            if (IsLegacy2018 || IsLegacy201896)
            {
                return;
            }

            if (Interlocked.Exchange(ref _gamedataInitialized, 1) != 0)
            {
                return;
            }

            // 只有旧版房主（< 2021.3.5）才需要骗包
            if (player.Client.GameVersion >= GameVersion.GetVersion(2021, 3, 5))
            {
                return;
            }

            using (var message = MessageWriter.Get(MessageType.Reliable))
            {
                // Spawn a fake player.
                Message01JoinGameS2C.SerializeJoin(
                    message,
                    false,
                    Code,
                    FakeClientId,
                    HostId
                );

                message.StartMessage(MessageFlags.GameData);
                message.Write(Code);
                message.StartMessage(GameDataTag.SceneChangeFlag);
                message.WritePacked(FakeClientId);
                message.Write("OnlineGame");
                message.EndMessage();
                message.EndMessage();

                await player.Client.Connection.SendAsync(message);
            }
        }

        private ValueTask BroadcastJoinMessage(
            IMessageWriter message,
            bool clear,
            ClientPlayer player)
        {
            Message01JoinGameS2C.SerializeJoin(
                message,
                clear,
                Code,
                player.Client.Id,
                HostId
            );

            return SendToAllExceptAsync(message, player.Client.Id);
        }

        private IEnumerable<IHazelConnection> GetConnections(
            Func<IClientPlayer, bool> filter)
        {
            return Players
                .Where(filter)
                .Select(p => p.Client.Connection)!;
        }
    }
}
