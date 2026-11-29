using System;
using System.Threading.Tasks;
using Ompostor.Api.Events;

namespace Ompostor.Server.Events.Register
{
    internal interface IRegisteredEventListener
    {
        Type EventType { get; }

        EventPriority Priority { get; }

        ValueTask InvokeAsync(object? eventHandler, object @event, IServiceProvider provider);
    }
}
