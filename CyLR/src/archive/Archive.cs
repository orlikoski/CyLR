using System;
using System.Collections.Generic;
using System.IO;

namespace CyLR.archive
{
    public abstract class Archive : IDisposable
    {
        private readonly Stream destination;
        protected Archive(Stream destination)
        {
            this.destination = destination;
        }

        /// <param name="onReadError">Handles unreadable source files. If null, they throw.</param>
        public void CollectFilesToArchive(IEnumerable<File> files, Action<SourceReadException> onReadError = null)
        {
            foreach (var file in files)
            {
                try
                {
                    WriteFileToArchive(file);
                }
                catch (SourceReadException e) when (onReadError != null)
                {
                    onReadError(e);
                }
            }
        }

        private void WriteFileToArchive(File file)
        {
            using (file.Stream)
            {
                WriteStreamToArchive(file.Name.Replace(":", ""), file.Stream, file.Timestamp);
            }
        }

        protected abstract void WriteStreamToArchive(string entryName, Stream stream, DateTimeOffset timestamp);

        #region IDisposable Support

        protected abstract void Dispose(bool disposing);

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            Dispose(true);
            destination.Seek(0, SeekOrigin.Begin); //rewind the stream
        }

        #endregion IDisposable Support
    }

    public class SourceReadException : Exception
    {
        public SourceReadException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
