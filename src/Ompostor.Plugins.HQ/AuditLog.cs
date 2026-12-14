using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Ompostor.Plugins.HQ
{
    public class AuditLog
    {
        private readonly object _lock = new();
        private readonly string _directory;

        public AuditLog(HQConfig config)
        {
            _directory = Path.Combine(config.DataDirectory, "logs");
            Directory.CreateDirectory(_directory);
        }

        public void Log(string category, string action, string user, string details)
        {
            try
            {
                lock (_lock)
                {
                    var now = DateTimeOffset.Now;
                    var path = Path.Combine(_directory, $"audit-{now:yyyy-MM-dd}.csv");
                    var newFile = !File.Exists(path);
                    var sb = new StringBuilder();
                    if (newFile)
                    {
                        sb.AppendLine("Time,Category,Action,User,Details");
                    }

                    sb.Append(Csv(now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',');
                    sb.Append(Csv(category)).Append(',');
                    sb.Append(Csv(action)).Append(',');
                    sb.Append(Csv(user)).Append(',');
                    sb.AppendLine(Csv(details));
                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
                // Logging must never break an admin action.
            }
        }

        public IReadOnlyList<LogFile> List()
        {
            if (!Directory.Exists(_directory))
            {
                return Array.Empty<LogFile>();
            }

            return Directory.GetFiles(_directory, "audit-*.csv")
                .Select(path => new LogFile(Path.GetFileName(path), new FileInfo(path).Length, File.GetLastWriteTimeUtc(path)))
                .OrderByDescending(x => x.Modified)
                .ToArray();
        }

        public long TotalBytes => List().Sum(x => x.Size);

        public string? Read(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name || !name.EndsWith(".csv"))
            {
                return null;
            }

            var path = Path.Combine(_directory, name);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        private static string Csv(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public record LogFile(string Name, long Size, DateTime Modified);
    }
}
