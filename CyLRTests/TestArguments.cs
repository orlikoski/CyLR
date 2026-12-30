using System;
using System.IO;
using System.Linq;
using CyLR;
using Xunit;

namespace CyLRTests
{
    public class TestArguments
    {
        [Fact]
        public void TestValidSftp()
        {
            new Arguments(new[] { "-s", "test.server.com", "-u", "username", "-p", "password" });
        }

        [Fact]
        public void TestSftpMissingParams()
        {
            Assert.Throws<ArgumentException>(
                () => { new Arguments(new[] {"-s", "test.server.com", "-u", "username"}); }
                );
            Assert.Throws<ArgumentException>(
                () => { new Arguments(new[] { "-s", "test.server.com", "-p", "password" }); }
                );
            Assert.Throws<ArgumentException>(
                () => { new Arguments(new[] { "-u", "username", "-p", "password" }); }
                );
        }


        [Fact]
        public void TestParseParameterArgs()
        {
            var input_args = new [] {"-s", "127.0.0.1:22", "-u", "username", "-p", "password", "-os", "data",
                "-od", "/sftp", "-of", "host.zip", "-c", "targets.txt", "-zp", "pass", "-zl", "9",
                "mal.exe", "mimi.exe"};
            Arguments args;
            args = new Arguments(input_args);

            Assert.Equal("127.0.0.1:22", args.SFTPServer);
            Assert.Equal("username", args.UserName);
            Assert.Equal("password", args.UserPassword);
            Assert.Equal("data", args.SFTPOutputPath);
            Assert.Equal("/sftp", args.OutputPath);
            Assert.Equal("host.zip", args.OutputFileName);
            Assert.Equal("targets.txt", args.CollectionFilePath);
            Assert.Equal("pass", args.ZipPassword);
            Assert.Equal("9", args.ZipLevel);
            Assert.Contains(Path.GetFullPath("mal.exe"), args.CollectionFiles);
            Assert.Contains(Path.GetFullPath("mimi.exe"), args.CollectionFiles);
        }

        [Fact]
        public void TestValidBoolOptions()
        {
            var args = new Arguments(new [] {"--usnjrnl", "--no-sftpcleanup", "--force-native", "--dry-run"});

            Assert.True(args.DryRun);
            Assert.True(args.ForceNative);
            Assert.True(args.Usnjrnl);
            Assert.False(args.SFTPCleanUp);
        }

        [Fact]
        public void TestInvalidParameter()
        {
            Assert.Throws<ArgumentException>(
                () => { new Arguments(new[] {"-s"}); }
                );
        }

        [Fact]
        public void TestValidMetaOptions()
        {
            new Arguments(new [] {"--help", "--version"});
        }

        [Fact]
        public void TestHelpTopic()
        {
            var args = new Arguments(new [] {"-h", "-u"});
            var helpText = args.GetHelp("-u");
            
            Assert.Equal("SFTP username", helpText);
        }

        [Fact]
        public void TestInvalidHelpTopic()
        {
            var args = new Arguments(new [] {"-h", "-o"});
            var helpText = args.GetHelp("-o");
            
            Assert.Equal("-o is not a valid argument.", helpText);
        }
        
        [Fact]
        public void TestHelpTopics()
        {
            var args = new Arguments(new [] {"-h"});
            var helpText = args.GetHelp("");
            
            // Maintaining the exact help language would prove time consuming
            // Instead check that a string of >50 characters is returned.
            Assert.True(helpText.Length > 50);
        }

        [Fact]
        public void TestNoArguments()
        {
            new Arguments(new [] {""});
        }

        [Theory]
        [InlineData("0")]
        [InlineData("9")]
        public void TestValidZipLevel(string level)
        {
            Assert.Equal(level, new Arguments(new [] {"-zl", level}).ZipLevel);
        }

