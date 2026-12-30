using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CyLR;
using CyLR.upload;
using Renci.SshNet;
using Xunit;

namespace CyLRTests
{
    public sealed class TestUpload : IDisposable
    {
        private readonly TempFolder folder = new TempFolder();

        public void Dispose()
        {
            folder.Dispose();
        }

        private static ConnectionInfo Connect(params string[] extra)
        {
            return SftpUploader.CreateConnectionInfo(
                new Arguments(new[] { "-s", "host:2222", "-u", "user" }.Concat(extra)));
        }

        [Fact]
        public void TestOnlyPostQuantumByDefault()
        {
            var info = Connect("-p", "x");
            Assert.NotEmpty(info.KeyExchangeAlgorithms);
            Assert.All(info.KeyExchangeAlgorithms.Keys, name => Assert.Matches("^(mlkem768|sntrup761)x25519", name));
            Assert.Equal(new[] { "aes256-ctr", "aes256-gcm@openssh.com", "chacha20-poly1305@openssh.com" }, info.Encryptions.Keys.Order());
            Assert.NotEmpty(info.HmacAlgorithms);
            Assert.DoesNotContain(info.HmacAlgorithms.Keys, name => name.Contains("sha1"));
            Assert.Contains("ssh-ed25519", info.HostKeyAlgorithms.Keys);
            Assert.DoesNotContain("ssh-rsa", info.HostKeyAlgorithms.Keys);
        }

        [Fact]
        public void TestLegacySsh()
        {
            var info = Connect("-p", "x", "--legacy-ssh");
            Assert.Contains("curve25519-sha256", info.KeyExchangeAlgorithms.Keys);
            Assert.Contains("ssh-rsa", info.HostKeyAlgorithms.Keys);
        }

        [Fact]
        public void TestPrivateKey()
        {
            string key;
            using (var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                key = folder.Write("key", ecdsa.ExportECPrivateKeyPem());
            }
            Assert.IsType<PrivateKeyAuthenticationMethod>(Assert.Single(Connect("-k", key).AuthenticationMethods));
            Assert.Equal(2, Connect("-k", key, "-p", "x").AuthenticationMethods.Count);
        }

        [Fact]
        public void TestRetries()
        {
            var attempts = 0;
            Assert.True(UploadRunner.Run("test", () => { if (++attempts < 3) throw new IOException(); }, TempFolder.QuietLogger(), TimeSpan.Zero));
            Assert.Equal(3, attempts);

            attempts = 0;
            Assert.False(UploadRunner.Run("test", () => { attempts++; throw new IOException(); }, TempFolder.QuietLogger(), TimeSpan.Zero));
            Assert.Equal(3, attempts);

            attempts = 0;
            Assert.False(UploadRunner.Run("test", () => { attempts++; throw new PermanentUploadException("", null); }, TempFolder.QuietLogger(), TimeSpan.Zero));
            Assert.Equal(1, attempts);
        }

        [Theory]
        [InlineData("", "a.zip")]
        [InlineData("/cases/42/", "cases/42/a.zip")]
        public void TestS3Key(string prefix, string expected)
        {
            Assert.Equal(expected, S3Uploader.GetKey(new Arguments(new[] { "--s3-bucket", "b", "--s3-prefix", prefix, "-of", "a.zip" })));
        }
    }
}
