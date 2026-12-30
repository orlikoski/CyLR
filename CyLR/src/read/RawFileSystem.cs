using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using CyLR.src.read;
using DiscUtils;
using DiscUtils.Ntfs;
using RawDiskLib;
using IRawFileSystem = DiscUtils.IFileSystem;

namespace CyLR.read
{
    internal class RawFileSystem : IFileSystem
    {
        private readonly Dictionary<char, IRawFileSystem> systems = new Dictionary<char, IRawFileSystem>();
        private readonly Dictionary<char, DiskReadException> failedDrives = new Dictionary<char, DiskReadException>();
        private readonly Logger logger;
        private readonly Func<char, Stream> openVolume;

        [SupportedOSPlatform("windows")]
        public RawFileSystem(Logger logger) : this(logger, letter => new RawDisk(letter).CreateDiskStream())
        {
        }

        internal RawFileSystem(Logger logger, Func<char, Stream> openVolume)
        {
            this.logger = logger;
            this.openVolume = openVolume;
        }

        public IEnumerable<string> GetFilesFromPath(string path)
        {
            var system = GetSystem(path);
            var letterlessPath = FullPathToRawPath(path);

            if (system.FileExists(letterlessPath))
            {
                yield return path;
            }
            else if (system.DirectoryExists(letterlessPath))
            {
                var dirInfo = system.GetDirectoryInfo(letterlessPath);
                // Grap all files in directory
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

        public DateTime GetLastWriteTimeUtc(string path)
        {
            return GetSystem(path).GetLastWriteTimeUtc(FullPathToRawPath(path));
        }

        public DateTime GetLastWriteTime(string path)
        {
            return GetSystem(path).GetLastWriteTime(FullPathToRawPath(path));
        }

        public bool FileExists(string path)
        {
            return GetSystem(path).Exists(FullPathToRawPath(path));
        }

        public Stream OpenFile(string path)
        {
            var system = GetSystem(path);
            return system.OpenFile(FullPathToRawPath(path), FileMode.Open, FileAccess.Read);
        }

        private IRawFileSystem GetSystem(string path)
        {
            IRawFileSystem system;
            var driveLetter = char.ToUpperInvariant(path[0]);

            if (!char.IsLetter(driveLetter) || path.Length < 3 || path[1] != ':')
            {
                throw new ArgumentException($"Path '{path}' did not have a drive letter!");
            }

            if (systems.TryGetValue(driveLetter, out system)) return system;
            if (failedDrives.TryGetValue(driveLetter, out var previous)) throw previous;

            try
            {
                var ntfs = new NtfsFileSystem(openVolume(driveLetter));
                ntfs.NtfsOptions.HideHiddenFiles = false;
                ntfs.NtfsOptions.HideSystemFiles = false;
                system = ntfs;
                systems.Add(driveLetter, system);
            }
            catch (Exception e)
            {
                var failure = new DiskReadException($"Failed to create a filesystem for drive '{driveLetter}'", e);
                failedDrives.Add(driveLetter, failure);
                throw failure;
            }
            return system;
        }

        private string FullPathToRawPath(string path)
        {
            return path.Substring(3); //chop off drive letter and leading slash
        }

        private IEnumerable<string> GetFilesFromDir(string path, DiscDirectoryInfo directory)
        {
            foreach (var subDir in directory.GetDirectories())
            {
                foreach (var file in GetFilesFromDir(Path.Combine(path, subDir.Name), subDir))
                {
                    yield return file;
                }
            }
            var fileList = directory.GetFiles().ToList();
            if (!fileList.Any())
            {
                logger.debug($"Folder '{path}' exists but contains no files");
            }
            foreach (var file in fileList)
            {
                yield return Path.Combine(path, file.Name);
            }
        }
    }
}