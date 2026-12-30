using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CyLR.archive;
using CyLR.read;
using CyLR.src.read;
using CyLR.upload;
using ArchiveFile = CyLR.archive.File;
using File = System.IO.File;

namespace CyLR
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Arguments arguments;
            try
            {
                arguments = new Arguments(args);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                return 1;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Unknown error while parsing arguments: {e.Message}");
                return 1;
            }

            if (arguments.HelpRequested)
            {
                Console.WriteLine(arguments.GetHelp(arguments.HelpTopic));
                return 0;
            }

            if (arguments.BundlePath != null)
            {
                return CreateBundle(arguments);
            }

            // Configure logging
            var logger = new CyLR.Logger();
            if (arguments.LogFilePath.Length > 0)
            {
                logger.LoggingOptions["output_file_path"] = arguments.LogFilePath;
            }
            if (arguments.EnableVerboseConsole)
            {
                logger.LoggingOptions["output_console_min_level"] = "debug";
            }
            if (arguments.DisableLogging)
            {
                logger.LoggingOptions["output_file_enabled"] = "false";
                logger.LoggingOptions["output_console_enabled"] = "false";
                logger.LoggingOptions["output_buffer_enabled"] = "false";
            }
            try
            {
                logger.Setup();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // MDM tools often start us in a read-only folder
                try
                {
                    logger.LoggingOptions["output_file_path"] = Path.Combine(FallbackFolder.Value, Path.GetFileName(arguments.LogFilePath));
                    logger.Setup();
                    logger.warn($"{e.Message} Logging to {logger.LoggingOptions["output_file_path"]} instead.");
                }
                catch (Exception fallbackError) when (fallbackError is IOException || fallbackError is UnauthorizedAccessException)
                {
                    logger.LoggingOptions["output_file_enabled"] = "false";
                    logger.Setup();
                    logger.warn($"Unable to open log file, continuing without it: {e.Message}");
                }
            }

            try
            {
                return Run(arguments, logger);
            }
            finally
            {
                logger.TearDown();
            }
        }

        /// <summary>Private folder, used when the current one is not writable.</summary>
        private static readonly Lazy<string> FallbackFolder =
            new Lazy<string>(() => Directory.CreateTempSubdirectory("cilr-").FullName);

        private static int CreateBundle(Arguments arguments)
        {
            try
            {
                BundledConfig.Write(Environment.ProcessPath, arguments.BundlePath,
                    File.ReadAllText(arguments.CollectionFilePath), arguments.CollectDefaults);
                Console.WriteLine($"Created {arguments.BundlePath}");
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Unable to create the bundle: {e.Message}");
                return 1;
            }
        }

        private static int Run(Arguments arguments, Logger logger)
        {
            
            // Enumerate arguments
            logger.debug(String.Format("Argument {0} is set to {1}", "OutputPath", arguments.OutputPath));
            logger.debug(String.Format("Argument {0} is set to {1}", "OutputFileName", arguments.OutputFileName));
            logger.debug(String.Format("Argument {0} is set to {1}", "UserName", arguments.UserName));
            logger.debug(String.Format("Argument {0} is set to {1}", "UserPassword", "[omitted in log file]"));
            logger.debug(String.Format("Argument {0} is set to {1}", "SFTPServer", arguments.SFTPServer));
            logger.debug(String.Format("Argument {0} is set to {1}", "SFTPOutputPath", arguments.SFTPOutputPath));
            logger.debug(String.Format("Argument {0} is set to {1}", "SFTPCleanUp", arguments.SFTPCleanUp));
            logger.debug(String.Format("Argument {0} is set to {1}", "CollectionFilePath", arguments.CollectionFilePath));
            logger.debug(String.Format("Argument {0} is set to {1}", "CollectDefaults", arguments.CollectDefaults));
            logger.debug(String.Format("Argument {0} is set to {1}", "ZipPassword", "[omitted in log file]"));
            logger.debug(String.Format("Argument {0} is set to {1}", "ZipLevel", arguments.ZipLevel));
            logger.debug(String.Format("Argument {0} is set to {1}", "LogFilePath", arguments.LogFilePath));
            logger.debug(String.Format("Argument {0} is set to {1}", "DisableLogging", arguments.DisableLogging));
            logger.debug(String.Format("Argument {0} is set to {1}", "EnableVerboseConsole", arguments.EnableVerboseConsole));
            logger.debug(String.Format("Argument {0} is set to {1}", "Usnjrnl", arguments.Usnjrnl));
            logger.debug(String.Format("Argument {0} is set to {1}", "ForceNative", arguments.ForceNative));
            logger.debug(String.Format("Argument {0} is set to {1}", "DryRun", arguments.DryRun));
            logger.debug(String.Format("Argument {0} is set to {1}", "CollectionFiles", String.Join(", ", arguments.CollectionFiles ?? new List<string>())));

            logger.debug($"Archive format is {arguments.Format}, legacy zip encryption {arguments.LegacyZip}");
            logger.debug($"SSH key is {arguments.SshKeyPath}, certificate {arguments.SshCertificatePath}, legacy algorithms {arguments.LegacySsh}");
            logger.debug($"S3 bucket is {arguments.S3Bucket}, prefix {arguments.S3Prefix}, region {arguments.S3Region}, endpoint {arguments.S3Endpoint}");

            var additionalPaths = new List<string>();
            if (Platform.IsInputRedirected)
            {
                string input = null;
                while ((input = Console.In.ReadLine()) != null)
                {
                    input = Environment.ExpandEnvironmentVariables(input);
                    additionalPaths.Add(input);
                }
                logger.debug("Identified additional collection paths from STDIN");
            }

            List<string> paths;
            try
            {
                logger.info("Gathering paths to collect");
                paths = CollectionPaths.GetPaths(arguments, additionalPaths, arguments.Usnjrnl, logger,
                    BundledConfig.Read(Environment.ProcessPath));
                logger.info(String.Format("{0} paths identified for collection", paths.Count));
            }
            catch (Exception e)
            {
                logger.error($"Error occurred while collecting files:\n{e}");
                return 1;
            }

            var success = true;
            var stopwatch = new Stopwatch();
            stopwatch.Start();

            try
            {
                var archiveStream = Stream.Null;
                var outputPath = $@"{arguments.OutputPath}/{arguments.OutputFileName}";
                logger.debug(String.Format("Set outputPath to {0}", outputPath));
                if (!arguments.DryRun)
                {
                    logger.debug("Initializing archive file");
                    try
                    {
                        archiveStream = OpenFileStream(outputPath);
                    }
                    catch (Exception e) when (arguments.OutputPath == "." && (e is IOException || e is UnauthorizedAccessException))
                    {
                        outputPath = Path.Combine(FallbackFolder.Value, arguments.OutputFileName);
                        logger.warn($"{e.Message} Writing the archive to {outputPath} instead.");
                        archiveStream = OpenFileStream(outputPath);
                    }
                }
                using (archiveStream)
                {
                    logger.info("Adding files to archive");
                    if (!arguments.DryRun)
                    {
                        // Never collect the archive into itself.
                        var fullOutputPath = Path.GetFullPath(outputPath);
                        paths.RemoveAll(path => Platform.PathComparer.Equals(path, fullOutputPath));
                    }
                    success = CreateArchive(arguments, archiveStream, paths, logger);
                }

                stopwatch.Stop();
                logger.info(String.Format("Collection complete. {0} elapsed", stopwatch.Elapsed.ToString("g")));

                var retryDelay = TimeSpan.FromSeconds(30);
                var uploaded = true;
                if (arguments.UseSftp)
                {
                    uploaded &= UploadRunner.Run("SFTP", () => SftpUploader.Upload(arguments, outputPath, logger), logger, retryDelay);
                }
                if (arguments.S3Bucket != null)
                {
                    uploaded &= UploadRunner.Run("S3", () => S3Uploader.Upload(arguments, outputPath, logger), logger, retryDelay);
                }
                if ((arguments.UseSftp || arguments.S3Bucket != null) && uploaded && arguments.SFTPCleanUp)
                {
                    File.Delete(outputPath);
                    logger.info("Removed local archive.");
                }
                success &= uploaded;
            }
            catch (Exception e)
            {
                logger.error($"Error occurred while collecting files:\n{e}");
                return 1;
            }
            return success ? 0 : 1;
        }

        /// <summary>
        ///     Creates an archive containing all files from provided paths.
        /// </summary>
        /// <param name="arguments">Program arguments.</param>
        /// <param name="archiveStream">The Stream the archive will be written to.</param>
        /// <param name="paths">Map of driveLetter->path for all files to collect.</param>
        /// <returns>False if a volume could not be read, in which case the archive is incomplete.</returns>
        private static bool CreateArchive(Arguments arguments, Stream archiveStream, IEnumerable<string> paths, Logger logger)
        {
            string ZipLevel = "3";
            if (!String.IsNullOrEmpty(arguments.ZipLevel))
            {
                ZipLevel = arguments.ZipLevel;
                logger.debug(String.Format("Set zip compression level to {0}", ZipLevel));
            }
            using (var archive = OpenArchive(arguments, archiveStream, ZipLevel))
            {
                var system = arguments.ForceNative || Platform.IsUnixLike()
                    ? (IFileSystem)new NativeFileSystem(logger)
                    : new RawFileSystem(logger);

                var filePaths = FindFiles(system, paths, logger, out var allVolumesRead);
                archive.CollectFilesToArchive(OpenFiles(system, filePaths, logger), e => logger.error(e.Message));

                // Save the active log message to the archive file prior to completion
                // though after the collection of targeted files finishes.
                ArchiveCurrentLog(logger, archive);
                return allVolumesRead;
            }
        }

        private static Archive OpenArchive(Arguments arguments, Stream stream, string level)
        {
            switch (arguments.Format)
            {
                case ArchiveFormat.Tar:
                    return new TarArchive(stream, null);
                case ArchiveFormat.TarGz:
                    return new TarArchive(stream, int.Parse(level));
                default:
                    return new SharpZipArchive(stream, arguments.ZipPassword, level, arguments.LegacyZip);
            }
        }

        /// <summary>Expands paths to files, skipping what cannot be read.</summary>
        private static List<string> FindFiles(IFileSystem system, IEnumerable<string> paths, Logger logger, out bool allVolumesRead)
        {
            var files = new List<string>();
            var failures = new HashSet<DiskReadException>();
            foreach (var path in paths)
            {
                try
                {
                    files.AddRange(system.GetFilesFromPath(path));
                }
                catch (DiskReadException e)
                {
                    if (failures.Add(e))
                    {
                        logger.error($"{e.Message}. This is usually due to lacking admin privileges, or the drive not being NTFS (try --force-native).\nError:\n{e}");
                    }
                }
                catch (Exception e)
                {
                    logger.error($"Unable to collect '{path}': {e.Message}");
                }
            }
            allVolumesRead = failures.Count == 0;
            return files;
        }

        /// <summary>Stores current log messages within the Zip archive</summary>
        /// <param name="logger">The logging object</param>
        /// <param name="archive">The destination archive object</param>
        private static void ArchiveCurrentLog(Logger logger, Archive archive)
        {
            // Only run if logging is enabled
            if (logger.LoggingOptions["output_buffer_enabled"] == "true")
            {
                var name = String.Format("cilr_Collection_Log_{0}.log", DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss"));
                var content = new MemoryStream(Encoding.UTF8.GetBytes(logger.logMessages));
                archive.CollectFilesToArchive(new[] { new ArchiveFile(name, content, DateTimeOffset.Now) });
            }
        }

        private static IEnumerable<ArchiveFile> OpenFiles(IFileSystem system, IEnumerable<string> files, Logger logger)
        {
            foreach (var file in files)
            {
                Stream stream;
                try
                {
                    stream = system.OpenFile(file);
                }
                catch (Exception e)
                {
                    logger.error($"Error: {e.Message}");
                    continue;
                }

                var timestamp = DateTimeOffset.UnixEpoch;
                try
                {
                    timestamp = system.GetLastWriteTime(file);
                }
                catch (Exception e)
                {
                    logger.warn($"Unable to read the timestamp of '{file}': {e.Message}");
                }

                logger.info($"Collecting File: {file}");
                yield return new ArchiveFile(file, stream, timestamp);
            }
        }

        /// <summary>
        ///     Opens a file for reading and writing, creating any missing directories in the path.
        /// </summary>
        /// <param name="path">The path to the file.</param>
        /// <returns>The file Stream.</returns>
        private static Stream OpenFileStream(string path)
        {
            var archiveFile = new FileInfo(path);
            if (archiveFile.Directory != null && !archiveFile.Directory.Exists)
            {
                archiveFile.Directory.Create();
            }
            return File.Open(archiveFile.FullName, FileMode.Create, FileAccess.ReadWrite);
        }
    }
}