using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace FishMMO.UnitTests.Database
{
	/// <summary>
	/// The servers' database context declares its sets getter-only. EF Core assigns every DbSet property that has a setter each
	/// time a context is constructed (DbSetInitializer), which under IL2CPP runs an interpreted expression per set; with the
	/// context's ~80 sets that was most of what a scene server allocated, since every database call builds a context.
	/// </summary>
	/// <remarks>Found by name so this assembly needs no Entity Framework reference.</remarks>
	[TestFixture]
	public class DbContextSetShapeTests
	{
		private const string ContextType = "FishMMO.Database.Npgsql.NpgsqlDbContext, FishMMO-DB";

		private static PropertyInfo[] DbSets(Type context) => context
			.GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition().Name == "DbSet`1")
			.ToArray();

		[Test]
		public void TheContext_DeclaresItsSetsGetterOnly()
		{
			Type context = Type.GetType(ContextType, throwOnError: true);
			PropertyInfo[] sets = DbSets(context);
			Assert.That(sets.Length, Is.GreaterThan(50), "the context's sets were not found; the check would pass on nothing");
			string[] settable = sets.Where(p => p.SetMethod != null).Select(p => p.Name).ToArray();
			Assert.That(settable, Is.Empty,
				"settable DbSet properties are filled on every context construction; declare them `=> Set<T>();`");
		}
	}
}
