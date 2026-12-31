using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces.Actions;

namespace FishMMO.Database.Npgsql.Services.Interfaces
{
	/// <summary>
	/// Service interface for a character's tutorial progress. See <see cref="CharacterTutorialData"/>.
	/// </summary>
	public interface ICharacterTutorialService :
		IFetchByKeyAction<long, CharacterTutorialData?>,
		IDeleteByKeyAction<long>
	{
		/// <summary>Writes the progress, replacing what the character had.</summary>
		Task<DatabaseResult> SaveAsync(CharacterTutorialData progress, CancellationToken cancellationToken = default);
	}
}
