#nullable disable warnings
namespace Waypoint;

internal sealed record ImportLine(int Number, string Text, ImportStatus Status, string Note);
