using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using FishMMO.KCCPatch;
using NUnit.Framework;

namespace FishMMO.UnitTests.KCC
{
	/// <summary>
	/// FishMMO's KCC patch: it rebuilds FishMMO's files exactly from the original, carries no line of the original (a line
	/// FishMMO changed a little is copied and edited), makes FishMMO's generated files outside KCC's folder from the
	/// package's scripts, refuses another version, tells missing, updated and locally edited files apart, and the
	/// committed patch matches the working copy (a KCC change without a rebuilt patch fails here).
	/// </summary>
	[TestFixture]
	public class KccPatchTests
	{
		private string root;

		[SetUp]
		public void SetUp()
		{
			root = Path.Combine(Path.GetTempPath(), "KccPatchTests-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(root);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(root))
			{
				Directory.Delete(root, true);
			}
		}

		private static readonly (string Path, string From, bool Whole)[] Outputs =
		{
			("Core/Motor.cs", "Core/Motor.cs", false),
			("Core/MotorState.cs", "Core/Motor.cs", false),
			// A file of FishMMO's own, with no original.
			("Core/Own.asmref", null, false),
			("Docs.zip", "Docs.zip", true),
			// A file FishMMO uses from a sample folder: kept when the samples go.
			("Walkthrough/Clip.fbx", "Walkthrough/Clip.fbx", true),
		};

		private const string Bom = "\uFEFF";

		/// <summary>
		/// The "original" in package order (null: a folder): BOM, CRLF, four-space indentation, as the Asset Store package
		/// ships, with sample folders that do not compile against FishMMO's changes.
		/// </summary>
		private static readonly List<(string Path, byte[] Bytes)> Original = new List<(string, byte[])>
		{
			("Core", null),
			("Core/Motor.cs", Encoding.UTF8.GetBytes(Bom + string.Join("\r\n", new[]
			{
				"using UnityEngine;",
				"",
				"namespace Example",
				"{",
				"    public struct MotorState",
				"    {",
				"        public Vector3 Position;",
				"        public Quaternion Rotation;",
				"    }",
				"",
				"    public class Motor : MonoBehaviour",
				"    {",
				"        public float MaxStableSlopeAngle = 60f;",
				"        private void Update()",
				"        {",
				"            Step(Time.deltaTime);",
				"        }",
				"    }",
				"}",
				"",
			}))),
			("Docs.zip", new byte[] { 0x50, 0x4B, 3, 4, 1, 2, 3 }),
			("Walkthrough", null),
			("Walkthrough/Clip.fbx", new byte[] { 0x4B, 0x61, 0x79, 0x64, 9 }),
			("Walkthrough/Player.cs", Encoding.UTF8.GetBytes("class Player : ICharacterController {}")),
			("Examples", null),
			("Examples/Scripts/Example.cs", Encoding.UTF8.GetBytes("class Example : ICharacterController {}")),
		};

		private static byte[] OriginalFile(string path) => Original.First(o => o.Path == path).Bytes;

		/// <summary>The .meta the package gives an asset (a folder too).</summary>
		private static string PackageMeta(string path) =>
			$"fileFormatVersion: 2\nguid: {Original.FindIndex(o => o.Path == path) + 1:x32}\nDefaultImporter:\n  userData: \n";

		/// <summary>
		/// FishMMO's copy: tabs, LF, an edit, a new line, the state moved out, one line only re-indented, one with trailing
		/// spaces; its own file; its clip settings in the clip's .meta.
		/// </summary>
		private static readonly Dictionary<string, string> Ours = new Dictionary<string, string>
		{
			["Core/Motor.cs"] = Bom + string.Join("\n", new[]
			{
				"using UnityEngine;",
				"",
				"namespace Example",
				"{",
				"\tpublic class Motor : MonoBehaviour",
				"\t{",
				"\t\tpublic float MaxStableSlopeAngle = 55f; // FISHMMO EDIT",
				"\t\tprivate void Update()",
				"\t\t{",
				"\t\t\t\t\tStep(Time.deltaTime);   ",
				"\t\t\tFishMMOHook();",
				"\t\t}",
				"\t}",
				"}",
				"",
			}),
			["Core/MotorState.cs"] = Bom + string.Join("\r\n", new[]
			{
				"using UnityEngine;",
				"",
				"namespace Example",
				"{",
				"    public struct MotorState",
				"    {",
				"        public Vector3 Position;",
				"        public Quaternion Rotation;",
				"        public uint Tick;",
				"    }",
				"}",
				"",
			}),
			["Core/Own.asmref"] = "{\n    \"reference\": \"GUID:0123456789abcdef0123456789abcdef\"\n}\n",
			["Core.meta"] = PackageMeta("Core"),
			["Core/Motor.cs.meta"] = PackageMeta("Core/Motor.cs"),
			["Core/MotorState.cs.meta"] = "fileFormatVersion: 2\nguid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\nDefaultImporter:\n  userData: \n",
			["Core/Own.asmref.meta"] = "fileFormatVersion: 2\nguid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\nAssemblyDefinitionReferenceImporter:\n  userData: \n",
			["Docs.zip.meta"] = PackageMeta("Docs.zip"),
			["Walkthrough/Clip.fbx.meta"] = PackageMeta("Walkthrough/Clip.fbx").Replace("DefaultImporter:", "ModelImporter:\n  loopTime: 0"),
		};

		/// <summary>Every file of FishMMO's copy: <see cref="Ours"/> and the originals it copies whole.</summary>
		private static readonly string[] OurFiles = Ours.Keys.Concat(new[] { "Docs.zip", "Walkthrough/Clip.fbx" }).ToArray();

		private string WriteOurs()
		{
			string install = Path.Combine(root, "Install");
			foreach (KeyValuePair<string, string> file in Ours)
			{
				Write(install, file.Key, Encoding.UTF8.GetBytes(file.Value));
			}
			Write(install, "Docs.zip", OriginalFile("Docs.zip"));
			Write(install, "Walkthrough/Clip.fbx", OriginalFile("Walkthrough/Clip.fbx"));
			return install;
		}

		/// <summary>The package as Unity imports it into <paramref name="folder"/>: every asset with its .meta.</summary>
		private static void WriteImported(string folder, List<(string Path, byte[] Bytes)> files)
		{
			foreach ((string path, byte[] bytes) in files)
			{
				if (bytes == null)
				{
					Directory.CreateDirectory(Path.Combine(folder, path));
				}
				else
				{
					Write(folder, path, bytes);
				}
				Write(folder, path + ".meta", Encoding.UTF8.GetBytes(PackageMeta(path)));
			}
		}

		private static void Write(string folder, string path, byte[] bytes)
		{
			string full = Path.Combine(folder, path);
			Directory.CreateDirectory(Path.GetDirectoryName(full));
			File.WriteAllBytes(full, bytes);
		}

		/// <summary>A .unitypackage holding <paramref name="files"/>: gzipped tar, a GUID folder per asset with "pathname", "asset" (not for a folder) and "asset.meta".</summary>
		private string WritePackage(List<(string Path, byte[] Bytes)> files)
		{
			string package = Path.Combine(root, "Example.unitypackage");
			using (FileStream file = File.Create(package))
			using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
			{
				int n = 0;
				foreach ((string path, byte[] bytes) in files)
				{
					string guid = (++n).ToString("x32");
					WriteTarEntry(gzip, guid + "/pathname", Encoding.UTF8.GetBytes($"{KccPatch.PackageRoot}/{path}\n00"));
					if (bytes != null)
					{
						WriteTarEntry(gzip, guid + "/asset", bytes);
					}
					WriteTarEntry(gzip, guid + "/asset.meta", Encoding.UTF8.GetBytes(PackageMeta(path)));
				}
				gzip.Write(new byte[1024], 0, 1024);
			}
			return package;
		}

		private static void WriteTarEntry(Stream stream, string name, byte[] data)
		{
			var header = new byte[512];
			Encoding.ASCII.GetBytes(name).CopyTo(header, 0);
			Encoding.ASCII.GetBytes(Convert.ToString(data.Length, 8).PadLeft(11, '0')).CopyTo(header, 124);
			header[156] = (byte)'0';
			stream.Write(header, 0, 512);
			stream.Write(data, 0, data.Length);
			int pad = (512 - data.Length % 512) % 512;
			stream.Write(new byte[pad], 0, pad);
		}

		private static void AssertSameFiles(string expected, string actual)
		{
			foreach (string path in OurFiles)
			{
				CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(expected, path)), File.ReadAllBytes(Path.Combine(actual, path)), path);
			}
		}

