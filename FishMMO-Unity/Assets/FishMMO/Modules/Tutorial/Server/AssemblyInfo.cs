using System.Runtime.CompilerServices;

// The module's tests check its internals directly.
[assembly: InternalsVisibleTo("FishMMO.Tutorial.Tests")]

// The content builder writes its asset.
[assembly: InternalsVisibleTo("FishMMO.Tutorial.Content.Editor")]
