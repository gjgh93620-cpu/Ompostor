using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Ompostor.Plugins.HQ
{
    public class BanStore
    {
        private readonly object _lock = new();
        private readonly string _path;
        private readonly Dictionary<string, BanRecord> _bans = new(StringComparer.OrdinalIgnoreCase);

        public BanStore(HQConfig config)
        {
            _path = Path.Combine(config.DataDirectory, "bans.json");
            Directory.CreateDirectory(config.DataDirectory);
            Load();
        }

        public IReadOnlyList<BanRecord> All
        {
            get
            {
                lock (_lock)
                {
                    return _bans.Values.OrderByDescending(x => x.Time).ToArray();
                }
            }
        }

        public bool Contains(string ip) => !string.IsNullOrWhiteSpace(ip) && _bans.ContainsKey(ip);

        public BanRecord? Get(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
            {
                return null;
            }

            lock (_lock)
            {
                return _bans.TryGetValue(ip, out var ban) ? ban : null;
            }
        }

        public BanRecord Add(string ip, IEnumerable<string> names, IEnumerable<string> witnesses, string reason)
        {
            var record = new BanRecord
            {
                IpAddress = ip,
                Time = DateTimeOffset.UtcNow,
                PlayerNames = names.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray(),
                Witnesses = witnesses.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray(),
                Reason = string.IsNullOrWhiteSpace(reason) ? "No reason provided" : reason,
            };

            lock (_lock)
            {
                _bans[ip] = record;
                SaveLocked();
            }

            return record;
        }

        public bool Remove(string ip)
        {
            lock (_lock)
            {
                if (!_bans.Remove(ip))
                {
                    return false;
                }

                SaveLocked();
                return true;
            }
        }

        public int Clear()
        {
            lock (_lock)
            {
                var count = _bans.Count;
                _bans.Clear();
                SaveLocked();
                return count;
            }
        }

        public string ToCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine("IP Addr,Date,Witnesses,Names,Reason");
            foreach (var ban in All)
            {
                sb.Append(Csv(ban.IpAddress)).Append(',');
                sb.Append(ban.Time.ToString("s")).Append(',');
                sb.Append(Csv(string.Join(";", ban.Witnesses))).Append(',');
                sb.Append(Csv(string.Join(";", ban.PlayerNames))).Append(',');
                sb.AppendLine(Csv(ban.Reason));
            }

            return sb.ToString();
        }

        private static string Csv(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private void Load()
        {
            if (!File.Exists(_path))
            {
                return;
            }

            try
            {
                var list = JsonSerializer.Deserialize<List<BanRecord>>(File.ReadAllText(_path)) ?? new List<BanRecord>();
                foreach (var ban in list)
                {
                    if (!string.IsNullOrWhiteSpace(ban.IpAddress))
                    {
                        _bans[ban.IpAddress] = ban;
                    }
                }
            }
            catch
            {
                // A corrupt ban file should not prevent the plugin from starting.
            }
        }

        private void SaveLocked()
        {
            var json = JsonSerializer.Serialize(_bans.Values.OrderByDescending(x => x.Time).ToList(),
                new JsonSerializerOptions { WriteIndented = true });
            var temp = _path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _path, true);
        }
    }
}