        [Theory]
        [InlineData("10")]
        [InlineData("-1")]
        [InlineData("fast")]
        [InlineData("")]
        public void TestInvalidZipLevel(string level)
        {
            Assert.Throws<ArgumentException>(() => new Arguments(new [] {"-zl", level}));
        }

        [Fact]
        public void TestUnknownOption()
        {
            Assert.Throws<ArgumentException>(() => new Arguments(new [] {"--no-sftp-cleanup"}));
        }

        [Theory]
        [InlineData("host", "host", 22)]
        [InlineData("host:2222", "host", 2222)]
        [InlineData("2001:db8::1", "2001:db8::1", 22)]
        [InlineData("[2001:db8::1]", "2001:db8::1", 22)]
        [InlineData("[2001:db8::1]:2222", "2001:db8::1", 2222)]
        public void TestParseServer(string server, string host, int port)
        {
            Assert.Equal((host, port), Arguments.ParseServer(server));
        }

        [Theory]
        [InlineData("host:")]
        [InlineData("host:ssh")]
        [InlineData("host:0")]
        [InlineData("host:70000")]
        [InlineData(":22")]
        [InlineData("[::1")]
        public void TestInvalidServer(string server)
        {
            Assert.Throws<ArgumentException>(() => new Arguments(new [] {"-s", server, "-u", "u", "-p", "p"}));
        }

        [Theory]
        [InlineData("a|b\"c*d$e%f^g&h 'i\\")]
        [InlineData("-s")]
        [InlineData("|\"*")]
        public void TestPasswordsAreTakenLiterally(string password)
        {
            var server = new[] {"-s", "host", "-u", "user"};
            Assert.Equal(password, new Arguments(server.Concat(new [] {"-p", password})).UserPassword);

            using (var folder = new TempFolder())
            {
                var file = folder.Write("password", password + "\n");
                Assert.Equal(password, new Arguments(server.Concat(new [] {"-pf", file})).UserPassword);
            }

            Environment.SetEnvironmentVariable("CILR_SFTP_PASSWORD", password);
            try
            {
                Assert.Equal(password, new Arguments(server).UserPassword);
                Assert.False(new Arguments(new string[0]).UseSftp);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CILR_SFTP_PASSWORD", null);
            }
        }

        [Theory]
        [InlineData(ArchiveFormat.Zip, ".zip")]
        [InlineData(ArchiveFormat.Tar, ".tar", "--format", "tar")]
        [InlineData(ArchiveFormat.TarGz, ".tar.gz", "--format", "tar.gz")]
        [InlineData(ArchiveFormat.TarGz, "x.tgz", "-of", "x.tgz")]
        [InlineData(ArchiveFormat.Tar, "x.tar", "-of", "x.tar")]
        [InlineData(ArchiveFormat.Zip, "x.tar", "-of", "x.tar", "--format", "zip")]
        public void TestFormat(ArchiveFormat format, string nameEnd, params string[] input)
        {
            var args = new Arguments(input);
            Assert.Equal(format, args.Format);
            Assert.EndsWith(nameEnd, args.OutputFileName);
        }

        [Theory]
        [InlineData("--format", "rar")]
        [InlineData("--format", "tar", "-zp", "secret")]
        [InlineData("--bundle", "out")]
        [InlineData("-s", "host", "-u", "user", "-k", "missing_key")]
        [InlineData("--s3-region", "eu-west-1")]
        [InlineData("--s3-bucket", "b", "--s3-access-key", "id")]
        [InlineData("--s3-bucket", "b", "--s3-session-token", "token")]
        [InlineData("--s3-bucket", "b", "--s3-endpoint", "nonsense")]
        public void TestInvalidCombinations(params string[] input)
        {
            Assert.Throws<ArgumentException>(() => new Arguments(input));
        }

        [Fact]
        public void TestDepreciatedArgs()
        {
            Assert.Throws<ArgumentException>(
                () => { new Arguments(new [] {"-o"}); }
            );
        }

    }
}