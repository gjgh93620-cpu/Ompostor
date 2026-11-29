using System.Collections.Generic;
using Ompostor.Api.Net.Inner.Objects;

namespace Ompostor.Server.Net.Inner.Objects
{
    internal partial class InnerPlayerInfo : IInnerPlayerInfo
    {
        IEnumerable<ITaskInfo> IInnerPlayerInfo.Tasks => Tasks;
    }
}
