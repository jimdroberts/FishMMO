using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The "Plot for sale" map markers.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The client cannot tell which plots are for sale on its own: a plot's state rides its own network object, and a client
	/// is sent only the plots near it. The server holds every plot of the scene, so it answers a client's request with the
	/// whole scene's unclaimed plots (position and price), and pushes the list again to everybody in the scene when one of
	/// them is claimed or released (<see cref="PlotFoundation.Registry.OnStateApplied"/>). The whole list each time: a scene
	/// holds tens of plots, a few hundred bytes.
	/// </para>
	/// <para>For sale = <see cref="PlotState.Empty"/>, with housing on. An abandoned plot is reclaimed by the sweep first.</para>
	/// </remarks>
	public partial class HousingSystem
	{
		private readonly List<HousingPlotForSale> forSaleScratch = new List<HousingPlotForSale>();

		private void RegisterPlotMarkerBroadcasts()
		{
			Server.NetworkWrapper.RegisterBroadcast<HousingPlotsForSaleRequestBroadcast>(OnServerPlotsForSaleRequest);
			PlotFoundation.Registry.OnStateApplied -= Registry_OnStateApplied;
			PlotFoundation.Registry.OnStateApplied += Registry_OnStateApplied;
		}

		private void UnregisterPlotMarkerBroadcasts()
		{
			Server?.NetworkWrapper?.UnregisterBroadcast<HousingPlotsForSaleRequestBroadcast>(OnServerPlotsForSaleRequest);
			PlotFoundation.Registry.OnStateApplied -= Registry_OnStateApplied;
		}

		private void OnServerPlotsForSaleRequest(Connection conn, HousingPlotsForSaleRequestBroadcast msg, Channel channel)
		{
			/* The client asks once each time its character starts in a scene, which can be before the character may act, and
			 * the list tells it nothing it could misuse: so anybody with a character is answered. A repeat inside the rate
			 * limit is not. It has just been sent the list, and no window waits for this one. */
			if (!TryDebounceHousingRequest(conn, HousingOperation.PlotsForSale) || !TryGetPlayer(conn, out IPlayerCharacter player))
			{
				return;
			}
			Transform transform = player.Transform;
			if (transform == null)
			{
				return;
			}
			Scene scene = transform.gameObject.scene;
			Server.NetworkWrapper.Broadcast(conn, ForSaleIn(scene), Channel.Reliable);
		}

		/// <summary>
		/// A plot changed hands: its scene's list goes again to everybody in the scene. Straight away: a claim or a release is
		/// one plot, and the startup sync that sets every plot at once runs before anybody is in the scene.
		/// </summary>
		private void Registry_OnStateApplied(PlotFoundation foundation)
		{
			if (foundation == null || !IsHousingEnabled || Server?.NetworkWrapper == null)
			{
				return;
			}
			Scene scene = foundation.gameObject.scene;
			if (!Server.NetworkWrapper.TryGetSceneConnections(scene, out HashSet<Connection> connections) || connections.Count == 0)
			{
				return;
			}
			HousingPlotsForSaleBroadcast list = ForSaleIn(scene);
			foreach (Connection conn in connections)
			{
				if (conn != null && conn.IsUsable)
				{
					Server.NetworkWrapper.Broadcast(conn, list, Channel.Reliable);
				}
			}
		}

		/// <summary>The scene's plots for sale, as the markers need them. Empty with housing off or no plots.</summary>
		private HousingPlotsForSaleBroadcast ForSaleIn(Scene scene)
		{
			forSaleScratch.Clear();
			if (IsHousingEnabled && scene.IsValid())
			{
				IReadOnlyList<PlotFoundation> foundations = PlotFoundation.Registry.ForScene(scene.handle);
				for (int i = 0; foundations != null && i < foundations.Count; i++)
				{
					PlotFoundation foundation = foundations[i];
					if (foundation != null && foundation.State == PlotState.Empty)
					{
						forSaleScratch.Add(new HousingPlotForSale { Position = foundation.transform.position, Price = foundation.Price });
					}
				}
			}
			return new HousingPlotsForSaleBroadcast
			{
				SceneName = scene.IsValid() ? scene.name : string.Empty,
				Plots = new List<HousingPlotForSale>(forSaleScratch),
			};
		}
	}
}
