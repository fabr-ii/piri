using System;
using Piri.Core;

namespace Piri.Core.Tests;

public class UpdateTests
{
    private const string Json = """
    {
      "tag_name": "v0.2.17",
      "draft": false,
      "prerelease": false,
      "body": "Sprechblase liegt jetzt über der PC-Anzeige statt darunter\n\nmehr Text",
      "assets": [
        { "name": "irgendwas.txt", "browser_download_url": "https://example.com/a.txt" },
        { "name": "Piri-win-x64.zip", "browser_download_url": "https://example.com/Piri-win-x64.zip" }
      ]
    }
    """;

    [Fact]
    public void ParsesLatestRelease()
    {
        var r = Updates.ParseLatest(Json)!;
        Assert.Equal(new Version(0, 2, 17), r.Version);
        Assert.Equal("https://example.com/Piri-win-x64.zip", r.ZipUrl);
        Assert.Equal("Sprechblase liegt jetzt über der PC-Anzeige statt darunter", r.Notes);
    }

    [Fact]
    public void IgnoresReleaseWithoutZipOrPrerelease()
    {
        Assert.Null(Updates.ParseLatest("""{"tag_name":"v1.0.0","assets":[]}"""));
        Assert.Null(Updates.ParseLatest("""{"tag_name":"v1.0.0","prerelease":true,"assets":[{"name":"Piri-win-x64.zip","browser_download_url":"x"}]}"""));
        Assert.Null(Updates.ParseLatest("""{"tag_name":"latest","assets":[{"name":"Piri-win-x64.zip","browser_download_url":"x"}]}"""));
    }

    [Theory]
    [InlineData("0.2.18", "0.2.17.0", true)]
    [InlineData("0.2.17", "0.2.17.0", false)]
    [InlineData("0.2.9", "0.2.10", false)]
    [InlineData("0.2.1", "0.1.0", true)]
    public void ComparesVersions(string latest, string current, bool newer) =>
        Assert.Equal(newer, Updates.IsNewer(Version.Parse(latest), Version.Parse(current)));

    [Fact]
    public void ShortensLongNotes()
    {
        var notes = Updates.ShortNotes("- " + new string('a', 300));
        Assert.Equal(110, notes.Length);
        Assert.EndsWith("…", notes);
    }
}