		[Test]
		public void APatch_RebuildsOurFilesExactly_FromThePackage()
		{
			string install = WriteOurs();
			string package = WritePackage(Original);
			KccPatchFile patch = KccPatch.Build(KccSource.Open(package), install, "1.0", Outputs);
			string patchPath = Path.Combine(root, "Example.kccpatch");
			patch.Save(patchPath);

			string fresh = Path.Combine(root, "Fresh");
			ApplyResult result = KccPatch.Apply(KccPatchFile.Load(patchPath), KccSource.Open(package), fresh);

			CollectionAssert.AreEquivalent(OurFiles, patch.Entries.Select(e => e.Path), "every file, its .meta and its folder's .meta");
			Assert.AreEqual(OurFiles.Length, result.Written.Count);
			AssertSameFiles(install, fresh);
			Assert.AreEqual(KccStatus.UpToDate, KccPatch.Check(patch, fresh, out _));
			Assert.AreEqual(0, KccPatch.Apply(patch, KccSource.Open(package), fresh).Written.Count, "a second apply writes nothing");
		}

		/// <summary>A .meta FishMMO left alone is the package's, copied whole; one FishMMO changed is copied line by line; its own files have no original.</summary>
		[Test]
		public void Metas_AreCopiedWhole_OrPatchedLikeSources()
		{
			KccPatchFile patch = KccPatch.Build(KccSource.Open(WritePackage(Original)), WriteOurs(), "1.0", Outputs);
			KccPatchFile.Entry Entry(string path) => patch.Entries.Single(e => e.Path == path);

			Assert.IsTrue(Entry("Core.meta").Whole);
			Assert.IsTrue(Entry("Docs.zip.meta").Whole);
			Assert.IsTrue(Entry("Core/Motor.cs.meta").Whole);
			Assert.IsFalse(Entry("Walkthrough/Clip.fbx.meta").Whole);
			Assert.AreEqual("Walkthrough/Clip.fbx.meta", Entry("Walkthrough/Clip.fbx.meta").From);
			Assert.AreEqual("Core/Motor.cs.meta", Entry("Core/MotorState.cs.meta").From, "a file split out takes its original's .meta lines");
			Assert.IsNull(Entry("Core/Own.asmref").From);
			Assert.IsNull(Entry("Core/Own.asmref.meta").From);
		}

