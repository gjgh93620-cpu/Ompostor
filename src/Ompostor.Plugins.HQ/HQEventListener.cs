using System;
using System.Linq;
using System.Threading.Tasks;
using Ompostor.Api.Events;
using Ompostor.Api.Events.Player;
using Ompostor.Api.Innersloth;
using Ompostor.Api.Net;

namespace Ompostor.Plugins.HQ
{
    public class HQEventListener : IEventListener
    {
        private readonly BanStore _bans;
        private readonly AuditLog _audit;

        public HQEventListener(BanStore bans, AuditLog audit)
        {
            _bans = bans;
            _audit = audit;
        }

        [EventListener(EventPriority.Monitor)]
        public void OnGameCreated(IGameCreatedEvent e)
        {
            _audit.Log("游戏", "创建", "系统", $"房间 {e.Game.Code.Code} 已创建。");
        }

        [EventListener(EventPriority.Monitor)]
        public void OnGameStarting(IGameStartingEvent e)
        {
            _audit.Log("游戏", "准备开始", "系统", $"房间 {e.Game.Code.Code} 正在开始（{e.Game.PlayerCount} 名玩家）。");
        }

        [EventListener(EventPriority.Monitor)]
        public void OnGameStarted(IGameStartedEvent e)
        {
            _audit.Log("游戏", "开始", "系统", $"房间 {e.Game.Code.Code} 已开始。");
        }

        [EventListener(EventPriority.Monitor)]
        public void OnGameEnded(IGameEndedEvent e)
        {
            _audit.Log("游戏", "结束", "系统", $"房间 {e.Game.Code.Code} 已结束（{e.GameOverReason}）。");
        }

        [EventListener(EventPriority.Monitor)]
        public void OnGameDestroyed(IGameDestroyedEvent e)
        {
            _audit.Log("游戏", "销毁", "系统", $"房间 {e.Game.Code.Code} 已销毁。");
        }

        [EventListener(EventPriority.Monitor)]
        public async ValueTask OnPlayerSpawned(IPlayerSpawnedEvent e)
        {
            var player = e.ClientPlayer;
            var ip = player.Client.Connection?.EndPoint.Address.ToString() ?? string.Empty;
            var name = e.PlayerControl.PlayerInfo?.PlayerName ?? player.Client.Name;
            _audit.Log("玩家", "进入", name, $"{name} 进入房间 {e.Game.Code.Code}，IP：{ip}。");

            var ban = _bans.Get(ip);
            if (ban != null)
            {
                _audit.Log("安全", "拦截加入", "系统", $"{name}（{ip}）已被封禁：{ban.Reason}");
                await player.Client.DisconnectAsync(DisconnectReason.Custom, ban.Reason);
            }
        }

        [EventListener(EventPriority.Monitor)]
        public void OnPlayerDestroyed(IPlayerDestroyedEvent e)
        {
            var name = e.PlayerControl.PlayerInfo?.PlayerName ?? e.ClientPlayer.Client.Name;
            _audit.Log("玩家", "离开", name, $"{name} 离开房间 {e.Game.Code.Code}。");
        }
    }
}
