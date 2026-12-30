using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace CyLR.read
{
    internal class NativeFileSystem : IFileSystem
    {
        private readonly Logger logger;

        public NativeFileSystem(Logger logger)
        {
            this.logger = logger;
        }

        public IEnumerable<string> GetFilesFromPath(string path)
        {
            if (File.Exists(path))
            {
                yield return path;
            }
            else if (Directory.Exists(path))
            {
                var dirInfo = new DirectoryInfo(path);
                foreach (var file in GetFilesFromDir(path, dirInfo))
                {
                    yield return file;
                }
            }
            else
            {
                logger.warn($"File or folder '{path}' does not exist");
            }
        }

        public Stream OpenFile(string path)
        {
            if (Platform.IsUnixLike() && IsPipe(path))
            {
                throw new IOException($"'{path}' is a pipe or terminal, not a file. Skipping.");
            }
            return File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        public DateTime GetLastWriteTimeUtc(string path)
        {
            return File.GetLastWriteTimeUtc(path);
        }

        public DateTime GetLastWriteTime(string path)
        {
            return File.GetLastWriteTime(path);
        }

        public bool FileExists(string path)
        {
            return File.Exists(path);
        }

        private IEnumerable<string> GetFilesFromDir(string path, DirectoryInfo directory)
        {
            DirectoryInfo[] directories = Array.Empty<DirectoryInfo>();
            FileInfo[] files = Array.Empty<FileInfo>();
            try
            {
                // Links could loop
                directories = directory.GetDirectories()
                    .Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint)).ToArray();
                files = directory.GetFiles();
            }
            catch (Exception e) when (e is UnauthorizedAccessException || e is IOException)
            {
                logger.warn($"Failed to read files in '{path}': {e.Message}");
            }

            foreach (var subDir in directories)
            {
                foreach (var file in GetFilesFromDir(Path.Combine(path, subDir.Name), subDir))
                {
                    yield return file;
                }
            }
            foreach (var file in files)
            {
                yield return Path.Combine(path, file.Name);
            }
        }

        // Opening a pipe normally would block forever
        private static bool IsPipe(string path)
        {
            const int SEEK_CUR = 1;
            int O_NONBLOCK = OperatingSystem.IsMacOS() ? 0x4 : 0x800;
            try
            {
                var fd = open(path, O_NONBLOCK);
                if (fd < 0) return false;
                var position = lseek(fd, 0, SEEK_CUR);
                close(fd);
                return position < 0;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                return false;
            }
        }

        [DllImport("libc")]
        private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

        [DllImport("libc")]
        private static extern long lseek(int fd, long offset, int whence);

        [DllImport("libc")]
        private static extern int close(int fd);
    }
}
