using BrixCMS.Open.Extensions;

namespace BrixCMS.Open.Tests;

public class SafePathTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "brix-safepath-root");
    private static readonly string FullRoot = Path.GetFullPath(Root);

    [Theory]
    [InlineData("a.png")]
    [InlineData("sub/a.png")]
    [InlineData("/sub/a.png")]    // a leading separator is treated as relative, not as the filesystem root
    [InlineData("sub/../a.png")]  // ".." that stays inside the root is fine
    public void Resolve_KeepsPathsInsideRoot(string input)
    {
        var result = SafePath.Resolve(Root, input);

        Assert.NotNull(result);
        Assert.StartsWith(FullRoot + Path.DirectorySeparatorChar, result);
    }

    [Theory]
    [InlineData("../a.png")]
    [InlineData("../../canary2.txt")]
    [InlineData("sub/../../a.png")]
    [InlineData("C:/Windows/win.ini")]   // Path.Combine would otherwise drop the root entirely
    [InlineData("C:x")]
    [InlineData("a.png:hidden")]         // NTFS alternate data stream
    [InlineData("../brix-safepath-root-evil/x")] // sibling that merely shares the root's name as a prefix
    public void Resolve_RejectsPathsThatEscape(string input) =>
        Assert.Null(SafePath.Resolve(Root, input));

    [Fact]
    public void Resolve_RejectsEscapeSpreadAcrossSegments() =>
        Assert.Null(SafePath.Resolve(Root, "..", "..", "x"));

    [Fact]
    public void Resolve_RejectsBackslashTraversalOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return; // '\' is an ordinary file-name character elsewhere
        Assert.Null(SafePath.Resolve(Root, "..\\..\\a.png"));
    }

    [Fact]
    public void Resolve_AllowsTheRootItself() =>
        Assert.Equal(FullRoot, SafePath.Resolve(Root, ""));

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("sub/..")]
    public void ResolveEntry_RejectsTheRootItself(string input) =>
        Assert.Null(SafePath.ResolveEntry(Root, input));

    [Fact]
    public void ResolveEntry_AcceptsChildren() =>
        Assert.Equal(Path.Combine(FullRoot, "folder"), SafePath.ResolveEntry(Root, "folder"));
}
