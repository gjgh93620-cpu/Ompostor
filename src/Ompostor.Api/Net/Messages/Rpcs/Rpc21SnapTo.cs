using System;
using System.Numerics;

namespace Ompostor.Api.Net.Messages.Rpcs
{
    public static class Rpc21SnapTo
    {
        public static void Serialize(IMessageWriter writer, Vector2 position, ushort minSid)
        {
            writer.Write(position);
            writer.Write(minSid);
        }

        public static void Deserialize(IMessageReader reader, out Vector2 position, out ushort minSid)
        {
            position = reader.ReadVector2();
            minSid = reader.ReadUInt16();
        }

        /// <summary>
        ///     2018.11.14 quantizes X to [-29, 24] and Y to [-22, 10].
        /// </summary>
        public static void DeserializeLegacy(IMessageReader reader, out Vector2 position, out ushort minSid)
        {
            var x = reader.ReadUInt16() / 65535f;
            var y = reader.ReadUInt16() / 65535f;

            position = new Vector2(
                -29f + (53f * x),
                -22f + (32f * y));

            minSid = reader.ReadUInt16();
        }

        public static void SerializeLegacy(IMessageWriter writer, Vector2 position, ushort minSid)
        {
            var x = (ushort)Math.Clamp((position.X + 29f) / 53f * 65535f, 0f, 65535f);
            var y = (ushort)Math.Clamp((position.Y + 22f) / 32f * 65535f, 0f, 65535f);

            writer.Write(x);
            writer.Write(y);
            writer.Write(minSid);
        }
    }
}
