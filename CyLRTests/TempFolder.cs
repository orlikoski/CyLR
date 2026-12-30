using System;
using System.IO;
using CyLR;

namespace CyLRTests
{
    internal sealed class TempFolder : IDisposable
    {
        public readonly string Path = Directory.CreateTempSubdirectory("cilrTests-").FullName;

        public string Combine(params string[] parts)
        {
            return System.IO.Path.Combine(Path, System.IO.Path.Combine(parts));
        }

        public string Write(string name, string content)
        {
            var path = Combine(name.Split('/'));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
            return path;
        }

        public void Dispose()
        {
            Directory.Delete(Path, true);
        }

        public static Logger QuietLogger()
        {
            var logger = new Logger();
            logger.LoggingOptions["output_file_enabled"] = "false";
            logger.LoggingOptions["output_console_enabled"] = "false";
            logger.Setup();
            return logger;
        }
    }
}
