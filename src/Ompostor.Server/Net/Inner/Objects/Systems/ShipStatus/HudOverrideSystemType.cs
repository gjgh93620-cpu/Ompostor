using System;
using Ompostor.Api.Net.Messages;

namespace Ompostor.Server.Net.Inner.Objects.Systems.ShipStatus
{
    public class HudOverrideSystemType : ISystemType, IActivatable
    {
        public bool IsActive { get; private set; }

        public byte TaskState { get; private set; } = 2;

        public void Serialize(IMessageWriter writer, bool initialState)
        {
            throw new NotImplementedException();
        }

        public void Deserialize(IMessageReader reader, bool initialState)
        {
            IsActive = reader.ReadBoolean();
        }

        /// <summary>
        ///     2018.11.14 stores a TaskState byte where 2 means "not sabotaged".
        /// </summary>
        public void DeserializeLegacy(IMessageReader reader)
        {
            TaskState = reader.ReadByte();
            IsActive = TaskState != 2;
        }
    }
}
