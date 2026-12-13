using System.Runtime.CompilerServices;
using System.Text;

namespace CallTrail.Core.Tests.Infrastructure;

/// <summary>
/// Compares output with an expected file stored in a <c>Snapshots</c> folder next to the test file.
/// </summary>
/// <remarks>
/// On a mismatch, or when the snapshot does not exist yet, the actual output is written to
/// <c>&lt;name&gt;.received.&lt;ext&gt;</c> beside the expected file and the test fails.
/// Review the received file and rename it to accept it. Nothing is ever accepted automatically.
/// </remarks>
internal static class SnapshotAssert
{
    private static readonly UTF8Encoding _utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static void Matches(string actual, string snapshotFileName, [CallerFilePath] string callerFilePath = "")
    {
        var testDirectory = Path.GetDirectoryName(callerFilePath)
            ?? throw new InvalidOperationException($"Cannot find the directory of the test file '{callerFilePath}'.");
        var expectedPath = Path.Combine(testDirectory, "Snapshots", snapshotFileName);
        var receivedPath = ReceivedPath(expectedPath);
        var normalizedActual = NormalizeLineEndings(actual);

        if (!File.Exists(expectedPath))
        {
            WriteReceived(receivedPath, normalizedActual);
            Assert.Fail($"No snapshot at '{expectedPath}'. Review '{receivedPath}' and rename it to accept it.");
        }

        var expected = NormalizeLineEndings(File.ReadAllText(expectedPath, _utf8NoBom));
        if (expected == normalizedActual)
        {
            File.Delete(receivedPath);
            return;
        }

        WriteReceived(receivedPath, normalizedActual);
        Assert.Fail(
            $"Output does not match '{expectedPath}'. The actual output is in '{receivedPath}'.\n"
            + DescribeFirstDifference(expected, normalizedActual));
    }

    private static string ReceivedPath(string expectedPath) =>
        Path.Combine(
            Path.GetDirectoryName(expectedPath)!,
            Path.GetFileNameWithoutExtension(expectedPath) + ".received" + Path.GetExtension(expectedPath));

    private static void WriteReceived(string receivedPath, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(receivedPath)!);
        File.WriteAllText(receivedPath, content, _utf8NoBom);
    }

    /// <summary>Git may check snapshot files out with CRLF; renderers always emit LF.</summary>
    private static string NormalizeLineEndings(string text) => text.Replace("\r\n", "\n");

    private static string DescribeFirstDifference(string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var count = Math.Max(expectedLines.Length, actualLines.Length);
        for (var i = 0; i < count; i++)
        {
            var expectedLine = i < expectedLines.Length ? expectedLines[i] : "<missing>";
            var actualLine = i < actualLines.Length ? actualLines[i] : "<missing>";
            if (expectedLine != actualLine)
            {
                return $"First difference at line {i + 1}:\n  expected: {expectedLine}\n  actual:   {actualLine}";
            }
        }

        return "The texts differ only in length.";
    }
}
