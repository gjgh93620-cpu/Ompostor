namespace Ompostor.Api.Games
{
    public interface IGameCodeFactory
    {
        GameCode Create();

        /// <summary>
        ///     Creates a 4-character code understood by the 2018.11.14 client.
        /// </summary>
        GameCode CreateLegacy();
    }
}
