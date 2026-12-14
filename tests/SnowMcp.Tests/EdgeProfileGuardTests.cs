using SnowMcp.Core.Edge;

namespace SnowMcp.Tests;

public sealed class EdgeProfileGuardTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-guard-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private string Data => Path.Combine(_dir, "SnowMcpData");

    [Fact]
    public void Refuses_other_folders()
    {
        Assert.True(EdgeProfileGuard.IsServiceProfile(Path.Combine(Data, "EdgeProfile"), Data));
        Assert.True(EdgeProfileGuard.IsServiceProfile(Path.Combine(Data, "EdgeProfile") + Path.DirectorySeparatorChar, Data));
        Assert.False(EdgeProfileGuard.IsServiceProfile(Data, Data));
        Assert.False(EdgeProfileGuard.IsServiceProfile(Path.Combine(Data, "logs"), Data));
        Assert.False(EdgeProfileGuard.IsServiceProfile(Path.Combine(Data, "x", "EdgeProfile"), Data));
        Assert.False(EdgeProfileGuard.IsServiceProfile(Path.Combine(_dir, "Microsoft", "Edge", "User Data"), Data));
        Assert.False(EdgeProfileGuard.IsServiceProfile(Path.Combine(Data, "EdgeProfile", ".."), Data));
        Assert.False(EdgeProfileGuard.IsServiceProfile(Path.Combine(Path.GetPathRoot(_dir)!, "EdgeProfile"), Path.GetPathRoot(_dir)!));
        Assert.False(EdgeProfileGuard.IsServiceProfile("", Data));
    }

    [Fact]
    public async Task Deletes_the_folder_and_accepts_a_missing_one()
    {
        var profile = Path.Combine(Data, "EdgeProfile");
        Directory.CreateDirectory(Path.Combine(profile, "Default"));
        File.WriteAllText(Path.Combine(profile, "Default", "Cookies"), "x");

        await EdgeProfileGuard.DeleteAsync(profile, TimeProvider.System);
        Assert.False(Directory.Exists(profile));
        await EdgeProfileGuard.DeleteAsync(profile, TimeProvider.System);
        Assert.True(Directory.Exists(Data));
    }

    [Fact]
    public async Task Link_is_removed_without_touching_its_target()
    {
        var target = Path.Combine(_dir, "elsewhere");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "keep.txt"), "x");
        Directory.CreateDirectory(Data);
        var profile = Path.Combine(Data, "EdgeProfile");
        try
        {
            Directory.CreateSymbolicLink(profile, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Symbolic links need developer mode or admin rights here.");
        }

        await EdgeProfileGuard.DeleteAsync(profile, TimeProvider.System);

        Assert.False(Directory.Exists(profile));
        Assert.True(File.Exists(Path.Combine(target, "keep.txt")));
    }
}
