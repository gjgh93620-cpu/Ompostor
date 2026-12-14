using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Ompostor.Api.Games.Managers;
using Ompostor.Api.Net.Manager;

namespace Ompostor.Plugins.HQ
{
    public class MetricsService : IDisposable
    {
        private readonly object _lock = new();
        private readonly List<MetricSample> _history = new();
        private readonly IClientManager _clientManager;
        private readonly IGameManager _gameManager;
        private readonly Process _process;
        private readonly DateTime _started = DateTime.UtcNow;
        private readonly Timer _timer;
        private DateTime _lastSample = DateTime.UtcNow;
        private TimeSpan _lastCpu;

        public MetricsService(IClientManager clientManager, IGameManager gameManager)
        {
            _clientManager = clientManager;
            _gameManager = gameManager;
            _process = Process.GetCurrentProcess();
            _lastCpu = _process.TotalProcessorTime;
            _timer = new Timer(_ => Sample(), null, 1000, 1000);
        }

        public IReadOnlyList<MetricSample> History
        {
            get
            {
                lock (_lock)
                {
                    return _history.ToArray();
                }
            }
        }

        public MetricSample Latest
        {
            get
            {
                lock (_lock)
                {
                    return _history.Count == 0 ? BuildSample(0) : _history[^1];
                }
            }
        }

        public int Players => _clientManager.Clients.Count();

        public int Games => _gameManager.Games.Count();

        public string UptimeText
        {
            get
            {
                var uptime = DateTime.UtcNow - _started;
                return uptime.TotalDays >= 1
                    ? $"{(int)uptime.TotalDays}d {uptime.Hours}h"
                    : $"{uptime.Hours}h {uptime.Minutes}m";
            }
        }

        public string Uptime => UptimeText;

        private void Sample()
        {
            try
            {
                var now = DateTime.UtcNow;
                _process.Refresh();
                var cpu = _process.TotalProcessorTime;
                var elapsed = Math.Max(1, (now - _lastSample).TotalMilliseconds);
                var cpuPercent = Math.Clamp((cpu - _lastCpu).TotalMilliseconds / elapsed / Environment.ProcessorCount * 100, 0, 100);
                _lastSample = now;
                _lastCpu = cpu;

                var sample = BuildSample(cpuPercent);
                lock (_lock)
                {
                    _history.Add(sample);
                    while (_history.Count > 240)
                    {
                        _history.RemoveAt(0);
                    }
                }
            }
            catch
            {
            }
        }

        private MetricSample BuildSample(double cpu)
        {
            _process.Refresh();
            return new MetricSample
            {
                Timestamp = DateTimeOffset.UtcNow,
                Players = Players,
                Games = Games,
                Cpu = Math.Round(cpu, 1),
                Memory = _process.WorkingSet64,
                UptimeSeconds = (long)(DateTime.UtcNow - _started).TotalSeconds,
            };
        }

        public void Dispose()
        {
            _timer.Dispose();
            _process.Dispose();
        }
    }

    public class MetricSample
    {
        public DateTimeOffset Timestamp { get; set; }

        public int Players { get; set; }

        public int Games { get; set; }

        public double Cpu { get; set; }

        public long Memory { get; set; }

        public long UptimeSeconds { get; set; }
    }
}
