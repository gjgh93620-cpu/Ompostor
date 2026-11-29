using System.Collections.Generic;
using System.Threading.Tasks;
using Ompostor.Api.Innersloth;

namespace Ompostor.Api.Games.Managers
{
    public interface IGameManager
    {
        IEnumerable<IGame> Games { get; }

        IGame? Find(GameCode code);

        ValueTask<IGame> CreateAsync(GameOptionsData options);
    }
}
