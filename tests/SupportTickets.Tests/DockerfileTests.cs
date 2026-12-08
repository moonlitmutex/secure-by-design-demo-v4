namespace SupportTickets.Tests;

public class DockerfileTests
{
    private static readonly Version MinimumRuntime = new(10, 0, 15);

    private record FromLine(string Image, string Tag);

    private static string[] Lines()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "SupportTickets", "Dockerfile")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllLines(Path.Combine(dir.FullName, "src", "SupportTickets", "Dockerfile"))
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .ToArray();
    }

    private static List<FromLine> Froms(string[] lines) =>
        lines.Where(l => l.StartsWith("FROM ", StringComparison.OrdinalIgnoreCase))
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1])
            .Select(image =>
            {
                var colon = image.LastIndexOf(':');
                return colon > image.LastIndexOf('/') ? new FromLine(image[..colon], image[(colon + 1)..]) : new FromLine(image, "");
            })
            .ToList();

    // A pinned tag starts with a full major.minor.patch version, such as 10.0.15-noble.
    private static bool IsPinned(string tag) => Version.TryParse(tag.Split('-')[0], out var v) && v.Build >= 0 && tag.Split('-')[0].Count(c => c == '.') == 2;

    [Theory]
    [InlineData("", false)]
    [InlineData("latest", false)]
    [InlineData("10.0", false)]
    [InlineData("10.0-noble", false)]
    [InlineData("10.0.15", true)]
    [InlineData("10.0.15-noble", true)]
    public void Pinned_tag_rule_rejects_floating_tags(string tag, bool expected) =>
        Assert.Equal(expected, IsPinned(tag));

    [Fact]
    public void Every_base_image_is_pinned_to_a_specific_version()
    {
        var froms = Froms(Lines());
        Assert.NotEmpty(froms);
        Assert.All(froms, f => Assert.True(IsPinned(f.Tag), $"{f.Image}:{f.Tag} is not pinned to a full version tag"));
    }

    [Fact]
    public void Runtime_image_includes_the_security_patches()
    {
        var runtime = Froms(Lines()).Last();
        Assert.Equal("mcr.microsoft.com/dotnet/aspnet", runtime.Image);
        Assert.True(Version.TryParse(runtime.Tag.Split('-')[0], out var version), "runtime tag has no version");
        Assert.True(version >= MinimumRuntime && version.Major == 10, $"runtime {version} is older than {MinimumRuntime}");
        Assert.EndsWith("-noble", runtime.Tag);
    }

    [Fact]
    public void Container_runs_as_a_non_root_user()
    {
        var lines = Lines();
        var lastFrom = Array.FindLastIndex(lines, l => l.StartsWith("FROM ", StringComparison.OrdinalIgnoreCase));
        var user = lines.Skip(lastFrom).LastOrDefault(l => l.StartsWith("USER ", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(user);
        var name = user.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1].Split(':')[0];
        Assert.False(name.Equals("root", StringComparison.OrdinalIgnoreCase), "USER is root");
        Assert.NotEqual("0", name);
    }

    [Fact]
    public void Only_port_8080_is_exposed()
    {
        var exposed = Lines().Where(l => l.StartsWith("EXPOSE ", StringComparison.OrdinalIgnoreCase))
            .SelectMany(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)).ToList();
        Assert.Equal(["8080"], exposed);
    }
}
