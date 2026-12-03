#nullable disable warnings
using System;

namespace Waypoint;

internal sealed class ImportException(string message, int line = -1) : FormatException(message)
{
	public int Line { get; } = line;
}
