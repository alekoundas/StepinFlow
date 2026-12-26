using Core.Models.Business;

namespace Business.Ai.AiDocuments
{
    public interface IAiDocumentIndexService
    {
        bool IsAvailable(CancellationToken ct = default);

        IReadOnlyList<AiDocumentSearchResult> Search(string question, int count);
    }
}
