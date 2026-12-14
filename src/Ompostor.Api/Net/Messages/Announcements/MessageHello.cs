using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Net.Messages.Announcements
{
    public class MessageHello
    {
        public static void Deserialize(IMessageReader reader, out int announcementVersion, out int id, out Language language)
        {
            reader.ReadByte(); // SendOption header, probably added by accident
            announcementVersion = reader.ReadPackedInt32();
            id = reader.ReadPackedInt32();

            // Version 1 (2018.11.14) has no language field.
            language = reader.Position < reader.Length
                ? (Language)reader.ReadPackedInt32()
                : Language.English;
        }
    }
}
