using System.Runtime.CompilerServices;

// Tests set up hands and phases directly; nothing else may bypass MatchEngine.
[assembly: InternalsVisibleTo("Hexoria.Tests.EditMode")]
[assembly: InternalsVisibleTo("Hexoria.Tests.PlayMode")]
