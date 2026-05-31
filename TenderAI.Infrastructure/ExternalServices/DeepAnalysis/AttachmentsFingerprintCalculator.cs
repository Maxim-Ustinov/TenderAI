using System.Security.Cryptography;
using System.Text;

namespace TenderAI.Infrastructure.ExternalServices
{
    public static class AttachmentsFingerprintCalculator
    {
        /// <summary>
        /// Детерминированный отпечаток набора файлов: SHA-256 от отсортированных хэшей через '|'.
        /// Используется чтобы понять "изменился ли набор документов с прошлого анализа".
        /// </summary>
        public static string Compute(IEnumerable<string> fileHashes)
        {
            var sorted = fileHashes
                .Where(h => !string.IsNullOrWhiteSpace(h))
                .OrderBy(h => h, StringComparer.Ordinal);
            var joined = string.Join("|", sorted);
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(joined));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
