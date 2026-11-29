using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Net.Inner.Objects
{
    public interface ITaskInfo
    {
        uint Id { get; }

        TaskTypes Type { get; }

        bool Complete { get; }
    }
}
