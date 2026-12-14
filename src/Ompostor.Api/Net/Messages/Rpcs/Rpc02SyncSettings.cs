using System.IO;
using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Net.Messages.Rpcs
{
    public static class Rpc02SyncSettings
    {
        public static void Serialize(IMessageWriter writer, GameOptionsData gameOptionsData)
        {
            gameOptionsData.Serialize(writer);
        }

        public static void Deserialize(IMessageReader reader, GameOptionsData gameOptionsData)
        {
            gameOptionsData.Deserialize(reader.ReadBytesAndSize());
        }

        public static void SerializeLegacy(IMessageWriter writer, GameOptionsData gameOptionsData)
        {
            using var memory = new MemoryStream();
            using var binaryWriter = new BinaryWriter(memory);
            gameOptionsData.SerializeLegacy(binaryWriter);
            binaryWriter.Flush();
            writer.WriteBytesAndSize(memory.ToArray());
        }

        public static void DeserializeLegacy(IMessageReader reader, GameOptionsData gameOptionsData)
        {
            gameOptionsData.DeserializeLegacy(reader.ReadBytesAndSize());
        }
    }
}