		[Test]
		public void APatch_FromAnImportedFolder_IsTheSame()
		{
			string install = WriteOurs();
			string folder = Path.Combine(root, "Imported");
			WriteImported(folder, Original);
			string fromPackage = KccPatch.Build(KccSource.Open(WritePackage(Original)), install, "1.0", Outputs).Write();
			string fromFolder = KccPatch.Build(KccSource.Open(folder), install, "1.0", Outputs).Write();
			Assert.AreEqual(fromPackage, fromFolder);
		}

		/// <summary>
		/// The package imported the usual way, into the folder FishMMO's copy goes in: the patch is applied there, from that
		/// very folder, and the samples (which do not compile against FishMMO's changes) go, except what FishMMO uses.
		/// </summary>
		[Test]
		public void AnImportedPackage_IsPatchedInPlace_AndItsSamplesGo()
		{
			KccPatchFile patch = KccPatch.Build(KccSource.Open(WritePackage(Original)), WriteOurs(), "1.0", Outputs);
			string imported = Path.Combine(root, "Project", "Assets", "KinematicCharacterController");
			WriteImported(imported, Original);
			Assert.AreEqual(KccStatus.Missing, KccPatch.Check(patch, imported, out _), "imported but never patched");

			ApplyResult result = KccPatch.Apply(patch, KccSource.Open(imported), imported);

			AssertSameFiles(Path.Combine(root, "Install"), imported);
			Assert.AreEqual(KccStatus.UpToDate, KccPatch.Check(patch, imported, out _));
			Assert.IsFalse(Directory.Exists(Path.Combine(imported, "Examples")));
			Assert.IsFalse(File.Exists(Path.Combine(imported, "Examples.meta")));
			Assert.IsFalse(File.Exists(Path.Combine(imported, "Walkthrough", "Player.cs")));
			Assert.IsTrue(File.Exists(Path.Combine(imported, "Walkthrough", "Clip.fbx")));
			Assert.IsTrue(File.Exists(Path.Combine(imported, "Walkthrough.meta")), "a folder that keeps a file keeps its .meta");
			CollectionAssert.Contains(result.Removed, "Examples/Scripts/Example.cs");
			CollectionAssert.Contains(result.Removed, "Walkthrough/Player.cs.meta");
		}

