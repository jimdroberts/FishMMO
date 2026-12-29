#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How a film is saved.</summary>
	[Serializable]
	public sealed class DungeonFilmFormat
	{
		public int Width = 1920;
		public int FramesPerSecond = 60;
		/// <summary>The most megabytes the file may have.</summary>
		public int MostMegabytes = 50;
		/// <summary>Words along the lower edge of the film, such as how large the place is; none when empty.</summary>
		public string Caption = string.Empty;
		/// <summary>Stops when every picture is drawn: the film is then the large file they were first written to, with no caption, to be packed elsewhere.</summary>
		public bool Unpacked;
		public int Height => Width * 9 / 16;
	}

	/// <summary>
	/// Makes a WebM of the way through a dungeon: every picture is drawn on its own and handed to FFmpeg, which then packs
	/// them twice over, to be as good as the size allows. It goes on between the editor's own frames and can be stopped.
	/// </summary>
	public sealed class DungeonFilm
	{
		/// <summary>The share of the size that is aimed at: a film comes out a little larger or smaller than asked for.</summary>
		private const float Aim = 0.9f;

		private readonly DungeonFilmStage stage;
		private readonly DungeonFilmFormat format;
		private readonly string output, folder;
		private readonly int frames;
		private readonly byte[] raw;
		private RenderTexture target;
		private Texture2D image;
		private Process process;
		private string said = string.Empty;
		private int frame, step;

		/// <summary>The film being made, or null.</summary>
		public static DungeonFilm Current { get; private set; }

		public bool Running => Current == this;
		/// <summary>Why there is no film, or null.</summary>
		public string Problem { get; private set; }
		public string Output => output;
		/// <summary>How far it is, 0 to 1, and what it is doing.</summary>
		public float Progress => step == 0 ? 0.6f * frame / frames : step == 1 ? 0.6f : 0.75f;
		public string Words => step == 0 ? $"Drawing picture {frame} of {frames}" : step == 1 ? "Looking through it once, to pack it well" : "Packing it";

		/// <summary>Called once, when it is done, stopped or has failed.</summary>
		public event Action<DungeonFilm> Ended;

		private DungeonFilm(DungeonFilmStage stage, DungeonFilmFormat format, string output)
		{
			this.stage = stage;
			this.format = format;
			this.output = output;
			frames = Mathf.Max(1, Mathf.CeilToInt(stage.FilmSeconds * format.FramesPerSecond));
			raw = new byte[format.Width * format.Height * 4];
			// The project's own Temp folder: on the disk, and gone when the editor closes.
			folder = Path.GetFullPath("Temp/DungeonFilm");
		}

		/// <summary>Whether FFmpeg can be called on this machine.</summary>
		public static bool HasPacker()
		{
			try
			{
				using Process asked = Process.Start(new ProcessStartInfo("ffmpeg", "-version") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true });
				asked.StandardOutput.ReadToEnd();
				asked.WaitForExit();
				return asked.ExitCode == 0;
			}
			catch (System.ComponentModel.Win32Exception)
			{
				return false;
			}
		}

		/// <summary>Begins a film. The stage must stand until it has ended.</summary>
		public static DungeonFilm Start(DungeonFilmStage stage, DungeonFilmFormat format, string output)
		{
			if (Current != null)
			{
				throw new InvalidOperationException("A film is being made already.");
			}
			var film = new DungeonFilm(stage, format, output);
			Directory.CreateDirectory(film.folder);
			film.target = new RenderTexture(format.Width, format.Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
			film.image = new Texture2D(format.Width, format.Height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
			Current = film;
			EditorApplication.update += film.Tick;
			AssemblyReloadEvents.beforeAssemblyReload += film.Stop;
			EditorApplication.playModeStateChanged += film.OnPlayMode;
			try
			{
				film.Call(true, "-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{format.Width}x{format.Height}", "-r", Whole(format.FramesPerSecond), "-i", "-",
					"-vf", "vflip,format=yuv420p", "-c:v", "libx264", "-preset", "veryfast", "-crf", "10", film.Rough);
			}
			catch (Exception e)
			{
				film.End("FFmpeg could not be started: " + e.Message);
			}
			return film;
		}

		private string Rough => Path.Combine(folder, "film.mkv");

		/// <summary>Stops it; there is no film then.</summary>
		public void Stop() => End("Stopped.");

		/// <summary>The bits a second that keep a film of so many seconds under a size.</summary>
		public static int KilobitsFor(float seconds, int megabytes) => Mathf.Max(100, (int)(megabytes * Aim * 8000f / Mathf.Max(1f, seconds)));

		private void OnPlayMode(PlayModeStateChange change) => Stop();

		private void Tick()
		{
			try
			{
				if (step == 0)
				{
					Draw();
				}
				else if (process.HasExited)
				{
					Next();
				}
				EditorApplication.QueuePlayerLoopUpdate();
			}
			catch (Exception e)
			{
				UnityEngine.Debug.LogException(e);
				End(Said() ?? e.Message);
			}
		}

		private void Draw()
		{
			if (!stage.Stands)
			{
				End("The dungeon was taken away while it was filmed.");
				return;
			}
			float seconds = stage.OnTheWay(frame / (float)format.FramesPerSecond, out float bright);
			if (frame == 0)
			{
				// What is made as it is first seen is there from the first picture on.
				stage.Draw(seconds, target);
			}
			stage.Draw(seconds, target);
			RenderTexture before = RenderTexture.active;
			RenderTexture.active = target;
			image.ReadPixels(new Rect(0f, 0f, format.Width, format.Height), 0, 0, false);
			RenderTexture.active = before;
			image.GetRawTextureData<byte>().CopyTo(raw);
			if (bright < 1f)
			{
				int share = (int)(bright * 256f);
				for (int i = 0; i < raw.Length; i++)
				{
					raw[i] = (byte)(raw[i] * share >> 8);
				}
			}
			process.StandardInput.BaseStream.Write(raw, 0, raw.Length);
			if (++frame >= frames)
			{
				process.StandardInput.Close();
				process.WaitForExit();
				Next();
			}
		}

		private void Next()
		{
			if (process.ExitCode != 0)
			{
				End(Said() ?? $"FFmpeg stopped with {process.ExitCode}.");
				return;
			}
			if (format.Unpacked)
			{
				File.Copy(Rough, output, true);
				End(null);
				return;
			}
			step++;
			if (step > 2)
			{
				End(null);
				return;
			}
			float seconds = frames / (float)format.FramesPerSecond;
			string end = Mathf.Max(0f, seconds - 0.9f).ToString("0.00", CultureInfo.InvariantCulture);
			var words = new List<string>
			{
				"-i", Rough, "-vf", Written() + $"fade=t=in:d=0.6,fade=t=out:st={end}:d=0.9", "-c:v", "libvpx-vp9", "-crf", "31", "-b:v", KilobitsFor(seconds, format.MostMegabytes) + "k", "-row-mt", "1",
				"-threads", Whole(Mathf.Clamp(SystemInfo.processorCount / 3, 1, 8)), "-tile-columns", "2", "-g", "240", "-pix_fmt", "yuv420p", "-an", "-pass", Whole(step), "-passlogfile", Path.Combine(folder, "pass"),
			};
			words.AddRange(step == 1 ? new[] { "-speed", "4", "-f", "null", "-" } : new[] { "-speed", "3", "-f", "webm", output });
			Call(false, words.ToArray());
		}

		/// <summary>The part of FFmpeg's order that writes the caption, from a file, so that no sign in it means anything to FFmpeg.</summary>
		private string Written()
		{
			if (string.IsNullOrEmpty(format.Caption))
			{
				return string.Empty;
			}
			File.WriteAllText(Path.Combine(folder, "caption.txt"), format.Caption);
			// The folder is the one it runs in: a path could hold signs that end the order.
			return $"drawtext=textfile=Temp/DungeonFilm/caption.txt:expansion=none:fontsize={format.Height / 40}:fontcolor=white@0.92:x=(w-tw)/2:y=h-th-{format.Height / 45}:box=1:boxcolor=black@0.45:boxborderw={format.Height / 90},";
		}

		private void Call(bool fed, params string[] words)
		{
			process?.Dispose();
			said = string.Empty;
			var how = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, RedirectStandardInput = fed, RedirectStandardError = true, CreateNoWindow = true };
			foreach (string word in new[] { "-hide_banner", "-loglevel", "error", "-y" })
			{
				how.ArgumentList.Add(word);
			}
			if (!fed)
			{
				// It would read the editor's own input otherwise.
				how.ArgumentList.Add("-nostdin");
			}
			foreach (string word in words)
			{
				how.ArgumentList.Add(word);
			}
			process = new Process { StartInfo = how };
			process.ErrorDataReceived += (_, line) => said = string.IsNullOrWhiteSpace(line.Data) ? said : line.Data;
			process.Start();
			process.BeginErrorReadLine();
		}

		private string Said() => string.IsNullOrEmpty(said) ? null : "FFmpeg: " + said;

		private static string Whole(int number) => number.ToString(CultureInfo.InvariantCulture);

		private void End(string problem)
		{
			if (Current != this)
			{
				return;
			}
			Current = null;
			Problem = problem;
			EditorApplication.update -= Tick;
			AssemblyReloadEvents.beforeAssemblyReload -= Stop;
			EditorApplication.playModeStateChanged -= OnPlayMode;
			try
			{
				if (process != null && !process.HasExited)
				{
					process.Kill();
					process.WaitForExit();
				}
			}
			catch (InvalidOperationException)
			{
				// It never started.
			}
			process?.Dispose();
			process = null;
			UnityEngine.Object.DestroyImmediate(target);
			UnityEngine.Object.DestroyImmediate(image);
			if (Directory.Exists(folder))
			{
				Directory.Delete(folder, true);
			}
			if (problem != null && step == 2 && File.Exists(output))
			{
				// Half a film.
				File.Delete(output);
			}
			Ended?.Invoke(this);
		}
	}
}
#endif
