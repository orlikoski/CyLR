using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Transfer;

namespace CyLR.upload
{
    internal static class S3Uploader
    {
        public static void Upload(Arguments arguments, string archivePath, Logger logger)
        {
            using (var client = CreateClient(arguments))
            using (var transfer = new TransferUtility(client))
            {
                var request = new TransferUtilityUploadRequest
                {
                    BucketName = arguments.S3Bucket,
                    Key = GetKey(arguments),
                    FilePath = archivePath
                };
                UploadProgress progress = null;
                request.UploadProgressEvent += (sender, e) =>
                {
                    lock (request)
                    {
                        progress = progress ?? new UploadProgress(logger, e.TotalBytes);
                        progress.Report(e.TransferredBytes);
                    }
                };
                transfer.UploadAsync(request).GetAwaiter().GetResult();
                logger.info($"Stored as s3://{request.BucketName}/{request.Key}");
            }
        }

        internal static string GetKey(Arguments arguments)
        {
            var prefix = arguments.S3Prefix.Trim('/');
            return prefix.Length == 0 ? arguments.OutputFileName : $"{prefix}/{arguments.OutputFileName}";
        }

        private static AmazonS3Client CreateClient(Arguments arguments)
        {
            var config = new AmazonS3Config();
            if (arguments.S3Endpoint != null)
            {
                config.ServiceURL = arguments.S3Endpoint;
                config.AuthenticationRegion = arguments.S3Region ?? "us-east-1";
                config.ForcePathStyle = true;
            }
            else if (arguments.S3Region != null)
            {
                config.RegionEndpoint = RegionEndpoint.GetBySystemName(arguments.S3Region);
            }

            if (arguments.S3AccessKey == null)
            {
                // Environment, profile or IAM role
                return new AmazonS3Client(config);
            }
            AWSCredentials credentials = arguments.S3SessionToken == null
                ? new BasicAWSCredentials(arguments.S3AccessKey, arguments.S3SecretKey)
                : new SessionAWSCredentials(arguments.S3AccessKey, arguments.S3SecretKey, arguments.S3SessionToken);
            return new AmazonS3Client(credentials, config);
        }
    }
}
