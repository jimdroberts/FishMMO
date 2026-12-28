using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FishMMO.Shared.Structures;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>Every part's faces look the way they are seen from, near and far.</summary>
	public class StructureFaceTests
	{
		private const float Allowed = 0.02f;

		/// <summary>Dug into the ground: seen from above only, and the earth stands behind their walls.</summary>
		private static readonly string[] Dug = { "Saw Pit", "Shaft Collar" };

		[Test]
		public void NoPartIsBuiltInsideOut()
		{
			var wrong = new List<string>();
			Parallel.ForEach(BuiltinPieces.All.Where(piece => !Dug.Any(piece.Name.StartsWith)), piece =>
			{
				for (int level = 0; level < 3; level++)
				{
					float share = InsideOut.Share(piece.Make(level));
					if (share < Allowed) continue;
					lock (wrong) wrong.Add($"{piece.Name}, level {level}: {share:P0} of it is seen from behind");
				}
			});
			wrong.Sort();
			Assert.That(wrong, Is.Empty);
		}

		[TestCase("Envelope Plain")]
		[TestCase("Gull Standing")]
		public void APartTurnedInsideOutIsFound(string name)
		{
			PieceModel model = BuiltinPieces.All.First(piece => piece.Name == name).Make(0);
			foreach (MeshPart part in model.Parts.Values)
			{
				for (int i = 0; i < part.Triangles.Count; i += 3) (part.Triangles[i], part.Triangles[i + 1]) = (part.Triangles[i + 1], part.Triangles[i]);
			}
			Assert.That(InsideOut.Share(model), Is.GreaterThan(Allowed));
		}
	}
}
