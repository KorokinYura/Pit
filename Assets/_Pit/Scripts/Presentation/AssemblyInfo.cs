using System.Runtime.CompilerServices;

// DrawnSlotsTests compares the two assemblies' answers to which equipment slots are drawn.
[assembly: InternalsVisibleTo("Pit.Tests.EditMode")]
// The pictures of pressed grass (PlantShaderTests, MeadowPictureTests) put stamps of their own into the shader's buffer.
[assembly: InternalsVisibleTo("Pit.Tests.PlayMode")]
