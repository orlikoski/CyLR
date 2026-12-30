using System;
using System.Threading;

namespace CyLR.upload
{
    /// <summary>Not worth retrying.</summary>
    internal class PermanentUploadException : Exception
    {
        public PermanentUploadException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }

    internal static class UploadRunner
    {
        private const int MaxTries = 3;

        public static bool Run(string destination, Action upload, Logger logger, TimeSpan retryDelay)
        {
            logger.info($"Uploading archive to {destination}");
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    upload();
                    logger.info($"{destination} upload complete.");
                    return true;
                }
                catch (Exception e)
                {
                    logger.warn($"Upload attempt {attempt} of {MaxTries} failed: {e.Message}");
                    if (attempt == MaxTries || e is PermanentUploadException)
                    {
                        logger.error($"Unable to upload to {destination}. The archive was not removed. Please upload through another manner.");
                        return false;
                    }
                    logger.warn($"Sleeping for {retryDelay.TotalSeconds} seconds");
                    Thread.Sleep(retryDelay);
                }
            }
        }
    }

    internal class UploadProgress
    {
        private const long Interval = 50 * 1048576;
        private readonly Logger logger;
        private readonly long total;
        private long next = Interval;

        public UploadProgress(Logger logger, long total)
        {
            this.logger = logger;
            this.total = total;
        }

        public void Report(long uploaded)
        {
            if (uploaded < next) return;
            next = uploaded + Interval;
            logger.info($"Uploaded {uploaded * 100 / total}%, {uploaded / 1048576:n0} MB");
        }
    }
}
