using System;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using ICSharpCode.SharpZipLib.Zip;

namespace CyLR.archive
{
    public class TarArchive : Archive
    {
        private readonly TarWriter archive;
        private readonly Stream compressor;

        /// <param name="gzipLevel">Null for a plain tar.</param>
        public TarArchive(Stream destination, int? gzipLevel) : base(destination)
        {
            if (gzipLevel != null)
            {
                compressor = new GZipStream(destination, new ZLibCompressionOptions { CompressionLevel = gzipLevel.Value }, true);
            }
            archive = new TarWriter(compressor ?? destination, TarEntryFormat.Pax, true);
        }

        protected override void WriteStreamToArchive(string entryName, Stream stream, DateTimeOffset timestamp)
        {
            var content = new FixedLengthStream(stream);
            archive.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, ZipEntry.CleanName(entryName))
            {
                ModificationTime = timestamp,
                DataStream = content
            });
            if (content.Error != null)
            {
                throw new SourceReadException($"Failed while reading '{entryName}', the rest of its archive entry is zeros: {content.Error.Message}", content.Error);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                archive.Dispose();
                compressor?.Dispose();
            }
        }

        /// <summary>Tar needs the size up front, so cut or zero-pad files that change.</summary>
        private class FixedLengthStream : Stream
        {
            private readonly Stream source;
            private long position;

            public Exception Error { get; private set; }

            public FixedLengthStream(Stream source)
            {
                this.source = source;
                Length = source.CanSeek ? source.Length : 0;
                if (Length > 0) return;

                // /proc files report no size
                var buffered = new MemoryStream();
                try
                {
                    source.CopyTo(buffered);
                }
                catch (Exception e)
                {
                    Error = e;
                }
                buffered.Position = 0;
                this.source = buffered;
                Length = buffered.Length;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                count = (int)Math.Min(count, Length - position);
                if (count == 0) return 0;
                var read = 0;
                if (Error == null)
                {
                    try
                    {
                        read = source.Read(buffer, offset, count);
                        if (read == 0) Error = new EndOfStreamException("The file became shorter.");
                    }
                    catch (Exception e)
                    {
                        Error = e;
                    }
                }
                if (read == 0)
                {
                    Array.Clear(buffer, offset, count);
                    read = count;
                }
                position += read;
                return read;
            }

            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;
            public override long Length { get; }
            public override long Position
            {
                get => position;
                set { if (value != position) throw new NotSupportedException(); }
            }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
