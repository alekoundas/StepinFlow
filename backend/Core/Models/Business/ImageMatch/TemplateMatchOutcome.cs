namespace Core.Models.Business.ImageMatch
{
    /// <summary>
    /// What a search found, and how close it came when it found nothing.
    /// </summary>
    public sealed class TemplateMatchOutcome
    {
        public IReadOnlyList<TemplateMatchResult> Matches { get; set; } = [];
        public IReadOnlyList<TemplateMatchResult> Rejected { get; set; } = [];

        /// <summary>Shape and colour: candidates over the accuracy whose colour or contrast refused them.</summary>
        public IReadOnlyList<TemplateMatchResult> Refused { get; set; } = [];

        public string? Error { get; set; }
        public float? BestScore
        {
            get
            {
                if (Matches.Count > 0)
                    return Matches[0].Score;
                else
                    return Rejected.Count > 0 ? Rejected[0].Score : null;
            }
        }
    }
}