		/// <summary>
		/// Every line of an original, even re-indented or with other trailing whitespace, is copied, never written into the
		/// patch. (A file of FishMMO's own has no original, so all its lines are its own.)
		/// </summary>
		[Test]
		public void APatch_CarriesNoLineOfTheOriginal()
		{
			KccPatchFile patch = KccPatch.Build(KccSource.Open(WritePackage(Original)), WriteOurs(), "1.0", Outputs);
			var originalLines = new HashSet<string>(Original.Where(o => o.Bytes != null)
				.SelectMany(o => new[] { Encoding.UTF8.GetString(o.Bytes), PackageMeta(o.Path) })
				.SelectMany(text => text.TrimStart('\uFEFF').Replace("\r", "").Split('\n'))
				.Select(l => l.Trim()).Where(l => l.Length > 0));
			string[] literal = patch.Entries.Where(e => e.From != null).SelectMany(e => e.Ops).Where(o => o.Literal != null).SelectMany(o => o.Literal).ToArray();
			CollectionAssert.IsNotEmpty(literal);
			foreach (string line in literal)
			{
				Assert.IsFalse(originalLines.Contains(line.Trim()), $"the patch writes out the original's line '{line.Trim()}'");
			}
			// The line FishMMO changed a little is the original's, edited: only FishMMO's characters are in the patch.
			KccPatchFile.Op edited = patch.Entries.Single(e => e.Path == "Core/Motor.cs").Ops.Single(o => o.Edit != null);
			StringAssert.Contains("+", edited.Edit);
			StringAssert.Contains("FISHMMO EDIT", edited.Edit);
			StringAssert.DoesNotContain("MaxStableSlopeAngle", edited.Edit);
			StringAssert.Contains("public uint Tick;", string.Join("\n", literal));
			StringAssert.Contains("loopTime: 0", string.Join("\n", literal));
			Assert.IsTrue(patch.Entries.SelectMany(e => e.Ops).Any(o => o.Indent != null && o.Trail.Length > 0), "the re-indented line with trailing spaces is a copy");
		}

