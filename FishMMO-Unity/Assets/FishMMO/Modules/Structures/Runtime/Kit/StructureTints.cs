using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The kits' materials with a building's colours over them, one for each colour however many buildings wear it, so a street
	/// of houses draws with few materials and none of them has to be saved.
	/// </summary>
	public static class StructureTints
	{
		private static readonly Dictionary<(Material, Color32, byte), Material> made = new Dictionary<(Material, Color32, byte), Material>();
		private static readonly Dictionary<(Material, ulong), Material> far = new Dictionary<(Material, ulong), Material>();
		private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
		private static readonly int BaseColour = Shader.PropertyToID("_BaseColor"), Moss = Shader.PropertyToID("_FishMoss"), Structure = Shader.PropertyToID("_FishStructure"), Emission = Shader.PropertyToID("_EmissionColor");

		/// <summary>Goes up when the materials handed out so far are gone.</summary>
		public static int Version { get; private set; }

		public static int Count => made.Count + far.Count;

		public static bool IsWhite(Color c) => Mathf.Abs(c.r - 1f) + Mathf.Abs(c.g - 1f) + Mathf.Abs(c.b - 1f) < 0.01f;

		/// <summary>A material with a colour laid over it and moss on it; the material itself when neither changes it.</summary>
		public static Material Of(Material plain, Color tint, float moss)
		{
			// Only what stands outside grows moss.
			if (moss > 0f && !(plain.HasProperty(Moss) && plain.HasProperty(Structure) && Mathf.Approximately(plain.GetFloat(Structure), 1f))) moss = 0f;
			if (IsWhite(tint) && moss <= 0f) return plain;
			// Colours may be brighter than white, so half steps are kept; nobody sees a smaller difference.
			byte Step(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 100f), 0, 255);
			var key = (plain, new Color32(Step(tint.r), Step(tint.g), Step(tint.b), 255), Step(moss));
			if (made.TryGetValue(key, out Material tinted) && tinted != null) return tinted;
			tinted = new Material(plain) { name = $"{plain.name} {ColorUtility.ToHtmlStringRGB(tint)}", hideFlags = HideFlags.HideAndDontSave };
			tinted.SetColor(BaseColour, tint);
			if (moss > 0f) tinted.SetFloat(Moss, moss);
			// What shines by itself shines in its colour.
			if (plain.IsKeywordEnabled("_EMISSION") && plain.HasProperty(Structure) && plain.GetFloat(Structure) < -0.5f)
			{
				Color shine = plain.GetColor(Emission);
				tinted.SetColor(Emission, new Color(shine.r * tint.r, shine.g * tint.g, shine.b * tint.b, 1f));
			}
			made[key] = tinted;
			return tinted;
		}

		/// <summary>The material of the farthest look with a building's own colours on its sheet; one for each set of colours.</summary>
		public static Material Far(Material plain, Color32[] sheet, float moss)
		{
			if (!(plain.HasProperty(Moss) && plain.HasProperty(Structure))) moss = 0f;
			ulong print = 14695981039346656037UL;
			void Add(byte value) => print = (print ^ value) * 1099511628211UL;
			foreach (Color32 colour in sheet)
			{
				Add(colour.r);
				Add(colour.g);
				Add(colour.b);
			}
			Add((byte)Mathf.Clamp(Mathf.RoundToInt(moss * 100f), 0, 255));
			var key = (plain, print);
			if (far.TryGetValue(key, out Material made) && made != null) return made;
			string name = $"{plain.name} {print:x16}";
			// No smaller copies of it: in those the colours would run together.
			var picture = new Texture2D(PieceFar.Columns, PieceFar.Rows, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
			picture.SetPixels32(sheet);
			// A building saved as a prefab copies it, and that is only done in the editor.
			picture.Apply(false, !Application.isEditor);
			made = new Material(plain) { name = name, hideFlags = HideFlags.HideAndDontSave };
			made.SetTexture(BaseMap, picture);
			if (moss > 0f) made.SetFloat(Moss, moss);
			far[key] = made;
			return made;
		}

		/// <summary>Lets go of them all once no building is left: a kit's textures may go with its bundle.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Forget()
		{
			foreach (Material material in made.Values)
			{
				if (material == null) continue;
				if (Application.isPlaying) UnityEngine.Object.Destroy(material);
				else UnityEngine.Object.DestroyImmediate(material);
			}
			made.Clear();
			foreach (Material material in far.Values)
			{
				if (material == null) continue;
				Texture picture = material.GetTexture(BaseMap);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(material);
					UnityEngine.Object.Destroy(picture);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(material);
					UnityEngine.Object.DestroyImmediate(picture);
				}
			}
			far.Clear();
			Version++;
		}
	}
}
