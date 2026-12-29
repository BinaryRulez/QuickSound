using System;
using QuickSound.Setup;
using Xunit;

namespace QuickSound.Tests
{
    public class UpdaterTests
    {
        const string SampleRelease = @"{
            ""tag_name"": ""v1.2.3"",
            ""html_url"": ""https://github.com/BinaryRulez/QuickSound/releases/tag/v1.2.3"",
            ""draft"": false,
            ""body"": null,
            ""assets"": [
                { ""name"": ""QuickSound-1.2.3.exe"", ""browser_download_url"": ""https://example.invalid/QuickSound-1.2.3.exe"", ""size"": 80000 },
                { ""name"": ""QuickSound.exe"", ""browser_download_url"": ""https://example.invalid/QuickSound.exe"", ""size"": 80000 },
                { ""name"": ""SHA256SUMS.txt"", ""browser_download_url"": ""https://example.invalid/SHA256SUMS.txt"", ""size"": 200 }
            ]
        }";

        [Fact]
        public void Parses_a_github_release()
        {
            GitHubRelease release = Updater.ParseRelease(SampleRelease);
            Assert.Equal("v1.2.3", release.TagName);
            Assert.Equal(new Version(1, 2, 3), release.Version);
            Assert.Equal("https://example.invalid/QuickSound.exe", release.FindAsset("QuickSound.exe").DownloadUrl);
            Assert.NotNull(release.FindAsset("sha256sums.txt"));
            Assert.Null(release.FindAsset("missing.zip"));
        }

        [Theory]
        [InlineData("v1.0.0", 1, 0, 0)]
        [InlineData("1.4.2", 1, 4, 2)]
        [InlineData("V2.0", 2, 0, 0)]
        public void Parses_version_tags(string tag, int major, int minor, int patch)
        {
            Assert.Equal(new Version(major, minor, patch), Updater.ParseVersion(tag));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("latest")]
        public void Rejects_invalid_version_tags(string tag)
        {
            Assert.Null(Updater.ParseVersion(tag));
        }

        [Theory]
        [InlineData("1.0.1", "1.0.0", true)]
        [InlineData("1.1.0", "1.0.9", true)]
        [InlineData("2.0.0", "1.9.9", true)]
        [InlineData("1.0.0", "1.0.0", false)]
        [InlineData("0.9.0", "1.0.0", false)]
        public void Compares_versions(string candidate, string current, bool newer)
        {
            Assert.Equal(newer, Updater.IsNewer(Updater.ParseVersion(candidate), Updater.ParseVersion(current)));
        }

        [Fact]
        public void Finds_a_checksum_in_a_sha256sums_file()
        {
            string sums = "aaaa  QuickSound-1.2.3.exe\r\nBBBB  QuickSound.exe\r\n";
            Assert.Equal("BBBB", Updater.FindChecksum(sums, "QuickSound.exe"));
            Assert.Null(Updater.FindChecksum(sums, "other.exe"));
        }

        [Fact]
        public void Assembly_version_has_three_parts()
        {
            Assert.Matches(@"^\d+\.\d+\.\d+$", AppInfo.VersionText);
        }
    }
}
