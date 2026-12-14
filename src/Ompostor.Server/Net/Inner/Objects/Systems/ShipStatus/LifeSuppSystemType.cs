using System;
using System.Collections.Generic;
using Ompostor.Api.Net.Messages;

namespace Ompostor.Server.Net.Inner.Objects.Systems.ShipStatus
{
    public class LifeSuppSystemType : ISystemType, IActivatable
    {
        public LifeSuppSystemType()
        {
            Countdown = 10000f;
            CompletedConsoles = new HashSet<int>();
        }

        public float Countdown { get; private set; }

        public HashSet<int> CompletedConsoles { get; }

        public bool IsActive => Countdown < 10000.0;

        public void Serialize(IMessageWriter writer, bool initialState)
        {
            throw new NotImplementedException();
        }

        public void Deserialize(IMessageReader reader, bool initialState)
        {
            Countdown = reader.ReadSingle();

            if (reader.Position >= reader.Length)
            {
                return;
            }

            CompletedConsoles.Clear(); // TODO: Thread safety

            var num = reader.ReadPackedInt32();

            for (var i = 0; i < num; i++)
            {
                CompletedConsoles.Add(reader.ReadPackedInt32());
            }
        }

        /// <summary>
        ///     2018.11.14 only serializes the countdown.
        /// </summary>
        public void DeserializeLegacy(IMessageReader reader)
        {
            Countdown = reader.ReadSingle();
            CompletedConsoles.Clear();
        }
    }
}
