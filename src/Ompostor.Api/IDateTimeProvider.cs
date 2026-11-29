using System;

namespace Ompostor.Api
{
    public interface IDateTimeProvider
    {
        DateTimeOffset UtcNow { get; }
    }
}
