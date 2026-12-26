namespace Business.Ai.AiDocuments
{
    internal interface IEmbeddingService
    {
        int Dimensions { get; }
        bool IsAvailable();
        string ModelFingerprint();
        float[] EmbedChunk(string text);
        float[] EmbedQuery(string text);
    }
}
