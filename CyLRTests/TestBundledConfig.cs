using System;
using System.IO;
using System.Linq;
using CyLR;
using Xunit;

namespace CyLRTests
{
    public sealed class TestBundledConfig : IDisposable
    {
        private readonly TempFolder folder = new TempFolder();

        public void Dispose()
        {
            folder.Dispose();
        }

        private string CreateBundle(string config, bool collectDefaults)
        {
            var output = folder.Combine("bundle");
            BundledConfig.Write(folder.Write("cylr", new string('x', 200000)), output, config, collectDefaults);
            return output;
        }

        [Theory]
        [InlineData("static\tC:\\Users\\José\n", true)]
        [InlineData("", false)]
        public void TestRoundtrip(string config, bool collectDefaults)
        {
            var bundle = BundledConfig.Read(CreateBundle(config, collectDefaults));
            Assert.Equal(config, bundle.Config);
            Assert.Equal(collectDefaults, bundle.CollectDefaults);
        }

        [Fact]
        public void TestExecutableWithoutConfig()
        {
            Assert.Null(BundledConfig.Read(folder.Write("plain", "program")));
            Assert.Null(BundledConfig.Read(folder.Write("empty", "")));
        }

        [Fact]
        public void TestReplacesExistingConfig()
        {
            var first = CreateBundle("a much longer first config", true);
            var second = folder.Combine("second");
            BundledConfig.Write(first, second, "new", false);
            Assert.Equal("new", BundledConfig.Read(second).Config);
            Assert.True(new FileInfo(second).Length < new FileInfo(first).Length);
        }

        [Fact]
        public void TestSignedAfterwards()
        {
            var bundle = CreateBundle("config", true);
            using (var file = File.Open(bundle, FileMode.Append)) file.Write(new byte[10000]);
            Assert.Equal("config", BundledConfig.Read(bundle).Config);
        }

        [Fact]
        public void TestDamagedConfigIsRejected()
        {
            var bundle = CreateBundle("config", true);
            var bytes = File.ReadAllBytes(bundle);
            bytes[200000] ^= 1;
            File.WriteAllBytes(bundle, bytes);
            Assert.Throws<InvalidDataException>(() => BundledConfig.Read(bundle));
        }
    }
}
