#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// One prefab of a kit as plain data: what is seen, by surface, and what stops a body. The generator makes these and
	/// DungeonKitBuilder writes them as prefabs; the fit check reads prefabs back into them. No scene and no asset is needed.
	/// </summary>
	public sealed class KitPiece
	{
		public DungeonRole Role;
		public string Name;
		/// <summary>How often it is picked next to the role's others. For a growth, the chance of it at each place.</summary>
		public float Weight = 1f;
		/// <summary>How much of <see cref="Weight"/> comes from wear: 0 always as likely, 1 only in a worn kit, -1 only in a whole one.</summary>
		public float Worn;
		/// <summary>Things can hang on it and stand against it.</summary>
		public bool Flat = true;
		/// <summary>The kind of space it is made for: which lines it meets its neighbours on.</summary>
		public SpaceForm Form;
		/// <summary>The shape set it belongs to.</summary>
		public KitShape Shape;
		/// <summary>The dressing (<see cref="KitDressings"/>) a growth belongs to.</summary>
		public string Growth;

		public readonly List<DungeonMeshPart> Parts = new List<DungeonMeshPart>();
		/// <summary>Upright boxes, by their corners.</summary>
		public readonly List<(Vector3 Low, Vector3 High)> Boxes = new List<(Vector3, Vector3)>();
		/// <summary>Solid faces that are no boxes.</summary>
		public readonly DungeonCollision Shell = new DungeonCollision();

		public DungeonMeshPart Part(DungeonSurface surface, int variant = 0)
		{
			foreach (DungeonMeshPart part in Parts)
			{
				if (part.Surface == surface && part.Variant == variant)
				{
					return part;
				}
			}
			var made = new DungeonMeshPart { Surface = surface, Variant = variant };
			Parts.Add(made);
			return made;
		}

		/// <summary>How often it is picked in a kit so worn, 0 to 1.</summary>
		public float WeightAt(float wear)
		{
			return Weight * (Worn >= 0f ? Mathf.Lerp(1f, wear * 2f, Worn) : Mathf.Lerp(1f, (1f - wear) * 2f, -Worn));
		}

		/// <summary>
		/// Counts the metres painted on the piece from another point: for one whose own middle is not where the wall it
		/// belongs to counts from.
		/// </summary>
		public void CountFrom(Vector3 offset)
		{
			foreach (DungeonMeshPart part in Parts)
			{
				for (int i = 0; i < part.Uv.Count; i++)
				{
					Vector4 t = part.Tangents[i];
					var along = new Vector3(t.x, t.y, t.z);
					part.Uv[i] += new Vector2(Vector3.Dot(offset, along), Vector3.Dot(offset, Vector3.Cross(part.Normals[i], along) * t.w));
				}
			}
		}

		/// <summary>The same piece with about a fifth of the triangles, for rooms far away; the piece itself when it has none.</summary>
		public KitPiece Far
		{
			get => far ?? this;
			set => far = value;
		}

		private KitPiece far;
		/// <summary>Vertices whose light was chosen on purpose, by part.</summary>
		private readonly Dictionary<DungeonMeshPart, HashSet<int>> kept = new Dictionary<DungeonMeshPart, HashSet<int>>();

		/// <summary>Keeps a vertex as it is when the piece is welded.</summary>
		public void Keep(DungeonMeshPart part, int vertex)
		{
			if (!kept.TryGetValue(part, out HashSet<int> set))
			{
				kept.Add(part, set = new HashSet<int>());
			}
			set.Add(vertex);
		}

		private struct Side
		{
			public Vector3 Normal;
			public float Area;
			/// <summary>A corner of it at this place.</summary>
			public int Corner;
			/// <summary>All of it is narrower than a hand: a cut edge.</summary>
			public bool Thin;
		}

		/// <summary>
		/// Shares vertices between the faces that meet at them. A small face beside a large one (a cut edge, the slope of a
		/// moulding) takes the large one's light and paint there, so the edge looks round and costs nothing; faces of a like
		/// size share where they turn only a little.
		/// </summary>
		public void Weld()
		{
			const float narrow = 0.46f, slight = 0.72f, hand = 0.06f;
			foreach (DungeonMeshPart part in Parts)
			{
				kept.TryGetValue(part, out HashSet<int> keep);
				var places = new Dictionary<(int, int, int), List<Side>>();
				(int, int, int) Key(int v)
				{
					Vector3 p = part.Positions[v];
					return (Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
				}
				int count = part.Triangles.Count / 3;
				var normals = new Vector3[count];
				var thin = new bool[count];
				for (int t = 0; t < count; t++)
				{
					int a = part.Triangles[t * 3], b = part.Triangles[t * 3 + 1], c = part.Triangles[t * 3 + 2];
					Vector3 cross = Vector3.Cross(part.Positions[b] - part.Positions[a], part.Positions[c] - part.Positions[a]);
					float area = cross.magnitude;
					normals[t] = cross / Mathf.Max(area, 1e-12f);
					float longest = Mathf.Max((part.Positions[b] - part.Positions[a]).magnitude, Mathf.Max((part.Positions[c] - part.Positions[a]).magnitude, (part.Positions[c] - part.Positions[b]).magnitude));
					thin[t] = area < longest * hand;
					for (int k = 0; k < 3; k++)
					{
						int v = part.Triangles[t * 3 + k];
						if (keep != null && keep.Contains(v))
						{
							continue;
						}
						(int, int, int) key = Key(v);
						if (!places.TryGetValue(key, out List<Side> sides))
						{
							places.Add(key, sides = new List<Side>());
						}
						int same = sides.FindIndex(s => Vector3.Dot(s.Normal, normals[t]) > 0.999f);
						if (same < 0)
						{
							sides.Add(new Side { Normal = normals[t], Area = area, Corner = v, Thin = thin[t] });
						}
						else
						{
							Side side = sides[same];
							side.Area += area;
							side.Thin &= thin[t];
							sides[same] = side;
						}
					}
				}
				var positions = new List<Vector3>();
				var light = new List<Vector3>();
				var tangents = new List<Vector4>();
				var uvs = new List<Vector2>();
				var made = new Dictionary<(int, int, int), List<int>>();
				var triangles = new List<int>(part.Triangles.Count);
				for (int t = 0; t < count; t++)
				{
					for (int k = 0; k < 3; k++)
					{
						int v = part.Triangles[t * 3 + k];
						(int, int, int) key = Key(v);
						Vector3 normal = part.Normals[v];
						int paint = v;
						if (keep == null || !keep.Contains(v))
						{
							List<Side> sides = places[key];
							Side own = sides.Find(s => Vector3.Dot(s.Normal, normals[t]) > 0.999f), large = own;
							foreach (Side s in sides)
							{
								large = Vector3.Dot(s.Normal, own.Normal) > narrow && s.Area > large.Area ? s : large;
							}
							if (large.Area > own.Area * 2.5f)
							{
								normal = large.Normal;
								paint = large.Corner;
							}
							else
							{
								normal = Vector3.zero;
								foreach (Side s in sides)
								{
									if (own.Thin && s.Thin && s.Area > 0f && Vector3.Dot(s.Normal, own.Normal) > narrow)
									{
										// Cut edges meet in one point, painted as the first of them.
										paint = normal == Vector3.zero ? s.Corner : paint;
										normal += s.Normal * s.Area;
										continue;
									}
									if (own.Thin)
									{
										continue;
									}
									normal += Vector3.Dot(s.Normal, own.Normal) > slight ? s.Normal * s.Area : Vector3.zero;
								}
								normal = normal.normalized;
							}
						}
						Vector2 uv = part.Uv[paint];
						if (!made.TryGetValue(key, out List<int> there))
						{
							made.Add(key, there = new List<int>());
						}
						int at = there.FindIndex(i => Vector3.Dot(light[i], normal) > 0.996f && (uvs[i] - uv).sqrMagnitude < 4e-6f && tangents[i].w == part.Tangents[paint].w);
						if (at < 0)
						{
							at = positions.Count;
							there.Add(at);
							positions.Add(part.Positions[v]);
							light.Add(normal);
							tangents.Add(part.Tangents[paint]);
							uvs.Add(uv);
						}
						else
						{
							at = there[at];
						}
						triangles.Add(at);
					}
				}
				part.Positions.Clear();
				part.Positions.AddRange(positions);
				part.Normals.Clear();
				part.Normals.AddRange(light);
				part.Tangents.Clear();
				part.Tangents.AddRange(tangents);
				part.Uv.Clear();
				part.Uv.AddRange(uvs);
				part.Light.Clear();
				part.LightFrom.Clear();
				for (int i = 0; i < positions.Count; i++)
				{
					part.Light.Add(Color.black);
					part.LightFrom.Add(Vector3.zero);
				}
				part.Triangles.Clear();
				part.Triangles.AddRange(triangles);
			}
			kept.Clear();
		}

		public int Triangles
		{
			get
			{
				int n = 0;
				foreach (DungeonMeshPart part in Parts)
				{
					n += part.Triangles.Count / 3;
				}
				return n;
			}
		}

		public int Vertices
		{
			get
			{
				int n = 0;
				foreach (DungeonMeshPart part in Parts)
				{
					n += part.Positions.Count;
				}
				return n;
			}
		}
	}
}
#endif
