using System.Runtime.CompilerServices;

// The editor builds kits and houses from these types; the module's tests check its internals directly.
[assembly: InternalsVisibleTo("FishMMO.Shared.Structures.Editor")]
[assembly: InternalsVisibleTo("FishMMO.Structures.Tests")]
// Tutorial scenes are built from parts of the kit put together for one place only.
[assembly: InternalsVisibleTo("FishMMO.Tutorial.Editor")]
