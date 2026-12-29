using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Weather
{
	/// <summary>A box of <see cref="StillWater"/>.</summary>
	public sealed class WaterBox : StillWater
	{
		private readonly Vector3 centre;
		private readonly float halfX, halfZ, cos, sin;
		private readonly Material look;

		/// <param name="centre">Its middle, in the world.</param>
		/// <param name="size">Its size, metres, along its own axes.</param>
		/// <param name="yaw">How far it is turned about the vertical, degrees.</param>
		/// <param name="look">What its surface is drawn with, or null.</param>
		public WaterBox(Vector3 centre, Vector3 size, float yaw, WaterFill fill, Material look = null)
			: base(centre.y - Mathf.Abs(size.y) * 0.5f, centre.y + Mathf.Abs(size.y) * 0.5f - Mathf.Max(0f, fill.Below), fill)
		{
			this.centre = centre;
			this.look = look;
			halfX = Mathf.Abs(size.x) * 0.5f;
			halfZ = Mathf.Abs(size.z) * 0.5f;
			cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
			sin = Mathf.Sin(yaw * Mathf.Deg2Rad);
		}

		/// <summary>A box collider's water. One that is tilted is taken as standing upright.</summary>
		public static WaterBox Of(BoxCollider box, WaterFill fill, Material look = null)
		{
			Transform place = box.transform;
			return new WaterBox(place.TransformPoint(box.center), Vector3.Scale(box.size, place.lossyScale), place.eulerAngles.y, fill, look);
		}

		public override Material Look => look;

		protected override bool Covers(float x, float y, float z) => Covers(x, z);

		protected override bool Covers(float x, float z)
		{
			float dx = x - centre.x, dz = z - centre.z;
			return Mathf.Abs(dx * cos - dz * sin) <= halfX && Mathf.Abs(dx * sin + dz * cos) <= halfZ;
		}

		public override void Sheet(List<Vector3> corners, List<int> triangles)
		{
			int first = corners.Count;
			for (int i = 0; i < 4; i++)
			{
				float x = (i & 1) == 0 ? -halfX : halfX, z = (i & 2) == 0 ? -halfZ : halfZ;
				corners.Add(new Vector3(centre.x + x * cos + z * sin, Surface, centre.z - x * sin + z * cos));
			}
			triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
		}
	}
}
