using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;

namespace FishMMO.Tutorials
{
	/// <summary>Whether the Black Quarry can be played from its first pillar to its jetty: measured in the built scene.</summary>
	public static class BlackQuarryCheck
	{
		/// <summary>A character's body, the same for every race.</summary>
		private const float BodyRadius = 0.3f, BodyHigh = 1.6f, StepHigh = 0.25f;

		/// <summary>What the last check measured, for whoever reads the log.</summary>
		public static readonly List<string> Measured = new List<string>();

		/// <summary>What is wrong with the scene, one line each; it is opened for the check and left as it was.</summary>
		public static List<string> Problems()
		{
			Measured.Clear();
			var problems = new List<string>();
			if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BlackQuarryBuilder.ScenePath) == null)
			{
				problems.Add($"There is no scene at '{BlackQuarryBuilder.ScenePath}'.");
				return problems;
			}
			Scene scene = SceneManager.GetSceneByPath(BlackQuarryBuilder.ScenePath);
			bool mine = !scene.IsValid() || !scene.isLoaded;
			if (mine)
			{
				bool alone = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
				scene = EditorSceneManager.OpenScene(BlackQuarryBuilder.ScenePath, alone ? OpenSceneMode.Single : OpenSceneMode.Additive);
				mine = !alone;
			}
			try
			{
				using (new HarrowsEndBuilder.Standing(scene)) Look(scene, problems);
				Lists(problems);
			}
			finally
			{
				if (mine) EditorSceneManager.CloseScene(scene, true);
			}
			return problems;
		}

		private static void Look(Scene scene, List<string> problems)
		{
			var stages = HarrowsEndBuilder.Of<TutorialStage>(scene).ToList();
			if (stages.Count != 1 || stages[0].transform.parent != null)
			{
				problems.Add($"{stages.Count} tutorial stages, and one at the root is wanted.");
				return;
			}
			TutorialStage stage = stages[0];
			PhysicsScene physics = scene.GetPhysicsScene();
			int bodies = 0, seen = (1 << 0) | (1 << 7);
			for (int layer = 0; layer < 32; layer++) if (!Physics.GetIgnoreLayerCollision(6, layer)) bodies |= 1 << layer;

			foreach (string id in HarrowsEndCheck.Needed) if (stage.Find(id) == null) problems.Add($"There is no marker {id}.");
			foreach (IGrouping<string, TutorialMarker> same in stage.Markers.GroupBy(m => m.Id)) if (same.Count() > 1) problems.Add($"{same.Count()} markers are called {same.Key}.");
			foreach (TutorialMarker marker in stage.Markers.Concat(stage.Ledges))
			{
				if (marker.Place == null) { problems.Add($"{marker.Id} has no place."); continue; }
				Standable(physics, bodies, marker.Id, marker.Place.position, problems);
			}
			// Whoever is set down at a place on the pillars goes on from the pillar they stand on, never the next one.
			foreach (string id in new[] { TutorialStage.StartMarker, "RunEnd", "AfterShortGaps", "AfterWideGaps" })
			{
				TutorialMarker marker = stage.Find(id);
				if (marker?.Place == null) continue;
				int ledge = stage.LedgeAt(marker.Place.position);
				if (ledge < 0) problems.Add($"{id} lies on no ledge.");
				else if (id == TutorialStage.StartMarker && ledge != 0) problems.Add($"{id} lies on {stage.Ledges[ledge].Id}, not the first ledge.");
				else if (Mathf.Abs(stage.Ledges[ledge].Place.position.y - marker.Place.position.y) > 0.1f) problems.Add($"{id} is taken for {stage.Ledges[ledge].Id}, another pillar.");
			}
			for (int i = 0; i < stage.Ledges.Count; i++)
			{
				TutorialMarker ledge = stage.Ledges[i];
				if (stage.LedgeReached(i - 1, ledge.Place.position) != i) problems.Add($"Standing on {ledge.Id} does not reach it.");
				if (stage.HasFallen(i, ledge.Place.position)) problems.Add($"Standing on {ledge.Id} counts as fallen.");
			}

			Gaps(stage, physics, bodies, problems);
			Falls(stage, physics, bodies, problems);
			Walk(stage, physics, bodies, problems);
			Ends(physics, problems);
			Shores(physics, problems);
			Meshes(problems);
			Paths(stage, problems);

			foreach ((string film, List<Transform> shots) in new[] { ("opening", stage.OpeningShots), ("leaving", stage.LeavingShots) })
			{
				if (shots.Count < 3) problems.Add($"The {film} film has {shots.Count} shots.");
				for (int i = 0; i < shots.Count; i++)
				{
					if (physics.OverlapSphere(shots[i].position, 0.35f, new Collider[1], seen, QueryTriggerInteraction.Ignore) > 0) problems.Add($"Shot {i + 1} of the {film} film stands inside something.");
					if (i > 0 && physics.SphereCast(shots[i - 1].position, 0.3f, (shots[i].position - shots[i - 1].position).normalized, out RaycastHit hit, Vector3.Distance(shots[i].position, shots[i - 1].position), seen, QueryTriggerInteraction.Ignore))
					{
						Measured.Add($"The {film} film passes through {hit.collider.name} at {hit.point} between shots {i} and {i + 1} when it flies straight.");
					}
				}
			}
			if (stage.LeavingVessel == null || stage.LeavingVesselTo == null || stage.LeavingSeat == null) problems.Add("The longship, its way or its seat is missing.");
			else if (stage.LeavingVessel.GetComponentsInChildren<Collider>(true).Any(c => c.enabled)) problems.Add("The longship is solid.");

			CharacterRespawnPosition start = HarrowsEndBuilder.Of<CharacterRespawnPosition>(scene).FirstOrDefault(r => r.name == BlackQuarryPlan.StartName);
			if (start == null) problems.Add($"There is no respawn position {BlackQuarryPlan.StartName}.");
			else if (!TutorialStage.IsAt(stage.Find(TutorialStage.StartMarker), start.transform.position)) problems.Add($"{BlackQuarryPlan.StartName} is not at the start.");
			if (HarrowsEndBuilder.Of<CharacterInitialSpawnPosition>(scene).Any()) problems.Add("It has an initial spawn position, so it could be chosen at creation.");
			if (!HarrowsEndBuilder.Of<SceneBoundary>(scene).Any()) problems.Add("It has no boundary.");
		}

		/// <summary>Ground under the feet, and room for a body over it.</summary>
		private static void Standable(PhysicsScene physics, int bodies, string what, Vector3 at, List<string> problems)
		{
			if (!physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out RaycastHit ground, 2.4f, bodies, QueryTriggerInteraction.Ignore)) { problems.Add($"{what} stands on nothing at {at}."); return; }
			float off = ground.point.y - at.y;
			if (Mathf.Abs(off) > 0.3f) problems.Add($"{what} is {off:0.00} m off the ground ({ground.collider.name}).");
			if (Vector3.Angle(ground.normal, Vector3.up) > 35f) problems.Add($"{what} stands on a slope of {Vector3.Angle(ground.normal, Vector3.up):0} degrees.");
			if (Blocked(physics, bodies, ground.point, out string by)) problems.Add($"{what} has no room for a body: {by}.");
		}

		private static readonly Collider[] touched = new Collider[8];

		private static bool Blocked(PhysicsScene physics, int bodies, Vector3 feet, out string by)
		{
			Vector3 low = feet + Vector3.up * (StepHigh + 0.05f + BodyRadius), high = feet + Vector3.up * (BodyHigh - BodyRadius + 0.05f);
			int count = physics.OverlapCapsule(low, high, BodyRadius, touched, bodies, QueryTriggerInteraction.Ignore);
			by = count > 0 ? touched[0].name + " of " + (touched[0].transform.parent != null ? touched[0].transform.parent.name : "the scene") : null;
			return count > 0;
		}

		// ── The jumps ──

		/// <summary>The bodies of every race that can be played.</summary>
		private static List<(string Race, KCCController Body, CapsuleCollider Capsule)> Bodies()
		{
			var bodies = new List<(string, KCCController, CapsuleCollider)>();
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(RaceTemplate)))
			{
				var race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (race == null || !race.Playable || race.Prefab == null) continue;
				var body = race.Prefab.GetComponentInChildren<KCCController>(true);
				if (body != null) bodies.Add((race.name, body, body.GetComponentInChildren<CapsuleCollider>(true)));
			}
			return bodies;
		}

		private static void Gaps(TutorialStage stage, PhysicsScene physics, int bodies, List<string> problems)
		{
			// Along the way in steps: where there is a pillar within reach under the way, and where there is none.
			var decks = new List<(float From, float To, float FromHigh, float ToHigh)>();
			bool on = false;
			float from = 0f, fromHigh = 0f, last = 0f, west = stage.Ledges[0].Place.position.x - 6f, east = stage.Ledges[stage.Ledges.Count - 1].Place.position.x + 1.5f, about = stage.Ledges[0].Place.position.y;
			for (float x = west; x <= east; x += 0.02f)
			{
				bool deck = physics.Raycast(new Vector3(x, about + 3f, 0f), Vector3.down, out RaycastHit hit, 30f, bodies, QueryTriggerInteraction.Ignore) && hit.point.y > BlackQuarrySite.Ground(x, 0f) + 1.2f && hit.normal.y > 0.9f;
				if (deck && !on) { from = x; fromHigh = hit.point.y; }
				if (!deck && on) decks.Add((from, x - 0.02f, fromHigh, last));
				if (deck) last = hit.point.y;
				on = deck;
			}
			if (on) decks.Add((from, east, fromHigh, last));
			float run = Constants.Character.RunSpeed, sprint = Constants.Character.SprintSpeed;
			var races = Bodies();
			if (races.Count == 0) { problems.Add("No race can be played, so no jump can be measured."); return; }
			foreach ((string race, KCCController legs, CapsuleCollider capsule) in races)
			{
				Measured.Add($"{race}: a flat jump goes {HarrowsEndCheck.JumpMetres(legs, run, 0f):0.00} m at a run ({run} m/s), {HarrowsEndCheck.JumpMetres(legs, sprint, 0f):0.00} m at a sprint ({sprint} m/s); body {(capsule != null ? $"{capsule.radius * 2f:0.00} m wide, {capsule.height:0.00} m high" : "unknown")}.");
				if (capsule != null && (capsule.radius > BodyRadius + 0.01f || capsule.height > BodyHigh + 0.01f)) problems.Add($"{race} is larger than the body the way was measured with.");
			}
			// The one that jumps shortest.
			KCCController body = races.OrderBy(r => HarrowsEndCheck.JumpMetres(r.Body, sprint, 0f)).First().Body;
			var gaps = new List<float>();
			for (int i = 1; i < decks.Count; i++)
			{
				float gap = decks[i].From - decks[i - 1].To, drop = decks[i - 1].ToHigh - decks[i].FromHigh, runs = HarrowsEndCheck.JumpMetres(body, run, drop), sprints = HarrowsEndCheck.JumpMetres(body, sprint, drop);
				gaps.Add(gap);
				Measured.Add($"Gap {i} at {decks[i - 1].To:0.0}: {gap:0.00} m wide, {drop:0.00} m down; a run clears {runs:0.00} m, a sprint {sprints:0.00} m.");
				if (i <= 3 && (gap < 2.3f || gap > 2.7f || runs < gap + 0.7f)) problems.Add($"Gap {i} is {gap:0.00} m and a running jump {runs:0.00} m.");
				if ((i == 4 || i == 5) && (gap < 4.3f || gap > 4.7f || sprints < gap + 0.7f || runs > gap - 0.3f)) problems.Add($"Gap {i} is {gap:0.00} m, a running jump {runs:0.00} m and a sprinting one {sprints:0.00} m.");
			}
			if (gaps.Count < 6) problems.Add($"{gaps.Count} gaps between the pillars.");
		}

		/// <summary>Whoever steps off a pillar comes down on the rock under the lava, low enough to be put back, and cannot walk out of it but to the shore.</summary>
		private static void Falls(TutorialStage stage, PhysicsScene physics, int bodies, List<string> problems)
		{
			float least = float.MaxValue;
			for (int i = 0; i < 6; i++)
			{
				Vector3 top = stage.Ledges[i].Place.position;
				foreach (float side in new[] { -5.2f, 5.2f })
				{
					var over = new Vector3(top.x, top.y, side);
					if (!physics.Raycast(over, Vector3.down, out RaycastHit bed, 30f, bodies, QueryTriggerInteraction.Ignore)) { problems.Add($"Beside {stage.Ledges[i].Id} there is no ground."); continue; }
					least = Mathf.Min(least, top.y - bed.point.y);
					if (!stage.HasFallen(i, bed.point)) problems.Add($"In the lava beside {stage.Ledges[i].Id} nobody counts as fallen.");
				}
			}
			for (int i = 0; i + 1 < stage.Ledges.Count; i++)
			{
				if (i >= 6) break;
				float x = (BlackQuarrySite.Decks[i].y + (i + 1 < 6 ? BlackQuarrySite.Decks[i + 1].x : BlackQuarrySite.FirstStep - BlackQuarrySite.FirstHalf)) * 0.5f;
				if (physics.Raycast(new Vector3(x, stage.Ledges[i].Place.position.y, 0f), Vector3.down, out RaycastHit under, 30f, bodies, QueryTriggerInteraction.Ignore) && !stage.HasFallen(i, under.point)) problems.Add($"In the gap after {stage.Ledges[i].Id} nobody counts as fallen.");
			}
			Measured.Add($"The rock under the lava lies at least {least:0.0} m under the pillars; {stage.FallMetres:0.0} m counts as fallen.");
		}

		// ── The walk ──

		/// <summary>A body carried along the way over the ground: nothing in it, no step too high, no hole. The jumps are left out.</summary>
		private static void Walk(TutorialStage stage, PhysicsScene physics, int bodies, List<string> problems)
		{
			int stuck = 0;
			float metres = 0f, tight = float.MaxValue;
			for (int i = 1; i < stage.Way.Count; i++)
			{
				Vector3 a = stage.Way[i - 1].position, b = stage.Way[i].position;
				float length = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
				metres += length;
				if (b.x < BlackQuarrySite.SecondStep + 0.5f && !BlackQuarrySite.Decks.Any(d => a.x >= d.x && b.x <= d.y) || a.x <= BlackQuarrySite.SecondStep && b.x > BlackQuarrySite.SecondStep) continue;
				int steps = Mathf.CeilToInt(length / 0.2f);
				float feet = a.y;
				for (int k = 0; k <= steps && stuck < 12; k++)
				{
					Vector3 at = Vector3.Lerp(a, b, k / (float)steps);
					if (!physics.SphereCast(new Vector3(at.x, feet + 1f, at.z), 0.12f, Vector3.down, out RaycastHit hit, 2.2f, bodies, QueryTriggerInteraction.Ignore)) { problems.Add($"There is a hole in the way at {at}."); stuck++; break; }
					if (hit.point.y - feet > StepHigh + 0.12f) { problems.Add($"A step of {hit.point.y - feet:0.00} m stands in the way at {at} ({hit.collider.name} of {hit.collider.transform.parent?.name})."); stuck++; }
					feet = hit.point.y;
					if (Blocked(physics, bodies, new Vector3(at.x, feet, at.z), out string by)) { problems.Add($"{by} stands in the way at {at}."); stuck++; }
				}
			}
			Measured.Add($"The way is {metres:0} m long.");
		}

		/// <summary>From the open ground every line outwards ends at something a body cannot pass or jump.</summary>
		private static void Ends(PhysicsScene physics, List<string> problems)
		{
			int bodies = 0;
			for (int layer = 0; layer < 32; layer++) if (!Physics.GetIgnoreLayerCollision(6, layer)) bodies |= 1 << layer;
			var open = new[] { new Vector2(-21f, 0f), new Vector2(4f, 0f), new Vector2(16f, 0f), new Vector2(32f, 0f), new Vector2(48f, 0f), new Vector2(60f, 0f), new Vector2(75f, 0f), new Vector2(93f, 0f) };
			foreach (Vector2 from in open)
			{
				for (int turn = 0; turn < 72; turn++)
				{
					float a = turn * 5f * Mathf.Deg2Rad;
					var to = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
					// As high as a jump from anything a body could stand on by a wall.
					Vector3 eye = new Vector3(from.x, BlackQuarrySite.Ground(from.x, from.y) + 2.9f, from.y);
					if (from.x > BlackQuarrySite.PierFrom) eye.y = BlackQuarrySite.PierHigh + 2.4f;
					var hits = new RaycastHit[32];
					int count = physics.Raycast(eye, to, hits, 60f, bodies, QueryTriggerInteraction.Ignore);
					bool ended = false;
					for (int i = 0; i < count; i++) ended |= hits[i].collider.gameObject.layer == BlackQuarryBuilder.GuardLayer || hits[i].collider.name.StartsWith("Solid", StringComparison.Ordinal) || hits[i].collider is BoxCollider;
					// Through the gates into the next part, whose own ends are looked at from there.
					// Westwards that is the lava's own basin, which Shores goes round.
					bool back = from.x < 10f && to.x < -0.86f;
					if (!ended && !back && Mathf.Abs(to.x) < 0.97f) problems.Add($"From {from} nobody is stopped going {turn * 5} degrees.");
				}
			}
		}

		/// <summary>Every mesh written beside the scene as the card will draw it: a face that turns against its corners' normals is torn.</summary>
		private static void Meshes(List<string> problems)
		{
			int looked = 0;
			foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { BlackQuarryMeshes.Folder }))
			{
				foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Mesh>())
				{
					Vector3[] points = mesh.vertices, normals = mesh.normals;
					for (int part = 0; part < mesh.subMeshCount; part++)
					{
						int[] corners = mesh.GetTriangles(part);
						int turned = 0;
						for (int i = 0; i + 2 < corners.Length; i += 3)
						{
							int a = corners[i], b = corners[i + 1], c = corners[i + 2];
							if (Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), normals[a] + normals[b] + normals[c]) < 0f) turned++;
						}
						looked++;
						if (turned * 3 > corners.Length * 0.02f) problems.Add($"{mesh.name} is torn: {turned} of the {corners.Length / 3} faces of its part {part} are turned.");
					}
				}
			}
			Measured.Add($"Meshes: {looked} parts, looked at face by face.");
		}

		private static void Shores(PhysicsScene physics, List<string> problems)
		{
			foreach (Vector2 from in new[] { new Vector2(-112f, 6f), new Vector2(-90f, -8f), new Vector2(-62f, 8f), new Vector2(-44f, -6f) })
			{
				for (int turn = 0; turn < 72; turn++)
				{
					float a = turn * 5f * Mathf.Deg2Rad;
					var to = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
					// Out of the lava only towards the ring.
					if (to.x > 0.86f) continue;
					if (!physics.Raycast(new Vector3(from.x, BlackQuarryLand.Bed + 2.9f, from.y), to, 140f, 1 << BlackQuarryBuilder.GuardLayer, QueryTriggerInteraction.Ignore)) problems.Add($"Out of the lava at {from} nobody is stopped going {turn * 5} degrees.");
				}
			}
		}

		private static void Paths(TutorialStage stage, List<string> problems)
		{
			Vector3? On(string id)
			{
				TutorialMarker marker = stage.Find(id);
				if (marker == null) return null;
				if (NavMesh.SamplePosition(marker.Place.position, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) return hit.position;
				problems.Add($"{id} is not on the NavMesh.");
				return null;
			}
			Vector3? first = On("Scout1"), second = On("Scout2"), gate = On("Fold");
			On("Merchant");
			On("Crafter");
			if (first == null || second == null || gate == null) return;
			foreach ((string what, Vector3 a, Vector3 b) in new[] { ("Scout1 to Fold", first.Value, gate.Value), ("Scout2 to Fold", second.Value, gate.Value), ("Scout1 to Scout2", first.Value, second.Value) })
			{
				var path = new NavMeshPath();
				if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { problems.Add($"There is no way from {what}."); continue; }
				float metres = 0f;
				for (int i = 1; i < path.corners.Length; i++) metres += Vector3.Distance(path.corners[i - 1], path.corners[i]);
				Measured.Add($"{what}: {metres:0.0} m on the NavMesh.");
			}
			float apart = Vector3.Distance(stage.Find("Scout1").Place.position, stage.Find("Scout2").Place.position);
			if (apart < 14f) problems.Add($"The overseers stand {apart:0.0} m apart.");
			Vector3 toGate = stage.Find("Fold").Place.position - stage.Find("Scout1").Place.position;
			if (Vector3.Dot(stage.Find("Scout1").Place.forward, toGate.normalized) > -0.3f) problems.Add("Scout1 does not have its back to the gate.");
		}

		private static void Lists(List<string> problems)
		{
			WorldAtlasScene entry = WorldAtlasScene.Find(BlackQuarryPlan.SceneName);
			if (entry == null) { problems.Add("It has no atlas entry."); return; }
			if (entry.TimeMode != SceneTimeMode.Fixed) problems.Add("Its time of day is not fixed.");
			var cache = AssetDatabase.LoadAssetAtPath<WorldSceneDetailsCache>(WorldSceneDetailsCache.CACHE_FULL_PATH);
			if (cache == null || !cache.Scenes.TryGetValue(BlackQuarryPlan.SceneName, out WorldSceneDetails details)) { problems.Add("The world scene details do not know it."); return; }
			if (details.MaxClients != WorldSceneSettings.MaximumClientsPerScene) problems.Add($"It takes {details.MaxClients} clients.");
			if (!details.RespawnPositions.ContainsKey(BlackQuarryPlan.StartName)) problems.Add($"The world scene details do not know {BlackQuarryPlan.StartName}.");
			if (details.InitialSpawnPositions.Count > 0) problems.Add("The world scene details offer it at creation.");
		}
	}
}
