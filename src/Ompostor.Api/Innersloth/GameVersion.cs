namespace Ompostor.Api.Innersloth
{
    public class GameVersion
    {
        /// <summary>
        ///     The broadcast version hardcoded by the 2018.11.14 client.
        /// </summary>
        /// <remarks>
        ///     This value does not follow <see cref="GetVersion" />. The 2018 client sends it in
        ///     <c>Constants.GetBroadcastVersion()</c> and in its <c>GameOptionsData</c> payload.
        /// </remarks>
        public const int Legacy2018 = 36947700;

        /// <summary>
        ///     The broadcast version hardcoded by the earlier 2018.9.6 client.
        /// </summary>
        public const int Legacy201896 = 36943350;

        public static int GetVersion(int year, int month, int day, int rev = 0)
        {
            return (year * 25000) + (month * 1800) + (day * 50) + rev;
        }

        public static bool IsLegacy2018(int version)
        {
            return version == Legacy2018;
        }

        public static bool IsLegacy201896(int version)
        {
            return version == Legacy201896;
        }

        public static bool IsAnyLegacy2018(int version)
        {
            return version == Legacy2018 || version == Legacy201896;
        }
    }
}
