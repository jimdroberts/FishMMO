#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A surface somebody else painted, taken in so that all that is done to the painted ones can be done to it.</summary>
	public sealed partial class KitPaint
	{
		/// <summary>The bumps and the hollows as they were given; null where they are read off the relief.</summary>
		private Vector3[] bumps;
		private float[] open;
		/// <summary>The relief the bumps were given with: what has grown on it since is added to them.</summary>
		private float[] bare;

		internal static KitPaint From(string body, string finish, int side, float metres, Color32[] colour, Vector3[] bumps, float[] open, float[] smooth)
		{
			var p = new KitPaint(side, metres, SeedOf(body)) { bumps = bumps, open = open };
			float mean = 0f;
			for (int i = 0; i < colour.Length; i++)
			{
				p.Colour[i] = new Vector3(Light(colour[i].r / 255f), Light(colour[i].g / 255f), Light(colour[i].b / 255f));
				p.Gloss[i] = smooth != null ? smooth[i] : 0.3f;
				mean += Bright(colour[i]);
			}
			mean /= colour.Length;
			// Nobody gave how high it stands: what is dark lies low, as it does in most pictures of stone.
			for (int i = 0; i < colour.Length; i++)
			{
				p.Relief[i] = (Bright(colour[i]) - mean) * 0.012f - (open != null ? (1f - open[i]) * 0.012f : 0f);
				p.stone[i] = 0.5f;
			}
			p.bare = (float[])p.Relief.Clone();
			p.Finish(finish);
			return p;
		}

		private static float Bright(Color32 c) => (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f) / 255f;
	}
}
#endif
