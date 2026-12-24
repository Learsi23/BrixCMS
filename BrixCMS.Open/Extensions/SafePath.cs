namespace BrixCMS.Open.Extensions;

/// <summary>
/// Resolves request-supplied relative paths under a fixed root directory. Anything that would
/// land outside the root — "..", absolute paths, drive letters, NTFS alternate data streams —
/// resolves to null. Every filesystem path built from request input must go through here instead
/// of a bare Path.Combine, which silently discards the root when a later segment is rooted.
/// </summary>
public static class SafePath
{
    private static readonly StringComparison Comparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>
    /// Returns the absolute path of <paramref name="segments"/> under <paramref name="root"/>
    /// (the root itself is allowed), or null if the result would escape the root.
    /// </summary>
    public static string? Resolve(string root, params string?[] segments) =>
        ResolveCore(root, segments, allowRoot: true);

    /// <summary>
    /// Like <see cref="Resolve"/>, but the result must be strictly inside the root. Use it when the
    /// path names a file or folder to create, delete or move, so "." can never target the root itself.
    /// </summary>
    public static string? ResolveEntry(string root, params string?[] segments) =>
        ResolveCore(root, segments, allowRoot: false);

    private static string? ResolveCore(string root, string?[] segments, bool allowRoot)
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var combined = fullRoot;

        foreach (var segment in segments)
        {
            if (string.IsNullOrEmpty(segment)) continue;

            // Leading separators would make the segment rooted; ':' covers drive letters ("C:x")
            // and alternate data streams ("file.png:hidden").
            var relative = segment.TrimStart('/', '\\');
            if (relative.Contains(':')) return null;
            combined = Path.Combine(combined, relative);
        }

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(combined));
        if (string.Equals(full, fullRoot, Comparison)) return allowRoot ? full : null;
        return full.StartsWith(fullRoot + Path.DirectorySeparatorChar, Comparison) ? full : null;
    }
}
