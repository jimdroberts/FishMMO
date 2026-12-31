using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>A ring on the ground around an enemy: how far it sees.</summary>
	public static class TutorialGroundRing
	{
		private const int Points = 72;

		/// <summary>Draws it, following the ground. Null when it cannot be drawn.</summary>
		public static GameObject Create(Transform place, float radius)
		{
			Shader shader = Shader.Find("Sprites/Default");
			if (shader == null || radius <= 0f)
			{
				return null;
			}
			Vector3 centre = place.position;
			PhysicsScene physics = place.gameObject.scene.GetPhysicsScene();
			var ring = new GameObject("Tutorial Ring");
			ring.transform.position = centre;
			var line = ring.AddComponent<LineRenderer>();
			line.sharedMaterial = new Material(shader) { name = "Tutorial Ring" };
			line.useWorldSpace = true;
			line.loop = true;
			line.widthMultiplier = 0.09f;
			line.startColor = line.endColor = new Color(0.86f, 0.24f, 0.18f, 0.85f);
			line.shadowCastingMode = ShadowCastingMode.Off;
			line.receiveShadows = false;
			line.lightProbeUsage = LightProbeUsage.Off;
			line.positionCount = Points;
			for (int i = 0; i < Points; ++i)
			{
				float angle = i * 2f * Mathf.PI / Points;
				Vector3 at = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
				if (physics.Raycast(at + Vector3.up * 3f, Vector3.down, out RaycastHit ground, 8f, ~0, QueryTriggerInteraction.Ignore))
				{
					at.y = ground.point.y;
				}
				line.SetPosition(i, at + Vector3.up * 0.06f);
			}
			return ring;
		}

		public static void Remove(ref GameObject ring)
		{
			if (ring != null)
			{
				LineRenderer line = ring.GetComponent<LineRenderer>();
				if (line != null)
				{
					Object.Destroy(line.sharedMaterial);
				}
				Object.Destroy(ring);
				ring = null;
			}
		}
	}
}
