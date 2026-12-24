using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server records only the fields of a frame that changed (<see cref="CharacterReconcileDataComponent.WriteChanged"/>,
	/// <see cref="KinematicCharacterMotorStateComponent.WriteChanged"/>). The members must hold exactly what a full write would
	/// have left in them: a field missed here is one the owner never gets corrected on.
	/// </summary>
	[TestFixture]
	public class ReconcileChangedWriteTests
	{
		private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public;

		/// <summary>Every single value a frame is made of, as the path of fields that leads to it.</summary>
		private static List<FieldInfo[]> Leaves(Type type, params FieldInfo[] path)
		{
			List<FieldInfo[]> leaves = new List<FieldInfo[]>();
			foreach (FieldInfo field in type.GetFields(Fields))
			{
				FieldInfo[] next = new FieldInfo[path.Length + 1];
				path.CopyTo(next, 0);
				next[path.Length] = field;
				if (field.FieldType.IsPrimitive)
				{
					leaves.Add(next);
				}
				else
				{
					leaves.AddRange(Leaves(field.FieldType, next));
				}
			}
			return leaves;
		}

		private static object Get(object root, FieldInfo[] path)
		{
			foreach (FieldInfo field in path)
			{
				root = field.GetValue(root);
			}
			return root;
		}

		private static object With(object root, FieldInfo[] path, int depth, object value)
		{
			path[depth].SetValue(root, depth == path.Length - 1 ? value : With(path[depth].GetValue(root), path, depth + 1, value));
			return root;
		}

		private static object Another(object value, int step)
		{
			switch (value)
			{
				case bool b: return !b;
				case byte b: return (byte)(b + step);
				case ushort u: return (ushort)(u + step);
				case int i: return i + step;
				case uint u: return u + (uint)step;
				case long l: return l + step;
				// The smallest change a float can hold: an approximate comparison would miss it.
				case float f: return BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(f) + step);
				default: throw new NotSupportedException(value.GetType().Name);
			}
		}

		private static string Name(FieldInfo[] path) => string.Join(".", Array.ConvertAll(path, field => field.Name));

		/// <summary>Changes one value at a time, writes it with <paramref name="writeChanged"/> and reads the whole frame back.</summary>
		private static void EveryValueIsRecorded<T>(T start, Func<FieldInfo[], bool> carried, Action<T> write, Action<T, T> writeChanged, Func<T> read) where T : struct
		{
			List<FieldInfo[]> leaves = Leaves(typeof(T)).FindAll(path => carried(path));
			Assert.That(leaves.Count, Is.GreaterThan(15), "the frame's values were found");
			write(start);
			T last = start;
			for (int round = 1; round <= 3; round++)
			{
				foreach (FieldInfo[] changed in leaves)
				{
					T next = (T)With(last, changed, 0, Another(Get(last, changed), round));
					writeChanged(next, last);
					object back = read();
					foreach (FieldInfo[] path in leaves)
					{
						Assert.That(Get(back, path), Is.EqualTo(Get(next, path)), $"{Name(path)} after only {Name(changed)} changed");
					}
					last = next;
				}
			}
		}

		[Test]
		[NucleusStandInSession]
		public void EveryPartOfTheFrameIsRecordedWhenItAloneChanges()
		{
			CharacterReconcileDataComponent component = NucleusStandIns.Component<CharacterReconcileDataComponent>();
			CharacterReconcileData start = default;
			start.ResourceState.Health = 57.3f;
			EveryValueIsRecorded(start, path => path[0].Name != nameof(CharacterReconcileData.MotorState),
				frame => component.Write(frame), (frame, last) => component.WriteChanged(frame, last),
				() =>
				{
					CharacterReconcileData back = default;
					component.Read(ref back);
					return back;
				});
		}

		[Test]
		[NucleusStandInSession]
		public void EveryPartOfTheMotorsStateIsRecordedWhenItAloneChanges()
		{
			KinematicCharacterMotorStateComponent component = NucleusStandIns.Component<KinematicCharacterMotorStateComponent>();
			KinematicCharacterMotorState start = default;
			start.BaseVelocity = new Vector3(5.5f, 0f, -2.25f);
			start.GroundingStatus.GroundNormal = Vector3.up;
			// The pose has its own component, which every observer gets.
			EveryValueIsRecorded(start, path => path[0].Name != nameof(KinematicCharacterMotorState.Position) && path[0].Name != nameof(KinematicCharacterMotorState.Rotation),
				state => component.Write(state), (state, last) => component.WriteChanged(state, last),
				() =>
				{
					KinematicCharacterMotorState back = default;
					component.Read(ref back);
					return back;
				});
		}
	}
}
