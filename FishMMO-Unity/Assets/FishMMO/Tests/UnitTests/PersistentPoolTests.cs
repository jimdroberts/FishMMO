using System;
using System.IO;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins for where a pooled network object lives: out of every world scene, whether a spawner
	/// despawned it or nothing did.
	/// </summary>
	/// <remarks>
	/// A pooled instance left in the scene it was despawned in dies with the scene at its unload
	/// while the pool still counts it. <see cref="PersistentPool"/> is the one rule: it is the
	/// installed prefab pool, and it parks every returned instance under its own root, out of every
	/// world scene. These hold every despawn path to it.
	/// </remarks>
	[TestFixture]
	public class PersistentPoolTests
	{
		private const string Scripts = "Assets/FishMMO";

		private static string ReadSource(string relativePath)
		{
			string path = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
			LogAssert.IsTrue(ProjectFiles.Exists(path), $"{relativePath} not found at {path}.");
			return ProjectFiles.ReadAllText(path).Replace("\r\n", "\n");
		}

		private static string MethodBody(string source, string signature, string nextSymbol)
		{
			int start = source.IndexOf(signature, StringComparison.Ordinal);
			LogAssert.IsTrue(start >= 0, $"the source must still declare {signature}");

			int end = source.IndexOf(nextSymbol, start + signature.Length, StringComparison.Ordinal);
			LogAssert.IsTrue(end > start, $"the end of {signature} must be locatable");

			return source.Substring(start, end - start);
		}

		[Test]
		public void NothingToDespawn_IsRefusedQuietly()
		{
			Assert.IsFalse(PersistentPool.Despawn(null, null));
			Assert.DoesNotThrow(() => PersistentPool.StorePooledInstantiated(null));
		}

		[Test]
		public void ACorpseWithNoSpawner_PoolsOutOfTheWorldScene()
		{
			string body = MethodBody(ReadSource($"{Scripts}/Shared/Implementation/Entity/NPC/NPC.cs"),
				"public void ReturnToPool()", "private void NotifyCorpseExpired()");

			LogAssert.IsTrue(body.Contains("PersistentPool.Despawn(NetworkManager, NetworkObject);"),
				"NPC.ReturnToPool's fallback must pool through PersistentPool");
			LogAssert.IsFalse(body.Contains("NetworkObject.Despawn()"),
				"a direct pooled despawn leaves the corpse in its world scene, to die at the unload");
		}

		[Test]
		public void GroundLootWithNoSpawner_PoolsOutOfTheWorldScene()
		{
			string body = MethodBody(ReadSource($"{Scripts}/Shared/Implementation/Entity/Interactable/Interactable.cs"),
				"public void Despawn()", "public override void ResetState(bool asServer)");

			LogAssert.IsTrue(body.Contains("PersistentPool.Despawn(NetworkManager, NetworkObject);"),
				"Interactable.Despawn's fallback must pool through PersistentPool");
			LogAssert.IsFalse(body.Contains("NetworkObject.Despawn()"),
				"a direct pooled despawn leaves the drop in its world scene, to die at the unload");
		}

		[Test]
		public void TheSpawner_PoolsTheSameWay()
		{
			string runtime = ReadSource($"{Scripts}/Modules/NPCs/Server/Spawner/SpawnerRuntime.cs");
			LogAssert.IsTrue(runtime.Contains("PersistentPool.Despawn(NetworkManager, spawnable.NetworkObject);"),
				"the spawner's despawn must use the same rule as the spawner-less ones");
			LogAssert.IsTrue(runtime.Contains("PersistentPool.StorePooledInstantiated(nob);"),
				"an interrupted spawn's rollback must hand its instance back through the same rule");

			string pool = ReadSource($"{Scripts}/Modules/NPCs/Server/Spawner/SpawnerPool.cs");
			LogAssert.IsTrue(pool.Contains("PersistentPool.StorePrefabObjects(prefab, shortfall);"),
				"prewarmed instances must live where every other pooled instance does");
			LogAssert.IsFalse(pool.Contains("DontDestroyOnLoad("),
				"one rule, in one place: SpawnerPool must not grow its own copy back");
		}

		/// <summary>
		/// A pet has no spawner and was pooled in place by every path that sends it away, so a pet
		/// that had been out in a dungeon died with the instance when it unloaded.
		/// </summary>
		[Test]
		public void Pets_PoolOutOfTheWorldScene()
		{
			string pet = MethodBody(ReadSource($"{Scripts}/Modules/Pets/Runtime/Pet/Pet.cs"),
				"public override void Despawn()", "ReturnToPool();");
			LogAssert.IsTrue(pet.Contains("PersistentPool.Despawn(NetworkManager, NetworkObject);"),
				"Pet.Despawn (a pet's own death) must pool through PersistentPool");
			LogAssert.IsFalse(pet.Contains("ServerManager.Despawn("),
				"a direct pooled despawn leaves the pet in its world scene, to die at the unload");

			string system = ReadSource($"{Scripts}/Modules/Pets/Server/Pet/PetSystem.cs");
			LogAssert.IsFalse(system.Contains("NetworkObject.Despawn()"),
				"every PetSystem despawn (dismissal, re-summon, owner despawn) goes through DespawnPet");
			string helper = MethodBody(system, "private void DespawnPet(NetworkSystemObject petObject)", "/// <summary>");
			LogAssert.IsTrue(helper.Contains("PersistentPool.Despawn(ServerManager.CoreManager, petObject);"),
				"and DespawnPet pools through the one rule");
		}

		/// <summary>
		/// A player character is pooled in place the same way, and an instance scene unloads when
		/// its last occupant leaves — every dungeon exit threw a pooled character away and the next
		/// login paid for a fresh instantiate of the whole prefab.
		/// </summary>
		[Test]
		public void PlayerCharacters_PoolOutOfTheWorldScene()
		{
			string saving = ReadSource($"{Scripts}/Server/Implementation/World/SceneServer/Character/CharacterSystem.Saving.cs");
			string combatLogout = ReadSource($"{Scripts}/Server/Implementation/World/SceneServer/Character/CharacterSystem.CombatLogout.cs");

			string despawn = MethodBody(saving, "private void SaveAndDespawnCharacter(", "private CharacterData BuildCharacterData(");
			LogAssert.IsTrue(despawn.Contains("PersistentPool.Despawn(Server.NetworkWrapper.NetworkManager, character.NetworkObject);"),
				"a logout, a transfer and a linger's end pool the character through PersistentPool");

			string evict = MethodBody(saving, "private void EvictLostCharacter(", "#endregion");
			LogAssert.IsTrue(evict.Contains("PersistentPool.Despawn(Server.NetworkWrapper.NetworkManager, character.NetworkObject)"),
				"so does the eviction of a character whose claim was lost");

			string body = MethodBody(combatLogout, "private void DespawnLingeringBody(", "/// <summary>");
			LogAssert.IsTrue(body.Contains("PersistentPool.Despawn(Server.NetworkWrapper.NetworkManager, character.NetworkObject)"),
				"and the despawn of a lingering body");

			LogAssert.IsFalse(saving.Contains("NetworkObject.Despawn()") || combatLogout.Contains("NetworkObject.Despawn()"),
				"no character despawn goes around the rule");
		}

		/// <summary>
		/// The pool parks what it is handed out of every world scene: under its own root, which is
		/// carried across scene loads, and is installed as the prefab pool so every despawn of a
		/// pooled prefab instance comes back through it.
		/// </summary>
		[Test]
		public void ThePool_ParksOutOfEveryWorldScene()
		{
			string source = ReadSource($"{Scripts}/Shared/Implementation/Tools/PersistentPool.cs");

			string install = MethodBody(source, "public static void Install()", "/// <summary>");
			LogAssert.IsTrue(install.Contains("NucleusUnity.PrefabPool = pool;"),
				"the pool must be the installed prefab pool, or despawns bypass it");

			string giveBack = MethodBody(source, "public void Return(GameObject pooledGameObject", "/// <summary>");
			LogAssert.IsTrue(giveBack.Contains("pooledGameObject.transform.SetParent(poolRoot, false);"),
				"a returned instance must be parked under the pool's root");

			string root = MethodBody(source, "private void EnsurePoolRoot()", "}\n\t}");
			LogAssert.IsTrue(root.Contains("Object.DontDestroyOnLoad(poolRootGameObject);"),
				"and that root must outlive every scene unload");
		}
	}
}
