using System;

namespace CallTrail.Vsix;

/// <summary>GUIDs from VSCommandTable.vsct. Keep in sync with the vsct file.</summary>
internal static class PackageGuids
{
    public const string CallTrailString = "c1a7b6f1-dbfd-4c84-954a-438d43e0578b";

    public static readonly Guid CallTrail = new(CallTrailString);
}

/// <summary>Command and group IDs from VSCommandTable.vsct. Keep in sync with the vsct file.</summary>
internal static class PackageIds
{
    public const int CodeWindowGroup = 0x0001;

    public const int ShowCallTreeCommand = 0x0100;
}
