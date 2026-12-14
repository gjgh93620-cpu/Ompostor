using System;
using System.Collections.Generic;
using Ompostor.Api.Net.Messages;

namespace Ompostor.Server.Net.Inner.Objects.Systems.ShipStatus
{
    public class MedScanSystem : ISystemType
    {
        public MedScanSystem()
        {
            UsersList = new List<byte>();
        }

        public List<byte> UsersList { get; }

        public sbyte CurrentUser { get; private set; } = -1;

        public void Serialize(IMessageWriter writer, bool initialState)
        {
            throw new NotImplementedException();
        }

        public void Deserialize(IMessageReader reader, bool initialState)
        {
            UsersList.Clear();

            var num = reader.ReadPackedInt32();

            for (var i = 0; i < num; i++)
            {
                UsersList.Add(reader.ReadByte());
            }
        }

        /// <summary>
        ///     2018.11.14 only stores the current user as a signed byte.
        /// </summary>
        public void DeserializeLegacy(IMessageReader reader)
        {
            CurrentUser = reader.ReadSByte();

            UsersList.Clear();
            if (CurrentUser >= 0)
            {
                UsersList.Add((byte)CurrentUser);
            }
        }
    }
}
