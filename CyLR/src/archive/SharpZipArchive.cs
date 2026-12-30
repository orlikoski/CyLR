using System;
using System.IO;
using ICSharpCode.SharpZipLib.Zip;

namespace CyLR.archive
{
    public class SharpZipArchive : Archive
    {
        private readonly ZipOutputStream archive;

        private readonly bool aes;

        public SharpZipArchive(Stream destination, String password, String level, bool legacyEncryption = false)
            : base(destination)
        {
            archive = new ZipOutputStream(destination);
            archive.IsStreamOwner = false;
            if (!string.IsNullOrEmpty(password))
            {
                archive.Password = password;
                aes = !legacyEncryption;
            }
            archive.SetLevel(Convert.ToInt32(level));
        }

        protected override void WriteStreamToArchive(string entryName, Stream stream, DateTimeOffset timestamp)
        {
            var entry = new ZipEntry(entryName)
            {
                DateTime = timestamp.DateTime,
                IsUnicodeText = true
            };
            if (aes)
            {
                entry.AESKeySize = 256;
            }
            archive.PutNextEntry(entry);

            var buffer = new byte[81920];
            while (true)
            {
                int read;
                try
                {
                    read = stream.Read(buffer, 0, buffer.Length);
                }
                catch (Exception e)
                {
                    archive.CloseEntry();
                    throw new SourceReadException($"Failed while reading '{entryName}', its archive entry is incomplete: {e.Message}", e);
                }
                if (read <= 0) break;
                archive.Write(buffer, 0, read);
            }
            archive.CloseEntry();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                archive.Dispose();
            }
        }
    }
}