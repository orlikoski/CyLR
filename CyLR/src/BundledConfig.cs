using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CyLR
{
    /// <summary>Collection path file appended to the executable.</summary>
    /// <remarks>config | defaults flag (1) | SHA-256 (32) | config length (8) | marker (16)</remarks>
    internal class BundledConfig
    {
        private const int TrailerSize = 1 + 32 + 8 + 16;
        private const int SearchSize = 128 * 1024;

        // Reversed so the executable does not contain it
        private static readonly byte[] Marker = Encoding.ASCII.GetBytes("10VGIFNOC-RLIC##").Reverse().ToArray();

        public readonly string Config;
        public readonly bool CollectDefaults;
        private readonly long start;

        private BundledConfig(string config, bool collectDefaults, long start)
        {
            Config = config;
            CollectDefaults = collectDefaults;
            this.start = start;
        }

        /// <returns>Null if the executable has no config.</returns>
        public static BundledConfig Read(string executable)
        {
            using (var file = new FileStream(executable, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var tail = new byte[Math.Min(file.Length, SearchSize)];
                file.Seek(-tail.Length, SeekOrigin.End);
                file.ReadExactly(tail);
                var index = tail.AsSpan().LastIndexOf(Marker);
                if (index < 0) return null;

                var end = file.Length - tail.Length + index + Marker.Length;
                var length = index >= 8 ? BitConverter.ToInt64(tail, index - 8) : -1;
                if (length < 0 || length > end - TrailerSize)
                {
                    throw new InvalidDataException("The bundled configuration is damaged.");
                }

                var start = end - TrailerSize - length;
                var content = new byte[length + 1];
                var hash = new byte[32];
                file.Seek(start, SeekOrigin.Begin);
                file.ReadExactly(content);
                file.ReadExactly(hash);
                if (!SHA256.HashData(content).AsSpan().SequenceEqual(hash))
                {
                    throw new InvalidDataException("The bundled configuration is damaged.");
                }
                return new BundledConfig(Encoding.UTF8.GetString(content, 0, (int)length), content[length] != 0, start);
            }
        }

        public static void Write(string executable, string output, string config, bool collectDefaults)
        {
            if (Path.GetFullPath(executable).Equals(Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The bundle must be a different file than the running executable.");
            }
            var existing = Read(executable);
            var content = Encoding.UTF8.GetBytes(config).Append((byte)(collectDefaults ? 1 : 0)).ToArray();

            File.Copy(executable, output, true);
            using (var file = new FileStream(output, FileMode.Open, FileAccess.Write))
            {
                if (existing != null) file.SetLength(existing.start);
                file.Seek(0, SeekOrigin.End);
                file.Write(content);
                file.Write(SHA256.HashData(content));
                file.Write(BitConverter.GetBytes((long)content.Length - 1));
                file.Write(Marker);
            }
        }
    }
}
