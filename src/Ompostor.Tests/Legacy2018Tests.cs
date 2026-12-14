using System.IO;
using Ompostor.Api.Games;
using Ompostor.Api.Innersloth;
using Xunit;

namespace Ompostor.Tests
{
    public class Legacy2018Tests
    {
        [Fact]
        public void BroadcastVersionIsHardcoded()
        {
            Assert.Equal(36947700, GameVersion.Legacy2018);
            Assert.True(GameVersion.IsLegacy2018(36947700));
            Assert.False(GameVersion.IsLegacy2018(GameVersion.GetVersion(2018, 11, 14)));
        }

        [Fact]
        public void LegacyGameCodeIsFourCharacters()
        {
            for (var i = 0; i < 100; i++)
            {
                var code = GameCode.CreateLegacy();

                Assert.Equal(4, code.Code.Length);
                Assert.Equal(code.Value, GameCodeParser.GameNameToInt(code.Code));
                Assert.Equal(code.Code, GameCodeParser.IntToGameName(code.Value));
            }
        }

        [Fact]
        public void LegacyGameOptionsRoundTrip()
        {
            var source = GameOptionsData.CreateLegacyDefault();
            source.PlayerSpeedMod = 1.25f;
            source.CrewLightMod = 0.75f;
            source.ImpostorLightMod = 2f;
            source.KillCooldown = 22.5f;
            source.NumCommonTasks = 2;
            source.NumLongTasks = 3;
            source.NumShortTasks = 4;
            source.NumEmergencyMeetings = 5;
            source.NumImpostors = 2;
            source.KillDistance = KillDistances.Long;
            source.DiscussionTime = 30;
            source.VotingTime = 90;
            source.IsDefaults = false;

            using var memory = new MemoryStream();
            using (var writer = new BinaryWriter(memory, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                source.SerializeLegacy(writer);
            }

            var parsed = new GameOptionsData();
            parsed.DeserializeLegacy(memory.ToArray());

            Assert.Equal(source.PlayerSpeedMod, parsed.PlayerSpeedMod);
            Assert.Equal(source.CrewLightMod, parsed.CrewLightMod);
            Assert.Equal(source.ImpostorLightMod, parsed.ImpostorLightMod);
            Assert.Equal(source.KillCooldown, parsed.KillCooldown);
            Assert.Equal(source.NumCommonTasks, parsed.NumCommonTasks);
            Assert.Equal(source.NumLongTasks, parsed.NumLongTasks);
            Assert.Equal(source.NumShortTasks, parsed.NumShortTasks);
            Assert.Equal(source.NumEmergencyMeetings, parsed.NumEmergencyMeetings);
            Assert.Equal(source.NumImpostors, parsed.NumImpostors);
            Assert.Equal(source.KillDistance, parsed.KillDistance);
            Assert.Equal(source.DiscussionTime, parsed.DiscussionTime);
            Assert.Equal(source.VotingTime, parsed.VotingTime);
            Assert.Equal(source.IsDefaults, parsed.IsDefaults);

            // Fields the 2018 client does not have must stay at the legacy limits.
            Assert.Equal(10, parsed.MaxPlayers);
            Assert.Equal(MapTypes.Skeld, parsed.Map);
            Assert.Equal(GameKeywords.English, parsed.Keywords);
        }

        [Fact]
        public void UnknownLegacyOptionsAreIgnored()
        {
            var parsed = GameOptionsData.CreateLegacyDefault();
            parsed.DeserializeLegacy(new byte[] { 0xFF, 0x00, 0x00, 0x00 });

            Assert.Equal(10, parsed.MaxPlayers);
            Assert.Equal(MapTypes.Skeld, parsed.Map);
        }
    }
}
