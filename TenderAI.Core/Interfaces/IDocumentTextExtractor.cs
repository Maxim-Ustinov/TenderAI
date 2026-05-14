using TenderAI.Core.DTOs;

namespace TenderAI.Core.Interfaces
{
    public interface IDocumentTextExtractor
    {
        /// <summary>
        /// Извлекает текст из файла по байтам (стрим уже не нужен после скачивания).
        /// Маршрутизация по расширению fileName.
        /// </summary>
        TextExtractionResult Extract(byte[] content, string fileName);
    }
}