		[Test]
		public void AnotherVersionOfTheOriginal_IsRefused()
		{
			KccPatchFile patch = KccPatch.Build(KccSource.Open(WritePackage(Original)), WriteOurs(), "1.0", Outputs);
			var changed = Original.Select(o => o.Path == "Core/Motor.cs"
				? (o.Path, Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(o.Bytes).Replace("60f", "61f")))
				: o).ToList();
			var e = Assert.Throws<KccPatchException>(() => KccPatch.Apply(patch, KccSource.Open(WritePackage(changed)), Path.Combine(root, "Fresh")));
			StringAssert.Contains("not the file the patch was made from", e.Message);
			StringAssert.Contains("Kinematic Character Controller 1.0", e.Message);
			Assert.IsFalse(Directory.Exists(Path.Combine(root, "Fresh", "Core")), "nothing is written when a source is wrong");
		}

		[Test]
		public void Status_TellsMissingUpdatedAndEditedApart()
		{
			string install = WriteOurs();
			string package = WritePackage(Original);
			KccPatchFile patch = KccPatch.Build(KccSource.Open(package), install, "1.0", Outputs);
			string fresh = Path.Combine(root, "Fresh");

			Assert.AreEqual(KccStatus.Missing, KccPatch.Check(patch, fresh, out _));
			KccPatch.Apply(patch, KccSource.Open(package), fresh);
			Assert.AreEqual(KccStatus.UpToDate, KccPatch.Check(patch, fresh, out _));

			// A maintainer's edit the patch does not hold.
			string motor = Path.Combine(fresh, "Core/Motor.cs");
			File.AppendAllText(motor, "// local\n");
			Assert.AreEqual(KccStatus.EditedLocally, KccPatch.Check(patch, fresh, out List<string> edited));
			CollectionAssert.AreEqual(new[] { "Core/Motor.cs" }, edited);

			// A pull brought a newer patch: the files are still what the last apply wrote.
			KccPatch.Apply(patch, KccSource.Open(package), fresh);
			File.AppendAllText(Path.Combine(install, "Core/Motor.cs"), "// newer\n");
			KccPatchFile newer = KccPatch.Build(KccSource.Open(package), install, "1.0", Outputs);
			Assert.AreEqual(KccStatus.PatchUpdated, KccPatch.Check(newer, fresh, out _));
			KccPatch.Apply(newer, KccSource.Open(package), fresh);
			Assert.AreEqual(KccStatus.UpToDate, KccPatch.Check(newer, fresh, out _));
		}

		[Test]
		public void ADamagedPatch_IsRefused()
		{
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("not a patch\n"));
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 99\n"));
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 1\nfile a\nfrom a\n"));
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 1\nfile a\nfrom -\nsha256 00\nwhole\nend\n"), "a whole copy needs an original");
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 1\ncopy 0 1\n"));
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 1\nfile a\nfrom a\nedit 0 - - =1\n"), "an edit needs format 2");
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 1\ngenerate Assets/a.cs\n"), "a generated file needs format 2");
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 2\ngenerate Assets/../../a.cs\n"), "a generated file stays in the project's Assets");
			Assert.Throws<KccPatchException>(() => KccPatchFile.Parse("FISHMMO-KCC-PATCH 2\ngenerate /etc/a\n"));
			Assert.Throws<KccPatchException>(() => KccPatch.ApplyEdit("abc", "=4"));
			Assert.Throws<KccPatchException>(() => KccPatch.ApplyEdit("abc", "=2"));
			Assert.Throws<KccPatchException>(() => KccPatch.ApplyEdit("abc", "=3 +5:ab"));
			Assert.Throws<KccPatchException>(() => KccPatch.ApplyEdit("abc", "=1-2"));
		}

		/// <summary>A patch of the first format (no generated files, no edits) is still read and applied.</summary>
		[Test]
		public void AFormatOnePatch_IsStillRead()
		{
			string install = WriteOurs();
			string package = WritePackage(Original);
			KccPatchFile patch = KccPatch.Build(KccSource.Open(package), install, "1.0", Outputs);
			// The same patch without its edits: each edited line written out, as the first format held it.
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				for (int i = 0; i < entry.Ops.Count; ++i)
				{
					KccPatchFile.Op op = entry.Ops[i];
					if (op.Edit != null)
					{
						string from = Encoding.UTF8.GetString(OriginalFile(op.Source ?? entry.From)).TrimStart('\uFEFF').Split('\n')[op.Start].Trim(' ', '\t', '\r');
						entry.Ops[i] = new KccPatchFile.Op { Literal = new[] { op.Indent + KccPatch.ApplyEdit(from, op.Edit) + op.Trail } };
					}
				}
			}
			string text = patch.Write();
			StringAssert.StartsWith("FISHMMO-KCC-PATCH 1\n", text, "a patch without the newer steps is written as format 1");

			string fresh = Path.Combine(root, "Fresh");
			KccPatch.Apply(KccPatchFile.Parse(text), KccSource.Open(package), fresh);
			AssertSameFiles(install, fresh);
		}

		[Test]
		public void AnEdit_MakesItsLine()
		{
			var random = new Random(7);
			const string alphabet = "ab =+-:0123456789\tVector3float3";
			string Make(int length)
			{
				var text = new StringBuilder();
				for (int i = 0; i < length; ++i)
				{
					text.Append(alphabet[random.Next(alphabet.Length)]);
				}
				return text.ToString();
			}
			for (int n = 0; n < 2000; ++n)
			{
				string from = Make(random.Next(0, 40));
				string to = random.Next(3) == 0 ? Make(random.Next(0, 40)) : from.Replace("Vector3", "float3").Insert(random.Next(from.Length + 1), Make(random.Next(0, 6)));
				string edit = KccPatch.EditScript(from, to, out int kept);
				Assert.AreEqual(to, KccPatch.ApplyEdit(from, edit), $"'{from}' -> '{to}' by '{edit}'");
				Assert.LessOrEqual(kept, Math.Min(from.Length, to.Length));
			}
			Assert.AreEqual("=7 -6 +5:float =11", KccPatch.EditScript("public Vector3 Position;", "public float3 Position;", out _));
		}

		/// <summary>
		/// A file of FishMMO's own outside KCC's folder, made from the package's scripts: runs copied, a line FishMMO changed
		/// a little copied and edited, lines from two scripts, its .meta FishMMO's own. An apply writes it into the project
		/// (only into a project), and its status counts like KCC's files.
		/// </summary>
		[Test]
		public void AGeneratedFile_IsMadeFromThePackagesScripts_IntoTheProject()
		{
			string project = Path.Combine(root, "Project");
			string install = Path.Combine(project, KccPatch.InstallRoot);
			foreach (KeyValuePair<string, string> file in Ours)
			{
				Write(install, file.Key, Encoding.UTF8.GetBytes(file.Value));
			}
			Write(install, "Docs.zip", OriginalFile("Docs.zip"));
			Write(install, "Walkthrough/Clip.fbx", OriginalFile("Walkthrough/Clip.fbx"));
			const string generated = "Assets/Own/Kernel.cs";
			string kernel = string.Join("\n", new[]
			{
				"using Unity.Mathematics;",
				"",
				"namespace Example",
				"{",
				"	public struct KernelState",
				"	{",
				"		public float3 Position;",
				"		public quaternion Rotation;",
				"	}",
				"",
				"	class Example : ICharacterController {}",
				"}",
				"",
			});
			const string kernelMeta = "fileFormatVersion: 2\nguid: cccccccccccccccccccccccccccccccc\nMonoImporter:\n  serializedVersion: 2\n";
			Write(project, generated, Encoding.UTF8.GetBytes(kernel));
			Write(project, generated + ".meta", Encoding.UTF8.GetBytes(kernelMeta));
			string package = WritePackage(Original);

			KccPatchFile patch = KccPatch.Build(KccSource.Open(package), install, "1.0", Outputs, new[] { generated });
			string text = patch.Write();
			StringAssert.StartsWith("FISHMMO-KCC-PATCH 2\n", text);
			StringAssert.Contains("generate " + generated + "\n", text);
			KccPatchFile.Entry entry = patch.Entries.Single(e => e.Path == generated);
			Assert.IsTrue(entry.Project);
			Assert.IsNull(entry.From);
			CollectionAssert.IsSupersetOf(entry.Ops.Select(o => o.Source).Distinct().ToArray(), new[] { "Core/Motor.cs", "Examples/Scripts/Example.cs" });
			Assert.IsTrue(entry.Ops.Any(o => o.Edit != null), "'public float3 Position;' is the original's line, edited");
			Assert.IsFalse(entry.Ops.Where(o => o.Literal != null).SelectMany(o => o.Literal).Any(l => l.Contains("Position") || l.Contains("ICharacterController")));
			Assert.IsTrue(patch.Entries.Single(e => e.Path == generated + ".meta").Project);

			string fresh = Path.Combine(root, "Fresh");
			string freshInstall = Path.Combine(fresh, KccPatch.InstallRoot);
			Assert.AreEqual(KccStatus.Missing, KccPatch.Check(KccPatchFile.Parse(text), freshInstall, out _));
			KccPatch.Apply(KccPatchFile.Parse(text), KccSource.Open(package), freshInstall);
			Assert.AreEqual(kernel, File.ReadAllText(Path.Combine(fresh, generated)));
			Assert.AreEqual(kernelMeta, File.ReadAllText(Path.Combine(fresh, generated + ".meta")));
			Assert.AreEqual(KccStatus.UpToDate, KccPatch.Check(patch, freshInstall, out _));

			File.AppendAllText(Path.Combine(fresh, generated), "// local\n");
			Assert.AreEqual(KccStatus.EditedLocally, KccPatch.Check(patch, freshInstall, out List<string> edited));
			CollectionAssert.AreEqual(new[] { generated }, edited);
			File.Delete(Path.Combine(fresh, generated));
			Assert.AreEqual(KccStatus.Missing, KccPatch.Check(patch, freshInstall, out _));

			var e = Assert.Throws<KccPatchException>(() => KccPatch.Apply(patch, KccSource.Open(package), Path.Combine(root, "NotAProject")));
			StringAssert.Contains(KccPatch.InstallRoot, e.Message);
		}

		/// <summary>
		/// The committed patch makes exactly the KCC files in this project. Fails when KCC was changed without
		/// FishMMO &gt; Kinematic Character Controller &gt; Build Patch From Working Copy.
		/// </summary>
		[Test]
		public void TheCommittedPatch_MakesThisProjectsKccFiles()
		{
			string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
			KccPatchFile patch = KccPatchFile.Load(Path.Combine(project, KccPatch.PatchPath));
			KccStatus status = KccPatch.Check(patch, Path.Combine(project, KccPatch.InstallRoot), out List<string> differing);
			Assert.AreEqual(KccStatus.UpToDate, status, string.Join(", ", differing));
		}

		/// <summary>With the Asset Store package on this machine, the committed patch rebuilds this project's KCC files from it.</summary>
		[Test]
		public void TheCommittedPatch_RebuildsThisProjectsKccFiles_FromTheDownload()
		{
			string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
			string package = KccPatch.FindSources(null).FirstOrDefault();
			if (package == null)
			{
				Assert.Ignore("No Kinematic Character Controller package in the Asset Store download cache.");
			}
			KccPatchFile patch = KccPatchFile.Load(Path.Combine(project, KccPatch.PatchPath));
			string installRoot = Path.Combine(project, KccPatch.InstallRoot);
			foreach ((KccPatchFile.Entry entry, byte[] bytes) in KccPatch.BuildOutputs(patch, KccSource.Open(package)))
			{
				CollectionAssert.AreEqual(File.ReadAllBytes(KccPatch.Target(installRoot, entry)), bytes, entry.Path);
			}
		}
	}
}
