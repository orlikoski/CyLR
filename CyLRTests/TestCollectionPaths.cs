using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CyLR;
using DotNet.Globbing;
using Xunit;

namespace CyLRTests
{
    public sealed class TestCollectionPaths : IDisposable
    {
        private readonly TempFolder folder = new TempFolder();

        public void Dispose()
        {
            folder.Dispose();
        }

        private List<string> GetPaths(string config, Logger logger = null)
        {
            var arguments = new Arguments(new[] { "-c", folder.Write("config/custom.txt", config) });
            var paths = CollectionPaths.GetPaths(arguments, new List<string>(), false, logger ?? TempFolder.QuietLogger(),
                null, new[] { folder.Combine("data") });
            paths.Sort(StringComparer.Ordinal);
            return paths;
        }

        [Fact]
        public void TestCustomCollectionPaths()
        {
            var expected = new[]
            {
                folder.Write("data/CyLR_Regex_test", ""),
                folder.Write("data/a/CyLR_glob_test", ""),
                folder.Write("data/a/b/CyLR_test.file", "")
            };
            folder.Write("data/unrelated", "");

            var paths = GetPaths(
                "# comment\n\n" +
                $"glob\t**{Path.DirectorySeparatorChar}CyLR_glob_test\n" +
                $"static\t{expected[2].ToUpperInvariant()}\n" +
                $"regex\t^{Regex.Escape(folder.Path)}.*CyLR_[A-Za-z]{{5}}_test$\n");

            Assert.Equal(expected, paths);
        }

        [Fact]
        public void TestCustomCollectionPathsRegExFail()
        {
            folder.Write("data/CyLR_Regex_test", "");
            Assert.Empty(GetPaths("regex\tCyLR_[A-Za-z]{10}_test$\n"));
        }

        [Fact]
        public void TestCustomCollectionPathsForced()
        {
            folder.Write("data/unrelated", "");
            var missing = folder.Combine("data", "not_a_filename___");
            Assert.Equal(new[] { missing }, GetPaths($"force\t{missing}\nforce\t{missing}\n"));
        }

        [Fact]
        public void TestCustomCollectionPathsNoFormatType()
        {
            var file = folder.Write("data/file", "");
            Assert.Empty(GetPaths($"\t{file}\nforce {file}\n"));
        }

        [Fact]
        public void TestMissingCollectionFile()
        {
            var logger = TempFolder.QuietLogger();
            var arguments = new Arguments(new[] { "-c", folder.Combine("does_not_exist.txt") });
            Assert.Throws<FileNotFoundException>(
                () => CollectionPaths.GetPaths(arguments, new List<string>(), false, logger));
            logger.error("still works");
            logger.TearDown();
            logger.TearDown();
        }

        [Fact]
        public void TestBundledConfigIsUsedUnlessOverridden()
        {
            var bundledFile = folder.Write("data/bundled", "");
            var customFile = folder.Write("data/custom", "");
            var executable = folder.Write("cylr", "program");
            BundledConfig.Write(executable, folder.Combine("bundle"), $"static\t{bundledFile}\n", false);
            var bundle = BundledConfig.Read(folder.Combine("bundle"));
            var roots = new[] { folder.Combine("data") };

            Assert.Equal(new[] { bundledFile }, CollectionPaths.GetPaths(
                new Arguments(new string[0]), new List<string>(), false, TempFolder.QuietLogger(), bundle, roots));

            var custom = new Arguments(new[] { "-c", folder.Write("custom.txt", $"static\t{customFile}\n") });
            Assert.Equal(new[] { customFile }, CollectionPaths.GetPaths(
                custom, new List<string>(), false, TempFolder.QuietLogger(), bundle, roots));
        }

        [Fact]
        public void TestUnreadableFolderIsReported()
        {
            var logger = TempFolder.QuietLogger();
            Assert.Empty(GetPaths("regex\t.\n", logger));
            Assert.Contains("1 folders could not be read", logger.logMessages);
        }

        [Fact]
        public void TestFirmlinks()
        {
            var skipped = CollectionPaths.ParseFirmlinks(new[] { "/Users\tUsers", "/usr/local\tusr/local", "" });
            Assert.Equal(new[] { "/System/Volumes/Data/Users", "/System/Volumes/Data/usr/local" }, skipped.Order());
        }

        [Theory]
        [InlineData(@"C:\Users\jane")]
        [InlineData(@"C:\Users\José (Admin) & co")]
        public void TestRemoteDesktopCachePattern(string profile)
        {
            var glob = Glob.Parse(profile + @"\AppData\Local\Microsoft\Terminal Server Client\Cache\**");
            Assert.True(glob.IsMatch(profile + @"\AppData\Local\Microsoft\Terminal Server Client\Cache\Cache0000.bin"));
            Assert.True(glob.IsMatch(profile + @"\AppData\Local\Microsoft\Terminal Server Client\Cache\bcache24.bmc"));
        }
    }
}
