using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IParserHealthMonitor
    {
        void Report<T>(ParseResult<T> result);
        IReadOnlyList<ParserHealthSnapshot> GetSnapshots();
        IReadOnlyList<ParserHealthSample> DrainSamples(DateTime nowUtc);
    }
}
