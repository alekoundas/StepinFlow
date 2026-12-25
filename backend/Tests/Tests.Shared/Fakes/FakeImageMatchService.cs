using Core.Models.Business.ImageMatch;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>
    /// Answers a match by the template's first byte, so a test says which templates are "on screen"
    /// with a one-byte image. Every request is kept, so a test can read the scale it was asked for.
    /// </summary>
    public sealed class FakeImageMatchService : IImageMatchService
    {
        private readonly Dictionary<byte, TemplateMatchOutcome> _answers = new Dictionary<byte, TemplateMatchOutcome>();
        private readonly Dictionary<byte, Queue<TemplateMatchOutcome>> _answersInTurn = new Dictionary<byte, Queue<TemplateMatchOutcome>>();

        public List<TemplateMatchRequest> Requests { get; } = new List<TemplateMatchRequest>();

        public FakeImageMatchService Answer(byte template, TemplateMatchOutcome outcome)
        {
            _answers[template] = outcome;
            return this;
        }

        /// <summary>One answer for each match in turn, the last one again once they run out.</summary>
        public FakeImageMatchService AnswerInTurn(byte template, params TemplateMatchOutcome[] outcomes)
        {
            _answersInTurn[template] = new Queue<TemplateMatchOutcome>(outcomes);
            return this;
        }

        public static TemplateMatchOutcome Seen(int x, int y, float scale = 1f)
        {
            return new TemplateMatchOutcome
            {
                Matches = [new TemplateMatchResult { X = x, Y = y, Width = 10, Height = 10, Score = 0.9f, Scale = scale }],
            };
        }

        public static TemplateMatchOutcome Unseen()
        {
            return new TemplateMatchOutcome
            {
                Rejected = [new TemplateMatchResult { Width = 10, Height = 10, Score = 0.3f, Scale = 1f }],
            };
        }

        public FakeImageMatchService Found(byte template, float score, int x = 0, int y = 0, float scale = 1f)
        {
            return Answer(template, new TemplateMatchOutcome
            {
                Matches = [new TemplateMatchResult { X = x, Y = y, Width = 10, Height = 10, Score = score, Scale = scale }],
            });
        }

        public FakeImageMatchService NotFound(byte template, float bestScore)
        {
            return Answer(template, new TemplateMatchOutcome
            {
                Rejected = [new TemplateMatchResult { Width = 10, Height = 10, Score = bestScore, Scale = 1f }],
            });
        }

        public TemplateMatchOutcome Match(TemplateMatchRequest request)
        {
            Requests.Add(request);

            if (_answersInTurn.TryGetValue(request.TemplateImage[0], out Queue<TemplateMatchOutcome>? inTurn) && inTurn.Count > 0)
            {
                if (inTurn.Count > 1)
                    return inTurn.Dequeue();

                return inTurn.Peek();
            }

            if (_answers.TryGetValue(request.TemplateImage[0], out TemplateMatchOutcome? outcome))
                return outcome;

            return new TemplateMatchOutcome();
        }

        /// <summary>Every call's elements, in order.</summary>
        public List<IReadOnlyList<ElementPicture>> Grouped { get; } = new List<IReadOnlyList<ElementPicture>>();

        /// <summary>Everything passed in at once is the same picture, unless a test says otherwise.</summary>
        public Func<IReadOnlyList<ElementPicture>, IReadOnlyList<IReadOnlyList<int>>>? Groups { get; set; }

        public IReadOnlyList<IReadOnlyList<int>> GroupSameElements(IReadOnlyList<ElementPicture> elements)
        {
            Grouped.Add(elements);

            if (Groups != null)
                return Groups(elements);

            if (elements.Count < 2)
                return [];

            List<int> all = Enumerable.Range(0, elements.Count).ToList();
            return [all];
        }

        /// <summary>Whether every picture shows enough to be found again.</summary>
        public bool ShowsDetail { get; set; } = true;

        public bool HasDetail(byte[] image)
        {
            return ShowsDetail;
        }
    }
}
