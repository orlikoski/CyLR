using System;
using System.IO;
using System.Linq;
using System.Text;
using CyLR;
using CyLR.read;
using CyLR.src.read;
using DiscUtils;
using DiscUtils.Ntfs;
using Xunit;

namespace CyLRTests
{
    public class TestRawFileSystem
    {
        private static Stream CreateVolume()
        {
            const int size = 32 * 1024 * 1024;
            var volume = new MemoryStream(new byte[size]);
            using (var ntfs = NtfsFileSystem.Format(volume, "TEST", Geometry.FromCapacity(size), 0, size / 512))
            {
                ntfs.CreateDirectory(@"dir\sub");
                Write(ntfs, @"dir\file.txt", "content");
                Write(ntfs, @"dir\file.txt:stream", "alternate");
                Write(ntfs, @"dir\sub\hidden.txt", "hidden");
                ntfs.SetAttributes(@"dir\sub\hidden.txt", FileAttributes.Hidden | FileAttributes.System);
            }
            return volume;
        }

        private static void Write(NtfsFileSystem ntfs, string path, string content)
        {
            using (var stream = ntfs.OpenFile(path, FileMode.Create))
            {
                stream.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        private static string Read(RawFileSystem system, string path)
        {
            using (var reader = new StreamReader(system.OpenFile(path)))
            {
                return reader.ReadToEnd();
            }
        }

        [Fact]
        public void TestReadsFilesStreamsAndMetadata()
        {
            var system = new RawFileSystem(TempFolder.QuietLogger(), _ => CreateVolume());

            Assert.Equal("content", Read(system, @"C:\dir\file.txt"));
            Assert.Equal("alternate", Read(system, @"c:\dir\file.txt:stream"));
            Assert.Equal(new[] { @"C:\$MFT" }, system.GetFilesFromPath(@"C:\$MFT"));
            using (var mft = system.OpenFile(@"C:\$MFT"))
            {
                var signature = new byte[4];
                mft.ReadExactly(signature);
                Assert.Equal("FILE", Encoding.ASCII.GetString(signature));
            }
        }

        [Fact]
        public void TestDirectoryIncludesHiddenFiles()
        {
            var system = new RawFileSystem(TempFolder.QuietLogger(), _ => CreateVolume());
            var files = system.GetFilesFromPath(@"C:\dir").ToList();
            Assert.Equal(2, files.Count);
            Assert.Contains(files, f => f.EndsWith("hidden.txt"));
        }

        [Fact]
        public void TestUnreadableDriveIsOnlyOpenedOnce()
        {
            var opened = 0;
            var system = new RawFileSystem(TempFolder.QuietLogger(), _ => { opened++; throw new IOException("no"); });
            var first = Assert.Throws<DiskReadException>(() => system.GetFilesFromPath(@"D:\a").ToList());
            var second = Assert.Throws<DiskReadException>(() => system.GetFilesFromPath(@"d:\b").ToList());
            Assert.Same(first, second);
            Assert.Equal(1, opened);
        }
    }
}
