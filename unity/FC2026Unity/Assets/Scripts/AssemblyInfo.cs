using System.Runtime.CompilerServices;

// If a test loses access to internal types, compare these names with the name fields in
// the two test asmdefs.
[assembly: InternalsVisibleTo("Soccer.EditModeTests")]
[assembly: InternalsVisibleTo("Soccer.PlayMode")]
