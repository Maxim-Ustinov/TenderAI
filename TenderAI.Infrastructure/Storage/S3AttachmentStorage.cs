using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Storage
{
    public class S3AttachmentStorage : IAttachmentStorage, IDisposable
    {
        private readonly IAmazonS3 _s3;
        private readonly string _bucket;

        public S3AttachmentStorage(IConfiguration config)
        {
            var endpoint = config["S3:Endpoint"]
                ?? throw new InvalidOperationException("S3:Endpoint not configured");
            var accessKey = config["S3:AccessKey"]
                ?? throw new InvalidOperationException("S3:AccessKey not configured");
            var secretKey = config["S3:SecretKey"]
                ?? throw new InvalidOperationException("S3:SecretKey not configured");
            _bucket = config["S3:Bucket"]
                ?? throw new InvalidOperationException("S3:Bucket not configured");
            var region = config["S3:Region"]
                ?? throw new InvalidOperationException("S3:Region not configured");

            var s3Config = new AmazonS3Config
            {
                ServiceURL = endpoint,
                ForcePathStyle = true,
                AuthenticationRegion = region
            };

            _s3 = new AmazonS3Client(accessKey, secretKey, s3Config);
        }

        public async Task<string> UploadAsync(Stream content, string key, string contentType, CancellationToken ct = default)
        {
            var req = new PutObjectRequest
            {
                BucketName = _bucket,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false
            };
            await _s3.PutObjectAsync(req, ct);
            return key;
        }

        public async Task<Stream> DownloadAsync(string key, CancellationToken ct = default)
        {
            var resp = await _s3.GetObjectAsync(_bucket, key, ct);
            return resp.ResponseStream;
        }

        public async Task DeleteAsync(string key, CancellationToken ct = default)
        {
            await _s3.DeleteObjectAsync(_bucket, key, ct);
        }

        public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
        {
            try
            {
                await _s3.GetObjectMetadataAsync(_bucket, key, ct);
                return true;
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return false;
            }
        }

        public void Dispose() => _s3?.Dispose();
    }
}
