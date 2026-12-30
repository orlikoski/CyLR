using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using CyLR.archive;
using Xunit;
using ArchiveFile = CyLR.archive.File;

namespace CyLRTests.archive
{
    public class TarArchiveTests
    {
        private static readonly DateTimeOffset Timestamp = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(2));

        private static Dictionary<string, byte[]> Roundtrip(int? gzipLevel, List<SourceReadException> errors, params ArchiveFile[] files)
        {
            var output = new MemoryStream();
            using (var archive = new TarArchive(output, gzipLevel))
            {
                archive.CollectFilesToArchive(files, errors.Add);
            }

            var contents = new Dictionary<string, byte[]>();
            using (var reader = new TarReader(gzipLevel == null ? output : new GZipStream(output, CompressionMode.Decompress)))
            {
                while (reader.GetNextEntry() is TarEntry entry)
                {
                    Assert.Equal(Timestamp.ToUniversalTime(), entry.ModificationTime.ToUniversalTime());
                    var content = new MemoryStream();
                    entry.DataStream?.CopyTo(content);
                    contents.Add(entry.Name, content.ToArray());
                }
            }
            return contents;
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        [InlineData(9)]
        public void TestRoundtrip(int? gzipLevel)
        {
            var errors = new List<SourceReadException>();
            var data = Enumerable.Range(0, 200000).Select(i => (byte)i).ToArray();
            var contents = Roundtrip(gzipLevel, errors,
                new ArchiveFile(@"C:\Users\José\file", new MemoryStream(data), Timestamp),
                new ArchiveFile("/etc/empty", new MemoryStream(), Timestamp));

            Assert.Empty(errors);
            Assert.Equal(data, contents["C/Users/José/file"]);
            Assert.Empty(contents["etc/empty"]);
        }

        [Fact]
        public void TestFilesThatChangeOrFail()
        {
            var errors = new List<SourceReadException>();
            var contents = Roundtrip(null, errors,
                new ArchiveFile("shrunk", new MisreportedStream(10), Timestamp),
                new ArchiveFile("grown", new MisreportedStream(2), Timestamp),
                new ArchiveFile("no size", new MisreportedStream(0), Timestamp),
                new ArchiveFile("last", new MemoryStream(new byte[] { 9 }), Timestamp));

            Assert.Equal(new byte[] { 1, 2, 3, 0, 0, 0, 0, 0, 0, 0 }, contents["shrunk"]);
            Assert.Equal(new byte[] { 1, 2 }, contents["grown"]);
            Assert.Equal(new byte[] { 1, 2, 3 }, contents["no size"]);
            Assert.Equal(new byte[] { 9 }, contents["last"]);
            Assert.Contains("shrunk", Assert.Single(errors).Message);
        }

        /// <summary>Contains 3 bytes but claims another length.</summary>
        private class MisreportedStream : MemoryStream
        {
            public MisreportedStream(long length) : base(new byte[] { 1, 2, 3 })
            {
                Length = length;
            }

            public override long Length { get; }

            public override void CopyTo(Stream destination, int bufferSize)
            {
                destination.Write(new byte[] { 1, 2, 3 });
            }
        }
    }
}
