using System;
using CyLR;
using Xunit;
using System.IO;
using CyLR.archive;
using System.Text;
using ICSharpCode.SharpZipLib.Zip;
using System.Collections.Generic;

namespace CyLRTests.archive
{
    public class SharpZipArchiveTests
    {
        [Fact]
        public void TestRoundtripArchive()
        {
            string entryName = "TestFile";
            string entryData = "TestData";
            //Zip up some data
            var testData = Encoding.Unicode.GetBytes(entryData);
            var testFileData = new MemoryStream(testData);
            CyLR.archive.File file = new CyLR.archive.File(entryName, testFileData, new DateTime());
            var zipFile = CreateZipArchive(new[] { file }, "","3");

            //Unzip that data
            var unzippedData = new MemoryStream();
            var unzippedFile = new ZipFile(zipFile);
            var unzipEntry = unzippedFile.GetEntry(entryName);
            Assert.True(unzipEntry.IsFile);

            var unzipStream = unzippedFile.GetInputStream(unzipEntry);
            unzipStream.CopyTo(unzippedData);

            Assert.Equal(testData, unzippedData.ToArray());
        }

        [Fact]
        public void TestRoundtripPasswordProtectedArchive()
        {
            string entryName = "TestFile";
            string entryData = "TestData";
            string archivePassword = "TestPassword";
            string archiveCompressionLevel = "3";
            //Zip up some data
            var testData = Encoding.Unicode.GetBytes(entryData);
            var testFileData = new MemoryStream(testData);
            CyLR.archive.File file = new CyLR.archive.File(entryName, testFileData, new DateTime());
            var zipFile = CreateZipArchive(new[] { file }, archivePassword, archiveCompressionLevel);

            //Unzip that data
            var unzippedData = new MemoryStream();
            var unzippedFile = new ZipFile(zipFile);
            var unzipEntry = unzippedFile.GetEntry(entryName);
            Assert.True(unzipEntry.IsFile);

            Assert.Throws<ZipException>(() =>
            {
                unzippedFile.GetInputStream(unzipEntry);
            });

            unzippedFile.Password = archivePassword;

            var unzipStream = unzippedFile.GetInputStream(unzipEntry);
            unzipStream.CopyTo(unzippedData);

            Assert.Equal(testData, unzippedData.ToArray());
        }

        [Theory]
        [InlineData(@"C:\Windows\System32\config\SAM", "C/Windows/System32/config/SAM")]
        [InlineData("/etc/passwd", "etc/passwd")]
        public void TestEntryNamesAreRelative(string path, string expected)
        {
            var file = new CyLR.archive.File(path, new MemoryStream(new byte[1]), DateTimeOffset.Now);
            var zipFile = new ZipFile(CreateZipArchive(new[] { file }, "", "3"));
            Assert.Equal(expected, zipFile[0].Name);
        }

        [Fact]
        public void TestReadErrorDoesNotStopCollection()
        {
            var zipFile = new MemoryStream();
            var errors = new List<SourceReadException>();
            using (var archive = new SharpZipArchive(zipFile, "", "3"))
            {
                archive.CollectFilesToArchive(new[]
                {
                    new CyLR.archive.File("bad", new FailingStream(), DateTimeOffset.Now),
                    new CyLR.archive.File("g\u00f6\u00f6d", new MemoryStream(new byte[] { 1, 2, 3 }), DateTimeOffset.Now)
                }, errors.Add);
            }

            Assert.Single(errors);
            var unzipped = new ZipFile(zipFile);
            Assert.True(unzipped.TestArchive(true));
            Assert.Equal(100, unzipped.GetEntry("bad").Size);
            Assert.Equal(3, unzipped.GetEntry("g\u00f6\u00f6d").Size);
        }

        /// <summary>Returns 100 bytes, then fails.</summary>
        private class FailingStream : MemoryStream
        {
            private bool failed;
            public override int Read(byte[] buffer, int offset, int count)
            {
                if (failed) throw new IOException("bad sector");
                failed = true;
                return 100;
            }
        }

        private static MemoryStream CreateZipArchive(IEnumerable<CyLR.archive.File> testData, string password, string level)
        {
            var zipFile = new MemoryStream();
            var archive = new SharpZipArchive(zipFile, password, level);
            using (archive)
            {
                archive.CollectFilesToArchive(testData);
            }
            return zipFile;
        }
    }
}