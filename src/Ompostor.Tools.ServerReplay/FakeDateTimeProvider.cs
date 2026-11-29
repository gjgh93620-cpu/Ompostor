using System;
using Ompostor.Api;

namespace Ompostor.Tools.ServerReplay
{
    public class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset UtcNow { get; set; }
    }
}
