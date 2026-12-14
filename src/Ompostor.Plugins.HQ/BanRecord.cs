using System;

namespace Ompostor.Plugins.HQ
{
    public class BanRecord
    {
        public string IpAddress { get; set; } = string.Empty;

        public DateTimeOffset Time { get; set; }

        public string[] Witnesses { get; set; } = Array.Empty<string>();

        public string[] PlayerNames { get; set; } = Array.Empty<string>();

        public string Reason { get; set; } = string.Empty;
    }
}
