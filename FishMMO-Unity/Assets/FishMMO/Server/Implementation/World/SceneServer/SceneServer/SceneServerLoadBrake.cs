namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The overload brake of a scene-server process: engaged, it claims no new scenes and reports that it has no room for
	/// new players, so the world server sends them to another server's copy of the scene (or asks for a fresh copy, which
	/// only a server with room claims) — exactly as it does for a server at its character cap.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Engages</b> when the measured load (<see cref="SceneServerLoadMeter.Load"/>) reaches
	/// <see cref="SceneServerPlacementPolicy.HardLoad"/>, or the ticks have been falling behind
	/// (<see cref="SceneServerLoadMeter.Behind"/>) whatever the load reads.
	/// </para>
	/// <para>
	/// <b>Releases</b> only once the load has stayed under <see cref="SceneServerPlacementPolicy.SoftLoad"/>, with the
	/// ticks on time, for <see cref="SceneServerPlacementPolicy.LoadReleaseSeconds"/> without a break. Releasing at the hard
	/// threshold would flap: the moment a braked server opened, the players it was refusing would arrive, put it back over,
	/// and close it again, every pulse. The gap between the thresholds and the time below the lower one are the hysteresis.
	/// </para>
	/// <para>
	/// <b>What it never does.</b> Players already inside are never kicked or moved, and players already sent here arrive as
	/// usual: the brake only stops new work being handed to this process. A process under its thresholds is never braked,
	/// so the brake changes nothing there.
	/// </para>
	/// <para>
	/// Pure: the caller passes the time and the measure in, so the state machine is unit tested without a clock or a
	/// server. One instance per process, owned by the scene server's main thread.
	/// </para>
	/// </remarks>
	public sealed class SceneServerLoadBrake
	{
		/// <summary>What an <see cref="Update"/> changed.</summary>
		public enum Change
		{
			/// <summary>Nothing: it stayed engaged or stayed released.</summary>
			None,

			/// <summary>It engaged on this update.</summary>
			Engaged,

			/// <summary>It released on this update.</summary>
			Released,
		}

		private double calmSince = double.NaN;

		/// <summary>Whether the brake is engaged: no scenes claimed, no room reported for new players.</summary>
		public bool Engaged { get; private set; }

		/// <summary>Whether this process should report no room for new players: the same as <see cref="Engaged"/>.</summary>
		public bool AdmissionClosed => Engaged;

		/// <summary>Seconds the load has been calm (under the soft threshold, ticks on time) while engaged; 0 otherwise.</summary>
		public double CalmSeconds(double now) => Engaged && !double.IsNaN(calmSince) ? now - calmSince : 0.0;

		/// <summary>Releases the brake without a log line (server start or stop).</summary>
		public void Reset()
		{
			Engaged = false;
			calmSince = double.NaN;
		}

		/// <summary>
		/// Moves the brake on by one measurement.
		/// </summary>
		/// <param name="now">Monotonic seconds.</param>
		/// <param name="load">The smoothed load (<see cref="SceneServerLoadMeter.Load"/>).</param>
		/// <param name="behind">Whether the ticks are falling behind (<see cref="SceneServerLoadMeter.Behind"/>).</param>
		/// <returns>Whether it engaged or released on this update, so the caller logs the change once.</returns>
		/// <remarks>
		/// With the brake turned off (<see cref="SceneServerPlacementPolicy.LoadBrakeEnabled"/> false) it is never engaged:
		/// an engaged brake releases on the next update, so turning it off cannot leave a server closed.
		/// </remarks>
		public Change Update(double now, double load, bool behind)
		{
			/* Compared as the thresholds are kept, single precision, so a reading of exactly the configured share (0.8 read
			 * from "80") counts as at it rather than a hair under. */
			float reading = (float)load;
			if (!SceneServerPlacementPolicy.LoadBrakeEnabled)
			{
				bool wasEngaged = Engaged;
				Reset();
				return wasEngaged ? Change.Released : Change.None;
			}

			if (!Engaged)
			{
				if (behind || reading >= SceneServerPlacementPolicy.HardLoad)
				{
					Engaged = true;
					calmSince = double.NaN;
					return Change.Engaged;
				}
				return Change.None;
			}

			bool calm = !behind && reading < SceneServerPlacementPolicy.SoftLoad;
			if (!calm)
			{
				calmSince = double.NaN;
				return Change.None;
			}
			if (double.IsNaN(calmSince))
			{
				calmSince = now;
			}
			if (now - calmSince >= SceneServerPlacementPolicy.LoadReleaseSeconds)
			{
				Reset();
				return Change.Released;
			}
			return Change.None;
		}
	}
}
