using Nucleus.Serializers;

// Each FishMMO assembly that declares messages or networked types has its own bundle id, so their type ids never collide
// between assemblies. Every peer runs the same build, so the numbers only need to be unique and stable.
[assembly: NetworkBundle(121)]
